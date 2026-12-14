package com.example.chemvr.controller;

import com.example.chemvr.entity.*;
import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.model.ScoreRecord;
import com.example.chemvr.service.*;
import io.github.resilience4j.ratelimiter.annotation.RateLimiter;
import io.swagger.v3.oas.annotations.tags.Tag;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.multipart.MultipartFile;

import jakarta.validation.Valid;

import java.util.List;
import java.util.Map;

@RestController
@RequestMapping("/vr")
@RateLimiter(name = "vrApi")
@Tag(name = "VR端接口", description = "VR客户端实验数据上报、语音/图像AI识别、成绩提交等接口")
public class VRApiController {
    private final DangerMonitorService monitorService;
    private final ExperimentLogService logService;
    private final SmartQAService smartQAService;
    private final ChemVRService chemVRService;
    private final StatisticsService statisticsService;
    private final VoskSpeechService voskSpeechService;
    private final OpenCVVisionService openCVVisionService;
    private final QALogService qaLogService;
    private final ProgressTrackingService progressTrackingService;
    private final RealtimeEventService realtimeEventService;

    public VRApiController(
            DangerMonitorService monitorService,
            ExperimentLogService logService,
            SmartQAService smartQAService,
            ChemVRService chemVRService,
            StatisticsService statisticsService,
            VoskSpeechService voskSpeechService,
            OpenCVVisionService openCVVisionService,
            QALogService qaLogService,
            ProgressTrackingService progressTrackingService,
            RealtimeEventService realtimeEventService
    ) {
        this.monitorService = monitorService;
        this.logService = logService;
        this.smartQAService = smartQAService;
        this.chemVRService = chemVRService;
        this.statisticsService = statisticsService;
        this.voskSpeechService = voskSpeechService;
        this.openCVVisionService = openCVVisionService;
        this.qaLogService = qaLogService;
        this.progressTrackingService = progressTrackingService;
        this.realtimeEventService = realtimeEventService;
    }

    @PostMapping("/progress")
    public ResponseEntity<Map<String, Object>> updateProgress(@Valid @RequestBody ProgressUpdate update) {
        if (update == null || update.getStudentId() == null || update.getStudentId().isBlank()) {
            return ResponseEntity.badRequest().body(Map.of("status", "ERROR", "message", "studentId不能为空"));
        }
        var saved = progressTrackingService.update(update);
        Map<String, Object> response = new java.util.HashMap<>();
        response.put("status", "OK");
        response.put("progressId", saved.getId());
        response.put("currentStep", saved.getCurrentStep());
        response.put("totalSteps", saved.getTotalSteps());
        response.put("progress", saved.getProgress());
        response.put("statusText", saved.getStatus());
        realtimeEventService.publish("VR_PROGRESS", saved.getStudentId(), saved.getExperimentId(), saved.getRunId());
        return ResponseEntity.ok(response);
    }

    @PostMapping("/uploadOperation")
    public ResponseEntity<Map<String, Object>> uploadOperation(@Valid @RequestBody OperationUpload upload) {
        if (upload == null || upload.getOperation() == null || upload.getOperation().isBlank()) {
            return ResponseEntity.badRequest().body(Map.of(
                "status", "ERROR",
                "message", "操作内容不能为空"
            ));
        }

        ExperimentLogEntity log = logService.recordOperation(upload);

        Map<String, Object> response = new java.util.HashMap<>();
        response.put("status", log.isDanger() ? "DANGER" : "OK");
        response.put("feedback", log.getFeedback() != null ? log.getFeedback() : "操作正常");
        response.put("dangerLevel", log.getDangerLevel());
        response.put("dangerType", log.getDangerType());
        response.put("scoreChange", log.getScoreChange());
        response.put("requiresConfirmation", log.isDanger());
        response.put("logId", log.getId());
        realtimeEventService.publish(log.isDanger() ? "AI_DANGER_DETECTED" : "VR_OPERATION",
                upload.getStudentId(), upload.getExperimentId(), upload.getRunId());
        return ResponseEntity.ok(response);
    }

