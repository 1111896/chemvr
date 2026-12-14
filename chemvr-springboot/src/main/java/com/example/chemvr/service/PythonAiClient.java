package com.example.chemvr.service;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.*;
import org.springframework.http.client.SimpleClientHttpRequestFactory;
import org.springframework.stereotype.Service;
import org.springframework.web.client.RestTemplate;

import java.util.Map;

/**
 * Python AI 服务客户端：调用 Python FastAPI (8090) 的 LLM 答疑接口。
 *
 * <p>Python 端会根据 .env 中的 LLM_API_KEY 决定是否调用大模型；
 * 未配置 Key 时 Python 返回本地知识库兜底答案。Java 端调用失败时
 * 由调用方（SmartQAService）降级到 Java 本地知识库。</p>
 */
@Service
public class PythonAiClient {

    private static final Logger log = LoggerFactory.getLogger(PythonAiClient.class);

    public static final class AnswerResult {
        private final String answer;
        private final String engine;
        private final boolean accurate;
        private final boolean usedRetrieval;

        private AnswerResult(String answer, String engine, boolean accurate, boolean usedRetrieval) {
            this.answer = answer;
            this.engine = engine;
            this.accurate = accurate;
            this.usedRetrieval = usedRetrieval;
        }

        public String getAnswer() { return answer; }
        public String getEngine() { return engine; }
        public boolean isAccurate() { return accurate; }
        public boolean isUsedRetrieval() { return usedRetrieval; }
    }

    private final RestTemplate qaRestTemplate;
    private final RestTemplate healthRestTemplate;
    private final RestTemplate speechRestTemplate;
    private final String pythonBaseUrl;
    private final int qaTimeoutMs;

    @Autowired
    public PythonAiClient(
            @Value("${chemvr.ai.python-url:http://localhost:8090}") String pythonBaseUrl,
            @Value("${chemvr.ai.health-timeout-ms:2000}") int healthTimeoutMs,
            @Value("${chemvr.ai.qa-timeout-ms:55000}") int qaTimeoutMs) {
        this.pythonBaseUrl = pythonBaseUrl.replaceAll("/$", "");
        this.qaTimeoutMs = Math.max(5000, qaTimeoutMs);
        this.qaRestTemplate = new RestTemplate(requestFactory(3000, this.qaTimeoutMs));
        this.healthRestTemplate = new RestTemplate(
                requestFactory(Math.max(500, healthTimeoutMs), Math.max(500, healthTimeoutMs)));
        this.speechRestTemplate = new RestTemplate(requestFactory(2000, 16000));
    }

    public PythonAiClient(String pythonBaseUrl, int timeoutMs) {
        this(pythonBaseUrl, timeoutMs, Math.max(55000, timeoutMs));
    }

    private static SimpleClientHttpRequestFactory requestFactory(int connectTimeoutMs, int readTimeoutMs) {
        SimpleClientHttpRequestFactory factory = new SimpleClientHttpRequestFactory();
        factory.setConnectTimeout(connectTimeoutMs);
        factory.setReadTimeout(readTimeoutMs);
        return factory;
    }

    /**
     * 调用 Python AI 答疑接口。
     *
     * @param question     学生问题
     * @param context      实验上下文
     * @param studentId    学生ID
     * @param experimentId 实验ID
     * @param runId        运行ID
     * @return LLM 回答文本，失败返回 null（调用方降级）
     */
    public String askQuestion(String question, String context, String studentId,
                              String experimentId, String runId) {
        AnswerResult result = askQuestionWithMetadata(
                question, context, studentId, experimentId, runId);
        return result == null ? null : result.getAnswer();
    }

    public AnswerResult askQuestionWithMetadata(String question, String context, String studentId,
                                               String experimentId, String runId) {
        try {
            String url = pythonBaseUrl + "/api/vr/qa";
            Map<String, Object> payload = Map.of(
                    "question", question,
                    "context", context != null ? context : "",
                    "studentId", studentId != null ? studentId : "unknown",
                    "experimentId", experimentId != null ? experimentId : "unknown",
                    "runId", runId != null ? runId : "default"
            );
            HttpHeaders headers = new HttpHeaders();
            headers.setContentType(MediaType.APPLICATION_JSON);
            HttpEntity<Map<String, Object>> entity = new HttpEntity<>(payload, headers);

            ResponseEntity<Map> resp = qaRestTemplate.exchange(url, HttpMethod.POST, entity, Map.class);
            if (resp.getStatusCode().is2xxSuccessful() && resp.getBody() != null) {
                Object answer = resp.getBody().get("answer");
                if (answer != null && !answer.toString().isBlank()) {
                    Object engine = resp.getBody().get("engine");
                    return new AnswerResult(
                            answer.toString(),
                            engine == null ? "python-ai" : engine.toString(),
                            Boolean.TRUE.equals(resp.getBody().get("accurate")),
                            Boolean.TRUE.equals(resp.getBody().get("usedRetrieval")));
                }
            }
            return null;
        } catch (Exception e) {
            log.debug("Python AI 答疑调用失败，降级本地知识库: {}", e.getMessage());
            return null;
        }
    }

    /** 检查 Python AI 服务是否可用（含 LLM 配置状态） */
    public Map<String, Object> getStatus() {
        try {
            String url = pythonBaseUrl + "/health";
            ResponseEntity<Map> resp = healthRestTemplate.getForEntity(url, Map.class);
            return resp.getBody();
        } catch (Exception e) {
            return Map.of("status", "DOWN", "error", e.getMessage());
        }
    }

    public boolean isAvailable() {
        try {
            String url = pythonBaseUrl + "/health";
            ResponseEntity<String> resp = healthRestTemplate.getForEntity(url, String.class);
            return resp.getStatusCode().is2xxSuccessful();
        } catch (Exception e) {
            return false;
        }
    }

    public int getQaTimeoutMs() {
        return qaTimeoutMs;
    }

    public ResponseEntity<byte[]> synthesizeSpeech(String text) {
        try {
            ResponseEntity<byte[]> result = speechRestTemplate.postForEntity(
                    pythonBaseUrl + "/api/vr/tts/speak", Map.of("text", text), byte[].class);
            MediaType type = result.getHeaders().getContentType();
            byte[] audio = result.getBody();
            if (type != null && "audio".equals(type.getType()) && audio != null && audio.length > 44)
                return ResponseEntity.ok().contentType(type).body(audio);
        } catch (Exception e) {
            log.debug("Python TTS unavailable: {}", e.getClass().getSimpleName());
        }
        return ResponseEntity.status(HttpStatus.BAD_GATEWAY).build();
    }
}
