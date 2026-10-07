package com.example.chemvr.service;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.*;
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

    private final RestTemplate restTemplate;
    private final String pythonBaseUrl;
    private final int timeoutMs;

    public PythonAiClient(
            @Value("${chemvr.ai.python-url:http://localhost:8090}") String pythonBaseUrl,
            @Value("${chemvr.ai.timeout-ms:8000}") int timeoutMs) {
        this.pythonBaseUrl = pythonBaseUrl.replaceAll("/$", "");
        this.timeoutMs = timeoutMs;
        this.restTemplate = new RestTemplate();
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

            ResponseEntity<Map> resp = restTemplate.exchange(url, HttpMethod.POST, entity, Map.class);
            if (resp.getStatusCode().is2xxSuccessful() && resp.getBody() != null) {
                Object answer = resp.getBody().get("answer");
                if (answer != null && !answer.toString().isBlank()) {
                    return answer.toString();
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
            ResponseEntity<Map> resp = restTemplate.getForEntity(url, Map.class);
            return resp.getBody();
        } catch (Exception e) {
            return Map.of("status", "DOWN", "error", e.getMessage());
        }
    }

    public boolean isAvailable() {
        try {
            String url = pythonBaseUrl + "/health";
            ResponseEntity<String> resp = restTemplate.getForEntity(url, String.class);
            return resp.getStatusCode().is2xxSuccessful();
        } catch (Exception e) {
            return false;
        }
    }
}