    @PostMapping("/uploadOperationSimple")
    public ResponseEntity<String> uploadOperationSimple(
            @RequestParam String studentId,
            @RequestParam String experimentId,
            @RequestParam String operation) {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId(studentId);
        upload.setExperimentId(experimentId);
        upload.setOperation(operation);

        ExperimentLogEntity log = logService.recordOperation(upload);
        return ResponseEntity.ok(log.getFeedback() != null && !log.getFeedback().isEmpty() ? log.getFeedback() : "操作正常");
    }

    @com.example.chemvr.common.Idempotent(interval = 5, message = "成绩已提交，请勿重复提交")
    @PostMapping("/submitScore")
    public ResponseEntity<Map<String, Object>> submitScore(@Valid @RequestBody ScoreSubmission submission) {
        ScoreRecord record = chemVRService.submitScore(submission);

        Map<String, Object> response = Map.of(
            "status", "OK",
            "recordId", record.getId(),
            "score", record.getScore(),
            "maxScore", record.getMaxScore(),
            "submittedAt", record.getSubmittedAt().toString()
        );
        return ResponseEntity.ok(response);
    }

    @PostMapping("/qa")
    public ResponseEntity<QAResponse> askQA(@Valid @RequestBody QARequest req) {
        QAResponse response = smartQAService.answer(req);
        String source = req != null && req.getSource() != null && !req.getSource().isBlank()
            ? req.getSource() : "text";
        qaLogService.record(req, response, source);
        realtimeEventService.publish("AI_QA", req == null ? null : req.getStudentId(),
                req == null ? null : req.getExperimentId(), req == null ? null : req.getRunId());
        return ResponseEntity.ok(response);
    }

    @GetMapping("/qa/topics")
    public ResponseEntity<List<String>> getQATopics() {
        return ResponseEntity.ok(smartQAService.getAllTopics());
    }

    @GetMapping("/danger/rules")
    public ResponseEntity<List<DangerOperation>> getDangerRules() {
        return ResponseEntity.ok(monitorService.getAllDangerRules());
    }

    @PostMapping("/danger/check")
    public ResponseEntity<Map<String, Object>> checkDanger(@RequestBody Map<String, String> body) {
        String operation = body.getOrDefault("operation", "");
        DangerOperation danger = monitorService.detectDanger(operation);
        String warning = monitorService.getWarning(danger);
        int scoreChange = monitorService.getDangerScore(danger);

        Map<String, Object> response = Map.of(
            "isDanger", danger != null,
            "warning", warning,
            "dangerLevel", danger != null ? danger.getLevel() : 0,
            "dangerType", danger != null ? danger.getDangerType() : "",
            "scoreChange", scoreChange
        );
        return ResponseEntity.ok(response);
    }

    @GetMapping("/logs")
    public ResponseEntity<List<ExperimentLogEntity>> getAllLogs() {
        return ResponseEntity.ok(logService.getAllLogs());
    }

    @GetMapping("/logs/student/{studentId}")
    public ResponseEntity<List<ExperimentLogEntity>> getLogsByStudent(@PathVariable String studentId) {
        return ResponseEntity.ok(logService.getLogsByStudent(studentId));
    }

    @GetMapping("/logs/experiment/{experimentId}")
    public ResponseEntity<List<ExperimentLogEntity>> getLogsByExperiment(@PathVariable String experimentId) {
        return ResponseEntity.ok(logService.getLogsByExperiment(experimentId));
    }

    @GetMapping("/logs/danger")
    public ResponseEntity<List<ExperimentLogEntity>> getDangerLogs() {
        return ResponseEntity.ok(logService.getDangerLogs());
    }

    @GetMapping("/scores/student/{studentId}")
    public ResponseEntity<List<ScoreRecord>> getScoresByStudent(@PathVariable String studentId) {
        return ResponseEntity.ok(chemVRService.getScoresByStudent(studentId));
    }

    @GetMapping("/scores/experiment/{experimentId}")
    public ResponseEntity<List<ScoreRecord>> getScoresByExperiment(@PathVariable String experimentId) {
        return ResponseEntity.ok(chemVRService.getScoresByExperiment(experimentId));
    }

    @GetMapping("/stats/dashboard")
    public ResponseEntity<Map<String, Object>> getDashboardStats() {
        return ResponseEntity.ok(statisticsService.getDashboardStats());
    }

