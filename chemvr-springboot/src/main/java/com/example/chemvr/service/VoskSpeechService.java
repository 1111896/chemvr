package com.example.chemvr.service;

import org.json.JSONArray;
import org.json.JSONObject;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;
import org.vosk.LibVosk;
import org.vosk.LogLevel;
import org.vosk.Model;
import org.vosk.Recognizer;

import jakarta.annotation.PostConstruct;
import jakarta.annotation.PreDestroy;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicBoolean;

@Service
public class VoskSpeechService {

    private Model model;
    private final AtomicBoolean initialized = new AtomicBoolean(false);
    private final Map<String, Recognizer> activeRecognizers = new ConcurrentHashMap<>();
    private final Map<String, Long> streamLastActivity = new ConcurrentHashMap<>();
    private final Map<String, AudioQualityAccumulator> streamAudioQuality = new ConcurrentHashMap<>();
    private static final long STREAM_SESSION_TIMEOUT_MILLIS = 60_000L;
    private static final int TARGET_SAMPLE_RATE = 16_000;
    private static final int MAX_PCM_BYTES = TARGET_SAMPLE_RATE * 2 * 30;

    @Value("${vosk.model.path:models/vosk-model-small-cn-0.22}")
    private String configuredModelPath;

    private String modelPath;

    private static final Set<String> CONFIRM_KEYWORDS = Set.of("确认", "是的", "确定", "好的", "同意", "执行", "没问题", "可以了");
    private static final Set<String> CANCEL_KEYWORDS = Set.of("取消", "停止", "不要", "放弃", "算了", "拒绝", "别做", "停下");
    private static final Set<String> NEXT_STEP_KEYWORDS = Set.of("下一步", "继续实验", "下一个", "前进", "跳过", "跳过去", "下一步骤", "进行下一步");
    private static final Set<String> HELP_KEYWORDS = Set.of("帮助", "帮忙", "怎么操作", "提示", "指引", "怎么做", "咋做", "怎么做呀", "不会做");
    private static final Set<String> RESTART_KEYWORDS = Set.of("重来", "重新开始", "重置", "重新实验", "再来一次");
    private static final Set<String> PAUSE_KEYWORDS = Set.of("暂停", "停一下", "等一下", "先停");
    private static final Set<String> QUESTION_KEYWORDS = Set.of("什么", "为什么", "怎么", "如何", "哪", "几", "多少", "吗", "呢");

    @PostConstruct
    public void init() {
        try {
            LibVosk.setLogLevel(LogLevel.INFO);
            modelPath = resolveModelPath(configuredModelPath);
            loadModel();
        } catch (Exception e) {
            System.err.println("Vosk模型加载失败，语音识别将使用降级模式: " + e.getMessage());
        }
    }

    private String resolveModelPath(String rawPath) {
        File f = new File(rawPath);
        if (f.exists()) {
            return rawPath;
        }

        String classpathDir = getClass().getClassLoader().getResource("").getPath();
        try {
            classpathDir = java.net.URLDecoder.decode(classpathDir, StandardCharsets.UTF_8);
        } catch (Exception ignored) {
        }
        File classpathFile = new File(classpathDir, rawPath);
        if (classpathFile.exists()) {
            return rawPath;
        }

        File classpathModelsFile = new File(classpathDir, ".." + File.separator + rawPath);
        try {
            classpathModelsFile = classpathModelsFile.getCanonicalFile();
            if (classpathModelsFile.exists()) {
                return rawPath;
            }
        } catch (IOException ignored) {
        }

        String userDir = System.getProperty("user.dir");
        File absFile = new File(userDir, rawPath);
        if (absFile.exists()) {
            return rawPath;
        }

        File subProjectFile = new File(userDir, "chemvr-springboot" + File.separator + rawPath);
        if (subProjectFile.exists()) {
            return "chemvr-springboot" + File.separator + rawPath;
        }

        return rawPath;
    }