    @GetMapping("/stats/student/{studentId}")
    public ResponseEntity<Map<String, Object>> getStudentStats(@PathVariable String studentId) {
        return ResponseEntity.ok(statisticsService.getStudentStats(studentId));
    }

    @com.example.chemvr.common.Idempotent(interval = 3, message = "危险事件已上报，请勿重复提交")
    @PostMapping("/danger/report")
    public ResponseEntity<Map<String, Object>> reportDangerEvent(@RequestBody Map<String, Object> body) {
        String studentId = textValue(body.get("studentId"), "unknown");
        String experimentId = (String) body.getOrDefault("experimentId", "unknown");
        String runId = (String) body.getOrDefault("runId", "");
        int dangerLevel = body.containsKey("dangerLevel") ? ((Number) body.get("dangerLevel")).intValue() : 0;
        String dangerType = (String) body.getOrDefault("dangerType", "");
        String message = (String) body.getOrDefault("message", "");
        boolean studentProceeded = Boolean.TRUE.equals(body.get("studentProceeded"));

        ExperimentLogEntity log = logService.recordDangerEvent(
            studentId, experimentId, runId, dangerType, dangerLevel, message, studentProceeded
        );

        Map<String, Object> response = Map.of(
            "status", "RECORDED",
            "logId", log.getId(),
            "dangerLevel", dangerLevel,
            "studentProceeded", studentProceeded,
            "message", "危险事件已记录"
        );
        realtimeEventService.publish("AI_DANGER_DECISION", studentId, experimentId, runId);
        return ResponseEntity.ok(response);
    }

    @PostMapping("/danger/intercept")
    public ResponseEntity<Map<String, Object>> reportDangerInterception(@RequestBody Map<String, Object> body) {
        String studentId = (String) body.getOrDefault("studentId", "unknown");
        String experimentId = (String) body.getOrDefault("experimentId", "unknown");
        String runId = (String) body.getOrDefault("runId", "");
        int dangerLevel = body.containsKey("dangerLevel") ? ((Number) body.get("dangerLevel")).intValue() : 0;
        String dangerType = (String) body.getOrDefault("dangerType", "");
        String message = (String) body.getOrDefault("message", "");

        ExperimentLogEntity log = logService.recordDangerInterception(
            studentId, experimentId, runId, dangerType, dangerLevel, message
        );

        Map<String, Object> response = Map.of(
            "status", "INTERCEPTED",
            "logId", log.getId(),
            "dangerLevel", log.getDangerLevel(),
            "message", "AI危险拦截已记录"
        );
        realtimeEventService.publish("AI_DANGER_INTERCEPT", studentId, experimentId, runId);
        return ResponseEntity.ok(response);
    }

    @PostMapping("/voice/recognize")
    public ResponseEntity<Map<String, Object>> recognizeVoice(@RequestBody Map<String, Object> body) {
        String studentId = textValue(body.get("studentId"), "unknown");
        String experimentId = textValue(body.get("experimentId"), "");
        String runId = textValue(body.get("runId"), "");
        String text = textValue(body.get("text"), "");

        if (text.isEmpty()) {
            Map<String, Object> emptyResponse = new java.util.HashMap<>();
            emptyResponse.put("status", "EMPTY_AUDIO");
            emptyResponse.put("text", "");
            emptyResponse.put("confidence", 0.0);
            emptyResponse.put("language", "zh-CN");
            emptyResponse.put("commandType", "none");
            emptyResponse.put("isQuestion", false);
            emptyResponse.put("isDanger", false);
            emptyResponse.put("dangerLevel", 0);
            emptyResponse.put("answer", "");
            emptyResponse.put("experimentId", experimentId);
            emptyResponse.put("runId", runId);
            emptyResponse.put("message", "未检测到语音内容");
            return ResponseEntity.ok(emptyResponse);
        }

        DangerOperation danger = monitorService.detectDanger(text);
        boolean isQuestion = text.contains("？") || text.contains("?") || text.contains("什么") ||
                            text.contains("为什么") || text.contains("怎么") || text.contains("如何");

        Map<String, Object> response = new java.util.HashMap<>();
        response.put("text", text);
        response.put("confidence", 0.85);
        response.put("language", "zh-CN");
        response.put("status", "COMPLETED");
        response.put("experimentId", experimentId);
        response.put("runId", runId);
        response.put("isDanger", danger != null);
        response.put("isQuestion", isQuestion);
        response.put("commandType", voiceCommandType(text));
        response.put("dangerLevel", danger != null ? danger.getLevel() : 0);
        response.put("dangerWarning", danger != null ? monitorService.getWarning(danger) : "");
        response.put("answer", "");
        response.put("message", "");

        if (danger != null) {
            response.put("dangerWarning", monitorService.getWarning(danger));
            response.put("dangerLevel", danger.getLevel());
        }

        if (isQuestion) {
            QARequest qaReq = new QARequest(studentId, text, "语音提问");
            qaReq.setExperimentId(experimentId);
            qaReq.setRunId(runId);
            qaReq.setSource("voice_text");
            QAResponse qaResp = smartQAService.answer(qaReq);
            qaLogService.record(qaReq, qaResp, "voice_text");
            response.put("answer", qaResp.getAnswer());
            response.put("accurate", qaResp.isAccurate());
        }

        return ResponseEntity.ok(response);
    }