    private void loadModel() {
        File modelDir = new File(modelPath);
        if (!modelDir.exists()) {
            System.err.println("Vosk模型目录不存在: " + modelPath);
            tryFallbackPaths();
            return;
        }

        File amDir = new File(modelDir, "am");
        File confFile = new File(modelDir, "conf");
        File graphDir = new File(modelDir, "graph");
        boolean hasRequiredFiles = (amDir.exists() || graphDir.exists()) && confFile.exists();

        if (!hasRequiredFiles) {
            System.err.println("Vosk模型目录存在但缺少模型文件: " + modelPath);
            tryFallbackPaths();
            return;
        }

        String loadPath = modelPath;
        if (!isPureAscii(loadPath)) {
            System.out.println("检测到模型路径含非ASCII字符，尝试获取短路径或复制模型...");
            String shortPath = getWindowsShortPath(loadPath);
            if (shortPath != null && isPureAscii(shortPath)) {
                loadPath = shortPath;
                System.out.println("使用Windows短路径: " + loadPath);
            } else {
                String copiedPath = copyModelToAsciiPath(modelDir);
                if (copiedPath != null) {
                    loadPath = copiedPath;
                    System.out.println("模型已复制到ASCII路径: " + loadPath);
                } else {
                    System.err.println("无法将模型路径转换为纯ASCII路径，Vosk可能无法加载");
                }
            }
        }

        try {
            model = new Model(loadPath);
            initialized.set(true);
            modelPath = loadPath;
            System.out.println("✔ Vosk语音识别模型加载成功: " + loadPath);
        } catch (Exception e) {
            System.err.println("Vosk模型加载异常: " + e.getMessage());
            tryFallbackPaths();
        }
    }

    private boolean isPureAscii(String str) {
        return str.matches("\\A\\p{ASCII}*\\z");
    }

    private String getWindowsShortPath(String path) {
        try {
            String psCommand = "$fso = New-Object -ComObject Scripting.FileSystemObject; $fso.GetFolder('" + path.replace("'", "''") + "').ShortPath";
            ProcessBuilder pb = new ProcessBuilder("powershell", "-NoProfile", "-Command", psCommand);
            pb.redirectErrorStream(true);
            Process p = pb.start();
            String output = new String(p.getInputStream().readAllBytes(), StandardCharsets.UTF_8).trim();
            p.waitFor();
            if (!output.isEmpty() && isPureAscii(output) && new File(output).exists()) {
                return output;
            }
        } catch (Exception ignored) {
        }
        return null;
    }

    private String copyModelToAsciiPath(File sourceDir) {
        try {
            File existingCopy = findExistingAsciiCopy();
            if (existingCopy != null) {
                return existingCopy.getAbsolutePath();
            }

            System.out.println("正在复制Vosk模型到ASCII路径(仅首次,约42MB)...");

            File targetDir = tryCreateAsciiTarget();
            if (targetDir == null) {
                System.err.println("无法创建纯ASCII目标路径");
                return null;
            }

            copyDirectory(sourceDir, targetDir);
            System.out.println("模型复制完成: " + targetDir.getAbsolutePath());
            return targetDir.getAbsolutePath();
        } catch (Exception e) {
            System.err.println("复制模型失败: " + e.getMessage());
            return null;
        }
    }

    private File findExistingAsciiCopy() {
        String[] candidates = {
            "C:\\vosk-cn",
            System.getProperty("user.home", "").replaceAll("[^\\x00-\\x7F]", "?") + "\\vosk-cn",
        };

        for (String candidate : candidates) {
            File dir = new File(candidate);
            if (dir.exists() && isPureAscii(dir.getAbsolutePath())) {
                File confCheck = new File(dir, "conf");
                if (confCheck.exists()) {
                    return dir;
                }
            }
        }

        String tmpdir = System.getProperty("java.io.tmpdir");
        File tmpModel = new File(tmpdir, "vosk-cn");
        if (tmpModel.exists() && isPureAscii(tmpModel.getAbsolutePath())) {
            File confCheck = new File(tmpModel, "conf");
            if (confCheck.exists()) {
                return tmpModel;
            }
        }

        return null;
    }

    private File tryCreateAsciiTarget() {
        File target = new File("C:\\vosk-cn");
        if (target.mkdirs() || target.exists()) {
            if (isPureAscii(target.getAbsolutePath())) {
                return target;
            }
        }

        String tmpdir = System.getProperty("java.io.tmpdir");
        target = new File(tmpdir, "vosk-cn");
        if (target.mkdirs() || target.exists()) {
            return target;
        }

        try {
            Path tempDir = Files.createTempDirectory("vosk");
            return tempDir.toFile();
        } catch (IOException e) {
            return null;
        }
    }

    private void copyDirectory(File source, File target) throws IOException {
        if (source.isDirectory()) {
            if (!target.exists()) {
                target.mkdirs();
            }
            String[] children = source.list();
            if (children != null) {
                for (String child : children) {
                    copyDirectory(new File(source, child), new File(target, child));
                }
            }
        } else {
            Files.copy(source.toPath(), target.toPath(), java.nio.file.StandardCopyOption.REPLACE_EXISTING);
        }
    }

    private void tryFallbackPaths() {
        String userDir = System.getProperty("user.dir");

        List<String> modelNames = List.of(
            "vosk-model-cn-0.22",
            "vosk-model-small-cn-0.22",
            "vosk-model-cn",
            "vosk-model-small-cn"
        );

        List<String> relativeBaseDirs = new ArrayList<>();
        relativeBaseDirs.add("models");
        relativeBaseDirs.add("chemvr-springboot" + File.separator + "models");
        relativeBaseDirs.add("src" + File.separator + "main" + File.separator + "resources" + File.separator + "models");

        for (String baseDir : relativeBaseDirs) {
            for (String modelName : modelNames) {
                String candidatePath = baseDir + File.separator + modelName;
                File candidateDir = new File(candidatePath);

                if (candidateDir.exists()) {
                    File confFile = new File(candidateDir, "conf");
                    File amDir = new File(candidateDir, "am");
                    File graphDir = new File(candidateDir, "graph");

                    if (confFile.exists() && (amDir.exists() || graphDir.exists())) {
                        try {
                            model = new Model(candidatePath);
                            initialized.set(true);
                            modelPath = candidatePath;
                            System.out.println("✔ Vosk模型加载成功(备用路径): " + candidatePath);
                            return;
                        } catch (Exception e) {
                            System.err.println("模型加载失败(相对路径): " + candidatePath + " - " + e.getMessage());
                        }
                    }
                }
            }
        }

        List<String> absoluteBaseDirs = new ArrayList<>();
        absoluteBaseDirs.add(userDir + File.separator + "models");
        absoluteBaseDirs.add(userDir + File.separator + "chemvr-springboot" + File.separator + "models");

        try {
            String classpathDir = getClass().getClassLoader().getResource("").getPath();
            classpathDir = java.net.URLDecoder.decode(classpathDir, StandardCharsets.UTF_8);
            absoluteBaseDirs.add(classpathDir + "models");
        } catch (Exception ignored) {
        }

        for (String baseDir : absoluteBaseDirs) {
            for (String modelName : modelNames) {
                String candidatePath = baseDir + File.separator + modelName;
                File candidateDir = new File(candidatePath);

                if (candidateDir.exists()) {
                    File confFile = new File(candidateDir, "conf");
                    File amDir = new File(candidateDir, "am");
                    File graphDir = new File(candidateDir, "graph");

                    if (confFile.exists() && (amDir.exists() || graphDir.exists())) {
                        String loadPath = candidatePath;
                        if (!isPureAscii(loadPath)) {
                            String shortP = getWindowsShortPath(loadPath);
                            if (shortP != null && isPureAscii(shortP)) {
                                loadPath = shortP;
                            } else {
                                String copiedP = copyModelToAsciiPath(candidateDir);
                                if (copiedP != null) {
                                    loadPath = copiedP;
                                }
                            }
                        }
                        try {
                            model = new Model(loadPath);
                            initialized.set(true);
                            modelPath = loadPath;
                            System.out.println("✔ Vosk模型加载成功(备用路径): " + loadPath);
                            return;
                        } catch (Exception e) {
                            System.err.println("模型加载失败: " + loadPath + " - " + e.getMessage());
                        }
                    }
                }
            }
        }

        System.err.println("═══════════════════════════════════════════════════════════");
        System.err.println("所有Vosk模型路径均失败！请按以下步骤操作：");
        System.err.println("");
        System.err.println("1. 下载中文语音模型（约42MB）：");
        System.err.println("   https://alphacephei.com/vosk/models -> vosk-model-small-cn-0.22");
        System.err.println("");
        System.err.println("2. 解压到以下任一目录：");
        System.err.println("   " + userDir + File.separator + "models" + File.separator + "vosk-model-small-cn-0.22");
        System.err.println("   或在 application.properties 中配置：");
        System.err.println("   vosk.model.path=绝对路径/vosk-model-small-cn-0.22");
        System.err.println("");
        System.err.println("3. 确保解压后目录结构为：");
        System.err.println("   vosk-model-small-cn-0.22/am/");
        System.err.println("   vosk-model-small-cn-0.22/conf/");
        System.err.println("   vosk-model-small-cn-0.22/graph/");
        System.err.println("   vosk-model-small-cn-0.22/ivector/");
        System.err.println("═══════════════════════════════════════════════════════════");
    }