    @PostMapping("/vision/upload")
    public ResponseEntity<Map<String, Object>> uploadVisionData(@RequestBody Map<String, Object> body) {
        String studentId = textValue(body.get("studentId"), "unknown");
        String experimentId = textValue(body.get("experimentId"), "");
        String runId = textValue(body.get("runId"), "");
        int gestureCount = body.containsKey("gestureCount") ? ((Number) body.get("gestureCount")).intValue() : 0;
        int dangerCount = body.containsKey("dangerCount") ? ((Number) body.get("dangerCount")).intValue() : 0;
        String currentGesture = textValue(body.get("currentGesture"), "None");
        int detectedObjects = body.containsKey("detectedObjects") ? ((Number) body.get("detectedObjects")).intValue() : 0;

        Map<String, Object> response = Map.of(
            "status", "RECORDED",
            "studentId", studentId,
            "experimentId", experimentId,
            "runId", runId,
            "gestureCount", gestureCount,
            "dangerCount", dangerCount,
            "currentGesture", currentGesture,
            "detectedObjects", detectedObjects,
            "message", "视觉数据已记录"
        );
        return ResponseEntity.ok(response);
    }

    @GetMapping("/experiments/list")
    public ResponseEntity<List<Map<String, Object>>> getExperimentList() {
        return ResponseEntity.ok(chemVRService.getExperimentList());
    }

    @GetMapping("/hints/{experimentId}")
    public ResponseEntity<Map<String, Object>> getExperimentHints(@PathVariable String experimentId) {
        return ResponseEntity.ok(chemVRService.getExperimentHints(experimentId));
    }

    @PostMapping("/autonomous/start")
    public ResponseEntity<Map<String, Object>> startAutonomousMode(@RequestBody Map<String, Object> body) {
        String studentId = (String) body.getOrDefault("studentId", "unknown");
        String experimentId = (String) body.getOrDefault("experimentId", "unknown");
        boolean enableHints = Boolean.TRUE.equals(body.getOrDefault("enableHints", true));
        boolean enableDangerWarning = Boolean.TRUE.equals(body.getOrDefault("enableDangerWarning", true));

        Map<String, Object> response = Map.of(
            "status", "STARTED",
            "studentId", studentId,
            "experimentId", experimentId,
            "enableHints", enableHints,
            "enableDangerWarning", enableDangerWarning,
            "message", "自主学习模式已启动"
        );
        return ResponseEntity.ok(response);
    }

    @PostMapping("/speech/recognize")
    public ResponseEntity<Map<String, Object>> recognizeSpeech(
            @RequestParam("audio") MultipartFile audioFile,
            @RequestParam(value = "sampleRate", defaultValue = "16000") int sampleRate,
            @RequestParam(value = "studentId", defaultValue = "unknown") String studentId,
            @RequestParam(value = "experimentId", defaultValue = "") String experimentId,
            @RequestParam(value = "runId", defaultValue = "") String runId,
            @RequestParam(value = "deferAnswer", defaultValue = "false") boolean deferAnswer) {
        validateAudio(audioFile);
        try {
            byte[] audioData = audioFile.getBytes();
            Map<String, Object> result = mutableCopy(voskSpeechService.recognizeAudio(audioData, sampleRate, studentId));
            enrichRecognizedSpeech(result, studentId, experimentId, runId, "vosk", deferAnswer);

            return ResponseEntity.ok(result);
        } catch (Exception e) {
            return ResponseEntity.internalServerError().body(
                speechError(e.getMessage(), "", studentId, experimentId, runId));
        }
    }

    @PostMapping("/speech/stream/start")
    public ResponseEntity<Map<String, Object>> startSpeechStream(@RequestBody Map<String, Object> body) {
        String sessionId = textValue(body.get("sessionId"), java.util.UUID.randomUUID().toString());
        String studentId = textValue(body.get("studentId"), "unknown");
        int sampleRate = body.containsKey("sampleRate") ? ((Number) body.get("sampleRate")).intValue() : 16000;
        String runId = textValue(body.get("runId"), "");
        String experimentId = textValue(body.get("experimentId"), "");

        Map<String, Object> result = mutableCopy(voskSpeechService.startStreamingSession(sessionId, sampleRate));
        ensureSpeechFields(result);
        result.put("studentId", studentId);
        result.put("experimentId", experimentId);
        result.put("runId", runId);
        return ResponseEntity.ok(result);
    }

    @PostMapping("/speech/stream/chunk")
    public ResponseEntity<Map<String, Object>> processSpeechChunk(
            @RequestParam("audio") MultipartFile audioChunk,
            @RequestParam("sessionId") String sessionId,
            @RequestParam(value = "studentId", defaultValue = "unknown") String studentId,
            @RequestParam(value = "experimentId", defaultValue = "") String experimentId,
            @RequestParam(value = "runId", defaultValue = "") String runId) {
        validateAudio(audioChunk);
        try {
            byte[] chunkData = audioChunk.getBytes();
            Map<String, Object> result = mutableCopy(voskSpeechService.processStreamingChunk(sessionId, chunkData));
            ensureSpeechFields(result);
            result.put("studentId", studentId);
            result.put("experimentId", experimentId);
            result.put("runId", runId);
            return ResponseEntity.ok(result);
        } catch (Exception e) {
            return ResponseEntity.internalServerError().body(
                speechError(e.getMessage(), sessionId, studentId, experimentId, runId));
        }
    }

    @PostMapping("/speech/stream/end")
    public ResponseEntity<Map<String, Object>> endSpeechStream(@RequestBody Map<String, Object> body) {
        String sessionId = textValue(body.get("sessionId"), "");
        String studentId = textValue(body.get("studentId"), "unknown");
        String experimentId = textValue(body.get("experimentId"), "");
        String runId = textValue(body.get("runId"), "");
        Map<String, Object> result = mutableCopy(voskSpeechService.endStreamingSession(sessionId));
        enrichRecognizedSpeech(result, studentId, experimentId, runId, "vosk_stream",
                Boolean.TRUE.equals(body.get("deferAnswer")));

        return ResponseEntity.ok(result);
    }