    public Map<String, Object> recognizeAudio(byte[] audioData, int sampleRate, String studentId) {
        Map<String, Object> result = new HashMap<>();
        long startTime = System.currentTimeMillis();
        if (audioData == null || audioData.length == 0) {
            return emptyAudioResult(null);
        }
        if (!initialized.get() || model == null) {
            return createFallbackResult(audioData, "Vosk模型未加载");
        }
        Recognizer recognizer = null;
        try {
            PcmAudio pcm = decodeToPcm16Mono(audioData, sampleRate);
            if (pcm.data.length == 0) {
                return emptyAudioResult(null);
            }
            int recognizerSampleRate = pcm.sampleRate;
            recognizer = createRecognizer(recognizerSampleRate);
            byte[] buffer = new byte[4096];
            int offset = 0;
            while (offset < pcm.data.length) {
                int length = Math.min(buffer.length, pcm.data.length - offset);
                System.arraycopy(pcm.data, offset, buffer, 0, length);
                recognizer.acceptWaveForm(buffer, length);
                offset += length;
            }
            String finalResult = recognizer.getFinalResult();
            String rawText = extractTextFromJson(finalResult);
            float confidence = rawText.isEmpty() ? 0f : extractConfidenceFromJson(finalResult);
            long elapsed = System.currentTimeMillis() - startTime;
            AudioQuality quality = analyzeAudioQuality(pcm.data, recognizerSampleRate);
            // 化学术语纠错：小模型对专业词易出错，纠错后命令解析与 QA 更准
            String text = ChemistryTermCorrector.correct(rawText);
            String commandType = parseCommand(text);
            boolean isQuestion = detectQuestion(text);
            result.put("status", "COMPLETED");
            result.put("text", text);
            result.put("originalText", rawText);
            result.put("confidence", confidence);
            result.put("language", "zh-CN");
            result.put("commandType", commandType);
            result.put("isQuestion", isQuestion);
            result.put("processingTimeMs", elapsed);
            result.put("engine", "vosk");
            result.put("sampleRate", recognizerSampleRate);
            addAudioQuality(result, quality);
            if (isQuestion && !text.isEmpty()) {
                result.put("suggestedAction", "qa");
            } else if (!"none".equals(commandType)) {
                result.put("suggestedAction", commandType);
            }
            System.out.println("Vosk识别结果: \"" + text + "\" (原始: \"" + rawText + "\", 置信度:" + confidence + ", 采样率:" + recognizerSampleRate + ", 耗时:" + elapsed + "ms)");
        } catch (Exception e) {
            result.put("status", "ERROR");
            result.put("text", "");
            result.put("confidence", 0.0);
            result.put("error", e.getMessage());
            result.put("engine", "vosk-fallback");
        } finally {
            closeRecognizer(recognizer);
        }
        return result;
    }
    private PcmAudio decodeToPcm16Mono(byte[] audioData, int fallbackSampleRate) throws Exception {
        if (audioData == null || audioData.length < 12) {
            return new PcmAudio(audioData == null ? new byte[0] : audioData, fallbackSampleRate);
        }
        boolean isWave = "RIFF".equals(new String(audioData, 0, 4, StandardCharsets.US_ASCII))
            && "WAVE".equals(new String(audioData, 8, 4, StandardCharsets.US_ASCII));
        if (!isWave) {
            return new PcmAudio(audioData, fallbackSampleRate);
        }
        ByteBuffer header = ByteBuffer.wrap(audioData).order(ByteOrder.LITTLE_ENDIAN);
        int channels = 1;
        int sourceRate = fallbackSampleRate > 0 ? fallbackSampleRate : TARGET_SAMPLE_RATE;
        int bitsPerSample = 16;
        int audioFormat = 1; // PCM
        int dataOffset = -1;
        int dataLength = 0;

        int pos = 12;
        while (pos + 8 <= audioData.length) {
            int chunkSize = header.getInt(pos + 4);
            if (chunkSize < 0) break;
            int chunkData = pos + 8;
            if (chunkData > audioData.length) break;
            int available = Math.min(chunkSize, audioData.length - chunkData);
            String chunkId = new String(audioData, pos, 4, StandardCharsets.US_ASCII);
            if ("fmt ".equals(chunkId) && available >= 16) {
                audioFormat = header.getShort(chunkData) & 0xffff;
                channels = Math.max(1, header.getShort(chunkData + 2) & 0xffff);
                sourceRate = Math.max(1, header.getInt(chunkData + 4));
                bitsPerSample = header.getShort(chunkData + 14) & 0xffff;
            } else if ("data".equals(chunkId)) {
                dataOffset = chunkData;
                dataLength = available;
                break;
            }
            long next = (long) chunkData + chunkSize + (chunkSize & 1);
            if (next > Integer.MAX_VALUE) break;
            pos = (int) next;
        }

        if (dataOffset < 0 || dataLength <= 0) {
            if (audioData.length <= 44) return new PcmAudio(new byte[0], TARGET_SAMPLE_RATE);
            dataOffset = 44;
            dataLength = audioData.length - 44;
        }
        if (audioFormat != 1 && audioFormat != 3) {
            throw new IOException("仅支持PCM或IEEE浮点WAV，格式=" + audioFormat);
        }
        if (bitsPerSample <= 0 || bitsPerSample > 32) {
            throw new IOException("不支持的WAV位深: " + bitsPerSample);
        }

        int bytesPerSample = Math.max(1, (bitsPerSample + 7) / 8);
        int frameBytes = Math.max(1, channels * bytesPerSample);
        int frameCount = dataLength / frameBytes;
        if (frameCount <= 0) return new PcmAudio(new byte[0], TARGET_SAMPLE_RATE);
        long estimatedPcmBytes = Math.round((double) frameCount * 2d
                * TARGET_SAMPLE_RATE / Math.max(1, sourceRate));
        if (estimatedPcmBytes > MAX_PCM_BYTES) {
            throw new IOException("WAV时长超过30秒");
        }

        // Unity already sends signed 16-bit mono PCM at 16 kHz. Keep this
        // fast path allocation-free and avoid Java Sound's blocking converter.
        if (audioFormat == 1 && channels == 1 && bitsPerSample == 16
                && sourceRate == TARGET_SAMPLE_RATE) {
            int safeLength = Math.min(dataLength, MAX_PCM_BYTES);
            return new PcmAudio(Arrays.copyOfRange(audioData, dataOffset, dataOffset + safeLength),
                    TARGET_SAMPLE_RATE);
        }

        float[] mono = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++) {
            float mixed = 0f;
            int frameOffset = dataOffset + frame * frameBytes;
            for (int channel = 0; channel < channels; channel++) {
                int sampleOffset = frameOffset + channel * bytesPerSample;
                mixed += readWavSample(audioData, sampleOffset, audioFormat, bitsPerSample);
            }
            mono[frame] = mixed / channels;
        }