    @PostMapping("/vision/analyze")
    public ResponseEntity<Map<String, Object>> analyzeVisionImage(
            @RequestParam("image") MultipartFile imageFile,
            @RequestParam(value = "studentId", defaultValue = "unknown") String studentId,
            @RequestParam(value = "experimentId", defaultValue = "") String experimentId,
            @RequestParam(value = "runId", defaultValue = "") String runId,
            @RequestParam(value = "handX", required = false) Double handX,
            @RequestParam(value = "handY", required = false) Double handY,
            @RequestParam(value = "handZ", required = false) Double handZ) {
        validateImage(imageFile);
        try {
            byte[] imageData = imageFile.getBytes();
            Map<String, Object> context = new java.util.HashMap<>();
            context.put("studentId", studentId);
            context.put("experimentId", experimentId);
            context.put("runId", runId);
            if (handX != null) context.put("handX", handX);
            if (handY != null) context.put("handY", handY);
            if (handZ != null) context.put("handZ", handZ);

            Map<String, Object> result = mutableCopy(openCVVisionService.analyzeImage(imageData, context));
            result.put("experimentId", experimentId);
            result.put("runId", runId);

            if (result.containsKey("dangerAlerts")) {
                @SuppressWarnings("unchecked")
                List<Map<String, Object>> alerts = (List<Map<String, Object>>) result.get("dangerAlerts");
                for (Map<String, Object> alert : alerts) {
                    if ("CRITICAL".equals(alert.get("level"))) {
                        String msg = alert.getOrDefault("message", "").toString();
                        OperationUpload upload = new OperationUpload();
                        upload.setStudentId(studentId);
                        upload.setExperimentId(experimentId);
                        upload.setRunId(runId);
                        upload.setOperation("视觉检测-危险: " + msg);
                        upload.setOperationType("VISION_DANGER");
                        logService.recordOperation(upload);
                    }
                }
            }

            return ResponseEntity.ok(result);
        } catch (Exception e) {
            Map<String, Object> error = new java.util.HashMap<>();
            error.put("status", "ERROR");
            error.put("message", e.getMessage());
            error.put("engine", "opencv");
            error.put("experimentId", experimentId);
            error.put("runId", runId);
            return ResponseEntity.internalServerError().body(error);
        }
    }

    @PostMapping("/vision/frame")
    public ResponseEntity<Map<String, Object>> analyzeVisionFrame(@RequestBody Map<String, Object> body) {
        try {
            String frameDataBase64 = textValue(body.get("frameData"), "");
            int width = body.containsKey("width") ? ((Number) body.get("width")).intValue() : 640;
            int height = body.containsKey("height") ? ((Number) body.get("height")).intValue() : 480;
            String topLevelStudentId = textValue(body.get("studentId"), "");
            String topLevelExperimentId = textValue(body.get("experimentId"), "");
            String topLevelRunId = textValue(body.get("runId"), "");

            if (frameDataBase64.isEmpty()) {
                Map<String, Object> error = new java.util.HashMap<>();
                error.put("status", "ERROR");
                error.put("message", "缺少frameData");
                error.put("studentId", textValue(body.get("studentId"), "unknown"));
                error.put("experimentId", textValue(body.get("experimentId"), ""));
                error.put("runId", textValue(body.get("runId"), ""));
                return ResponseEntity.badRequest().body(error);
            }

            byte[] frameData = java.util.Base64.getDecoder().decode(frameDataBase64);

            @SuppressWarnings("unchecked")
            Map<String, Object> vrContext = new java.util.HashMap<>();
            Object contextValue = body.get("context");
            if (contextValue instanceof Map<?, ?> contextMap) {
                contextMap.forEach((key, value) -> vrContext.put(String.valueOf(key), value));
            }
            String studentId = textValue(topLevelStudentId, textValue(vrContext.get("studentId"), "unknown"));
            String experimentId = textValue(topLevelExperimentId, textValue(vrContext.get("experimentId"), ""));
            String runId = textValue(topLevelRunId, textValue(vrContext.get("runId"), ""));
            vrContext.put("studentId", studentId);
            vrContext.put("experimentId", experimentId);
            vrContext.put("runId", runId);

            Map<String, Object> result = mutableCopy(openCVVisionService.analyzeFrame(frameData, width, height, vrContext));
            result.put("studentId", studentId);
            result.put("experimentId", experimentId);
            result.put("runId", runId);
            return ResponseEntity.ok(result);
        } catch (Exception e) {
            Map<String, Object> error = new java.util.HashMap<>();
            error.put("status", "ERROR");
            error.put("message", e.getMessage());
            error.put("studentId", textValue(body.get("studentId"), "unknown"));
            error.put("experimentId", textValue(body.get("experimentId"), ""));
            error.put("runId", textValue(body.get("runId"), ""));
            return ResponseEntity.internalServerError().body(error);
        }
    }

    @GetMapping("/speech/status")
    public ResponseEntity<Map<String, Object>> getSpeechStatus() {
        return ResponseEntity.ok(voskSpeechService.getStatus());
    }

    @GetMapping("/vision/status")
    public ResponseEntity<Map<String, Object>> getVisionStatus() {
        return ResponseEntity.ok(openCVVisionService.getStatus());
    }

    /** Normalize optional multipart/JSON metadata without throwing on nulls. */
    private static final java.util.Set<String> ALLOWED_AUDIO_TYPES = java.util.Set.of(
            "audio/wav", "audio/x-wav", "audio/webm", "audio/ogg", "audio/mpeg",
            "audio/mp4", "audio/aac", "audio/pcm", "audio/x-pcm", "application/octet-stream");
    private static final java.util.Set<String> ALLOWED_IMAGE_TYPES = java.util.Set.of(
            "image/jpeg", "image/png", "image/webp", "image/bmp", "application/octet-stream");
    private static final long MAX_AUDIO_BYTES = 10 * 1024 * 1024;  // 10MB
    private static final long MAX_IMAGE_BYTES = 10 * 1024 * 1024;  // 10MB

    private void validateAudio(org.springframework.web.multipart.MultipartFile file) {
        if (file == null || file.isEmpty())
            throw new IllegalArgumentException("音频文件不能为空");
        String ct = file.getContentType();
        if (ct == null || !ALLOWED_AUDIO_TYPES.contains(ct.toLowerCase()))
            throw new IllegalArgumentException("不支持的音频格式: " + ct + "（允许 wav/webm/ogg/mp3/m4a/aac）");
        if (file.getSize() > MAX_AUDIO_BYTES)
            throw new IllegalArgumentException("音频文件过大: " + file.getSize() + " bytes（上限 10MB）");
    }

    private void validateImage(org.springframework.web.multipart.MultipartFile file) {
        if (file == null || file.isEmpty())
            throw new IllegalArgumentException("图片文件不能为空");
        String ct = file.getContentType();
        if (ct == null || !ALLOWED_IMAGE_TYPES.contains(ct.toLowerCase()))
            throw new IllegalArgumentException("不支持的图片格式: " + ct + "（允许 jpg/png/webp/bmp）");
        if (file.getSize() > MAX_IMAGE_BYTES)
            throw new IllegalArgumentException("图片文件过大: " + file.getSize() + " bytes（上限 10MB）");
    }

    private String textValue(Object value, String fallback) {
        if (value == null) return fallback;
        String text = String.valueOf(value).trim();
        return text.isEmpty() ? fallback : text;
    }

    private Map<String, Object> mutableCopy(Map<String, Object> source) {
        return source == null ? new java.util.HashMap<>() : new java.util.HashMap<>(source);
    }

    private void ensureSpeechFields(Map<String, Object> result) {
        result.putIfAbsent("status", "ERROR");
        result.putIfAbsent("text", "");
        result.putIfAbsent("confidence", 0.0);
        result.putIfAbsent("commandType", "none");
        result.putIfAbsent("isQuestion", false);
        result.putIfAbsent("isDanger", false);
        result.putIfAbsent("dangerLevel", 0);
        result.putIfAbsent("answer", "");
    }

    private Map<String, Object> speechError(String message, String sessionId,
                                             String studentId, String experimentId, String runId) {
        Map<String, Object> error = new java.util.HashMap<>();
        error.put("status", "ERROR");
        error.put("sessionId", sessionId == null ? "" : sessionId);
        error.put("text", "");
        error.put("confidence", 0.0);
        error.put("commandType", "none");
        error.put("isQuestion", false);
        error.put("isDanger", false);
        error.put("dangerLevel", 0);
        error.put("answer", "");
        error.put("engine", "vosk");
        error.put("message", message == null ? "语音识别失败" : message);
        error.put("studentId", studentId);
        error.put("experimentId", experimentId);
        error.put("runId", runId);
        return error;
    }

    private String voiceCommandType(String text) {
        if (text == null || text.isBlank()) return "none";
        if (containsAny(text, "确认", "是的", "确定", "好的", "同意", "执行")) return "confirm";
        if (containsAny(text, "取消", "停止", "不要", "放弃", "算了", "拒绝")) return "cancel";
        if (containsAny(text, "下一步", "继续实验", "下一个", "前进")) return "next_step";
        if (containsAny(text, "上一步", "返回", "上一个", "后退")) return "previous_step";
        if (containsAny(text, "重复", "再说一遍", "再讲一次")) return "repeat";
        if (containsAny(text, "帮助", "帮忙", "怎么操作", "提示", "指引")) return "help";
        if (containsAny(text, "重置", "重新开始", "重来", "重做")) return "restart";
        if (containsAny(text, "暂停", "等一下", "停一下")) return "pause";
        if (containsAny(text, "恢复", "开始")) return "resume";
        return "none";
    }