        float[] target = resampleMono(mono, sourceRate, TARGET_SAMPLE_RATE);
        byte[] pcm = new byte[Math.min(target.length, MAX_PCM_BYTES / 2) * 2];
        for (int i = 0; i < pcm.length / 2; i++) {
            int value = Math.round(Math.max(-1f, Math.min(1f, target[i])) * Short.MAX_VALUE);
            pcm[i * 2] = (byte) (value & 0xff);
            pcm[i * 2 + 1] = (byte) ((value >>> 8) & 0xff);
        }
        return new PcmAudio(pcm, TARGET_SAMPLE_RATE);
    }

    private float readWavSample(byte[] data, int offset, int format, int bits) throws IOException {
        int bytes = Math.max(1, (bits + 7) / 8);
        if (offset < 0 || offset + bytes > data.length) throw new IOException("WAV数据块不完整");
        if (format == 3 && bits == 32) {
            return Float.intBitsToFloat(ByteBuffer.wrap(data, offset, 4)
                    .order(ByteOrder.LITTLE_ENDIAN).getInt());
        }
        if (format != 1) throw new IOException("不支持的WAV格式");
        if (bits == 8) return ((data[offset] & 0xff) - 128) / 128f;
        if (bits == 16) {
            short value = ByteBuffer.wrap(data, offset, 2)
                    .order(ByteOrder.LITTLE_ENDIAN).getShort();
            return value / 32768f;
        }
        if (bits == 24) {
            int value = (data[offset] & 0xff)
                    | ((data[offset + 1] & 0xff) << 8)
                    | (data[offset + 2] << 16);
            return value / 8388608f;
        }
        if (bits == 32) {
            int value = ByteBuffer.wrap(data, offset, 4)
                    .order(ByteOrder.LITTLE_ENDIAN).getInt();
            return value / 2147483648f;
        }
        throw new IOException("不支持的PCM位深: " + bits);
    }

    private float[] resampleMono(float[] source, int sourceRate, int targetRate) {
        if (sourceRate <= 0 || sourceRate == targetRate) return source;
        int targetLength = Math.max(1,
                Math.round(source.length * (targetRate / (float) sourceRate)));
        float[] result = new float[targetLength];
        float ratio = sourceRate / (float) targetRate;
        for (int i = 0; i < targetLength; i++) {
            float sourceIndex = i * ratio;
            int lower = Math.min((int) sourceIndex, source.length - 1);
            int upper = Math.min(lower + 1, source.length - 1);
            result[i] = source[lower] + (source[upper] - source[lower])
                    * (sourceIndex - lower);
        }
        return result;
    }
    private static class PcmAudio {
        final byte[] data;
        final int sampleRate;
        PcmAudio(byte[] data, int sampleRate) {
            this.data = data;
            this.sampleRate = sampleRate;
        }
    }

    public Map<String, Object> startStreamingSession(String sessionId, int sampleRate) {
        cleanupExpiredSessions();
        if (!initialized.get() || model == null) {
            return unavailableResult(sessionId);
        }
        if (sessionId == null || sessionId.isBlank()) {
            return sessionNotFoundResult("");
        }

        try {
            Recognizer recognizer = createRecognizer(sampleRate);
            Recognizer previous = activeRecognizers.put(sessionId, recognizer);
            closeRecognizer(previous);
            streamLastActivity.put(sessionId, System.currentTimeMillis());
            streamAudioQuality.put(sessionId, new AudioQualityAccumulator());

            Map<String, Object> result = baseSpeechResult("STARTED", sessionId);
            result.put("sampleRate", sampleRate);
            return result;
        } catch (Exception e) {
            Map<String, Object> result = baseSpeechResult("ERROR", sessionId);
            result.put("message", e.getMessage());
            return result;
        }
    }

    public Map<String, Object> processStreamingChunk(String sessionId, byte[] chunk) {
        cleanupExpiredSessions();
        if (!initialized.get() || model == null) {
            return unavailableResult(sessionId);
        }
        if (chunk == null || chunk.length == 0) {
            return emptyAudioResult(sessionId);
        }

        Recognizer recognizer = activeRecognizers.get(sessionId);
        if (recognizer == null) {
            return sessionNotFoundResult(sessionId);
        }

        try {
            recognizer.acceptWaveForm(chunk, chunk.length);
            streamLastActivity.put(sessionId, System.currentTimeMillis());
            streamAudioQuality.computeIfAbsent(sessionId, ignored -> new AudioQualityAccumulator()).append(chunk);
            String partial = recognizer.getPartialResult();
            Map<String, Object> result = baseSpeechResult("PARTIAL", sessionId);
            result.put("text", extractTextFromPartialJson(partial));
            addAudioQuality(result, analyzeAudioQuality(chunk, 16000));
            return result;
        } catch (Exception e) {
            activeRecognizers.remove(sessionId, recognizer);
            streamLastActivity.remove(sessionId);
            streamAudioQuality.remove(sessionId);
            closeRecognizer(recognizer);
            Map<String, Object> result = baseSpeechResult("ERROR", sessionId);
            result.put("message", e.getMessage());
            return result;
        }
    }

    public Map<String, Object> endStreamingSession(String sessionId) {
        cleanupExpiredSessions();
        Recognizer recognizer = activeRecognizers.remove(sessionId);
        streamLastActivity.remove(sessionId);
        AudioQualityAccumulator qualityAccumulator = streamAudioQuality.remove(sessionId);
        if (recognizer == null) {
            return sessionNotFoundResult(sessionId);
        }

        try {
            String finalResult = recognizer.getFinalResult();
            String rawText = extractTextFromJson(finalResult);
            float confidence = rawText.isEmpty() ? 0f : extractConfidenceFromJson(finalResult);
            String text = ChemistryTermCorrector.correct(rawText);

            Map<String, Object> result = baseSpeechResult("COMPLETED", sessionId);
            result.put("text", text);
            result.put("originalText", rawText);
            result.put("confidence", confidence);
            result.put("commandType", parseCommand(text));
            result.put("isQuestion", detectQuestion(text));
            addAudioQuality(result, qualityAccumulator == null
                    ? new AudioQuality(0, 0d, 0d)
                    : qualityAccumulator.snapshot(16000));
            return result;
        } catch (Exception e) {
            Map<String, Object> result = baseSpeechResult("ERROR", sessionId);
            result.put("message", e.getMessage());
            return result;
        } finally {
            closeRecognizer(recognizer);
        }
    }

    private String extractTextFromJson(String json) {
        try {
            JSONObject obj = new JSONObject(json);
            return obj.optString("text", "");
        } catch (Exception e) {
            return "";
        }
    }

    private String extractTextFromPartialJson(String json) {
        try {
            JSONObject obj = new JSONObject(json);
            return obj.optString("partial", "");
        } catch (Exception e) {
            return "";
        }
    }

    private float extractConfidenceFromJson(String json) {
        try {
            JSONObject obj = new JSONObject(json);
            JSONArray alternatives = obj.optJSONArray("alternatives");
            if (alternatives != null && alternatives.length() > 0) {
                return (float) alternatives.getJSONObject(0).optDouble("confidence", 0.5);
            }
            JSONArray words = obj.optJSONArray("result");
            if (words != null && words.length() > 0) {
                double total = 0d;
                int count = 0;
                for (int i = 0; i < words.length(); i++) {
                    double wordConfidence = words.getJSONObject(i).optDouble("conf", -1d);
                    if (wordConfidence >= 0d) {
                        total += wordConfidence;
                        count++;
                    }
                }
                if (count > 0) return (float) (total / count);
            }
        } catch (Exception ignored) {
        }
        return 0.5f;
    }

    private Recognizer createRecognizer(int sampleRate) throws IOException {
        Recognizer recognizer = new Recognizer(model, sampleRate);
        recognizer.setWords(true);
        recognizer.setPartialWords(true);
        return recognizer;
    }

    private AudioQuality analyzeAudioQuality(byte[] pcm, int sampleRate) {
        if (pcm == null || pcm.length < 2 || sampleRate <= 0) {
            return new AudioQuality(0, 0d, 0d);
        }

        int sampleCount = pcm.length / 2;
        double sumSquares = 0d;
        double peak = 0d;
        for (int i = 0; i < sampleCount; i++) {
            int offset = i * 2;
            short value = (short) ((pcm[offset] & 0xff) | (pcm[offset + 1] << 8));
            double normalized = value / 32768d;
            sumSquares += normalized * normalized;
            peak = Math.max(peak, Math.abs(normalized));
        }

        return new AudioQuality(
            Math.max(1L, Math.round(sampleCount * 1000d / sampleRate)),
            Math.sqrt(sumSquares / sampleCount),
            peak);
    }

    private void addAudioQuality(Map<String, Object> result, AudioQuality quality) {
        result.put("audioDurationMs", quality.durationMs);
        result.put("audioRms", roundMetric(quality.rms));
        result.put("audioPeak", roundMetric(quality.peak));
        result.put("speechDetected", quality.peak >= 0.01d);
        result.put("audioQuality", quality.describe());
    }

    private double roundMetric(double value) {
        return Math.round(value * 10000d) / 10000d;
    }

    private static final class AudioQuality {
        private final long durationMs;
        private final double rms;
        private final double peak;

        private AudioQuality(long durationMs, double rms, double peak) {
            this.durationMs = durationMs;
            this.rms = rms;
            this.peak = peak;
        }

        private String describe() {
            if (durationMs < 350) return "TOO_SHORT";
            if (peak < 0.01d) return "SILENT";
            if (rms < 0.015d) return "QUIET";
            return "CLEAR";
        }
    }

    private static final class AudioQualityAccumulator {
        private long sampleCount;
        private double sumSquares;
        private double peak;

        private void append(byte[] pcm) {
            if (pcm == null) return;
            int count = pcm.length / 2;
            for (int i = 0; i < count; i++) {
                int offset = i * 2;
                short value = (short) ((pcm[offset] & 0xff) | (pcm[offset + 1] << 8));
                double normalized = value / 32768d;
                sumSquares += normalized * normalized;
                peak = Math.max(peak, Math.abs(normalized));
            }
            sampleCount += count;
        }

        private AudioQuality snapshot(int sampleRate) {
            if (sampleCount == 0 || sampleRate <= 0) return new AudioQuality(0, 0d, 0d);
            return new AudioQuality(
                Math.max(1L, Math.round(sampleCount * 1000d / sampleRate)),
                Math.sqrt(sumSquares / sampleCount),
                peak);
        }
    }

    private String parseCommand(String text) {
        if (text == null || text.isEmpty()) return "none";

        for (String kw : CONFIRM_KEYWORDS) if (text.contains(kw)) return "confirm";
        for (String kw : CANCEL_KEYWORDS) if (text.contains(kw)) return "cancel";
        for (String kw : NEXT_STEP_KEYWORDS) if (text.contains(kw)) return "next_step";
        for (String kw : RESTART_KEYWORDS) if (text.contains(kw)) return "restart";
        for (String kw : PAUSE_KEYWORDS) if (text.contains(kw)) return "pause";
        for (String kw : HELP_KEYWORDS) if (text.contains(kw)) return "help";

        return "none";
    }

    private boolean detectQuestion(String text) {
        if (text == null || text.isEmpty()) return false;
        for (String kw : QUESTION_KEYWORDS) if (text.contains(kw)) return true;
        return text.contains("？") || text.contains("?");
    }

    private Map<String, Object> createFallbackResult(byte[] audioData, String reason) {
        Map<String, Object> result = baseSpeechResult("UNAVAILABLE", null);
        result.put("fallbackReason", reason);
        result.put("message", "语音识别引擎未就绪，请下载Vosk模型到 models/ 目录");
        result.put("modelDownloadUrl", "https://alphacephei.com/vosk/models");
        return result;
    }

    private Map<String, Object> unavailableResult(String sessionId) {
        Map<String, Object> result = baseSpeechResult("UNAVAILABLE", sessionId);
        result.put("message", "Vosk模型未加载");
        return result;
    }

    private Map<String, Object> emptyAudioResult(String sessionId) {
        Map<String, Object> result = baseSpeechResult("EMPTY_AUDIO", sessionId);
        result.put("message", "未检测到有效音频");
        return result;
    }

    private Map<String, Object> sessionNotFoundResult(String sessionId) {
        Map<String, Object> result = baseSpeechResult("SESSION_NOT_FOUND", sessionId);
        result.put("message", "语音会话不存在或已超时");
        return result;
    }

    private Map<String, Object> baseSpeechResult(String status, String sessionId) {
        Map<String, Object> result = new HashMap<>();
        result.put("status", status);
        result.put("sessionId", sessionId == null ? "" : sessionId);
        result.put("text", "");
        result.put("confidence", 0.0);
        result.put("engine", "vosk");
        return result;
    }

    private void cleanupExpiredSessions() {
        long expiry = System.currentTimeMillis() - STREAM_SESSION_TIMEOUT_MILLIS;
        for (Map.Entry<String, Long> entry : streamLastActivity.entrySet()) {
            if (entry.getValue() >= expiry) continue;
            String sessionId = entry.getKey();
            if (!streamLastActivity.remove(sessionId, entry.getValue())) continue;
            closeRecognizer(activeRecognizers.remove(sessionId));
            streamAudioQuality.remove(sessionId);
        }
    }

    private void closeRecognizer(Recognizer recognizer) {
        if (recognizer == null) return;
        try {
            recognizer.close();
        } catch (Exception ignored) {
        }
    }

    public boolean isInitialized() {
        return initialized.get();
    }

    public Map<String, Object> getStatus() {
        cleanupExpiredSessions();
        Map<String, Object> status = new HashMap<>();
        status.put("status", initialized.get() ? "READY" : "UNAVAILABLE");
        status.put("engine", "vosk");
        status.put("initialized", initialized.get());
        status.put("modelPath", modelPath);
        status.put("activeSessions", activeRecognizers.size());
        boolean largeModel = modelPath != null && modelPath.contains("vosk-model-cn-0.22")
            && !modelPath.contains("small");
        status.put("modelTier", largeModel ? "large" : "small");
        status.put("termCorrection", "enabled");
        status.put("wordConfidence", true);
        if (!largeModel && modelPath != null) {
            status.put("recommendation", "当前使用小模型，建议下载完整版 vosk-model-cn-0.22 提升化学术语识别准确率");
        }
        return status;
    }

    @PreDestroy
    public void cleanup() {
        for (Map.Entry<String, Recognizer> entry : activeRecognizers.entrySet()) {
            closeRecognizer(entry.getValue());
        }
        activeRecognizers.clear();
        streamLastActivity.clear();
        streamAudioQuality.clear();

        if (model != null) {
            model.close();
        }
    }
}