    private boolean containsAny(String text, String... keywords) {
        for (String keyword : keywords) {
            if (text.contains(keyword)) return true;
        }
        return false;
    }

    private void enrichRecognizedSpeech(Map<String, Object> result, String studentId,
                                        String experimentId, String runId, String source, boolean deferAnswer) {
        ensureSpeechFields(result);
        result.put("studentId", studentId);
        result.put("experimentId", experimentId);
        result.put("runId", runId);
        result.putIfAbsent("engine", "vosk");

        if (!"COMPLETED".equals(result.get("status"))) return;
        String text = textValue(result.get("text"), "");
        if (text.isEmpty()) return;

        boolean isQuestion = Boolean.TRUE.equals(result.get("isQuestion")) ||
                text.contains("？") || text.contains("?") || text.contains("什么") ||
                text.contains("为什么") || text.contains("怎么") || text.contains("如何");
        DangerOperation danger = isQuestion ? null : monitorService.detectDanger(text);
        result.put("isDanger", danger != null);
        result.put("isQuestion", isQuestion);

        if (danger != null) {
            result.put("dangerWarning", monitorService.getWarning(danger));
            result.put("dangerLevel", danger.getLevel());
        }

        if (!isQuestion) return;
        if (deferAnswer) {
            result.put("answerDeferred", true);
            return;
        }
        QARequest qaReq = new QARequest(studentId, text, "语音提问");
        qaReq.setExperimentId(experimentId);
        qaReq.setRunId(runId);
        qaReq.setSource(source);
        QAResponse qaResp = smartQAService.answer(qaReq);
        qaLogService.record(qaReq, qaResp, source);
        result.put("answer", qaResp == null ? "" : qaResp.getAnswer());
        result.put("accurate", qaResp != null && qaResp.isAccurate());
    }

    @PostMapping("/qa/offline")
    public ResponseEntity<Map<String, Object>> askOfflineQA(@RequestBody Map<String, Object> body) {
        String question = (String) body.getOrDefault("question", "");
        String studentId = (String) body.getOrDefault("studentId", "unknown");

        Map<String, Object> result = smartQAService.answerOffline(question, studentId);

        String answer = result.get("answer") != null ? result.get("answer").toString() : "";
        qaLogService.record(studentId, null, question, answer, "", Boolean.TRUE.equals(result.get("accurate")), "offline");

        if (!answer.isEmpty()) {
            DangerOperation danger = monitorService.detectDanger(answer);
            result.put("isDanger", danger != null);
            if (danger != null) {
                result.put("dangerWarning", monitorService.getWarning(danger));
                result.put("dangerLevel", danger.getLevel());
            }
        }

        return ResponseEntity.ok(result);
    }

    @GetMapping("/qa/offline/status")
    public ResponseEntity<Map<String, Object>> getOfflineQAStatus() {
        Map<String, Object> status = new java.util.HashMap<>();
        status.put("engine", "offline-knowledge-base");
        status.put("knowledgeBaseSize", smartQAService.getKnowledgeBaseSize());
        status.put("topics", smartQAService.getAllTopics());
        return ResponseEntity.ok(status);
    }

    @GetMapping("/system/status")
    public ResponseEntity<Map<String, Object>> getSystemStatus() {
        Map<String, Object> status = new java.util.HashMap<>();
        Map<String, Object> qaStatus = smartQAService.getEngineStatus();
        status.put("speech", voskSpeechService.getStatus());
        status.put("vision", openCVVisionService.getStatus());
        status.put("qa", qaStatus);
        status.put("allOffline", !Boolean.TRUE.equals(qaStatus.get("llmEnabled")));
        status.put("networkRequired", false);
        return ResponseEntity.ok(status);
    }
}
