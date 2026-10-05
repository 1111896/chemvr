package com.example.chemvr.config;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.actuate.health.Health;
import org.springframework.boot.actuate.health.HealthIndicator;
import org.springframework.stereotype.Component;

import java.io.IOException;
import java.net.HttpURLConnection;
import java.net.URL;

/**
 * 自定义健康指标：Python AI 服务连通性检查。
 *
 * <p>注册为 actuator/health 的 {@code pythonAi} 组件，
 * 超时 3 秒未响应则标记 DOWN，便于监控大屏和容器编排判断服务可用性。</p>
 */
@Component("pythonAi")
public class PythonAiHealthIndicator implements HealthIndicator {

    private final String pythonHealthUrl;
    private final int timeoutMs;

    public PythonAiHealthIndicator(
            @Value("${chemvr.ai.python-url:http://localhost:8090}") String pythonBaseUrl,
            @Value("${chemvr.ai.health-timeout-ms:3000}") int timeoutMs) {
        this.pythonHealthUrl = pythonBaseUrl.replaceAll("/$", "") + "/health";
        this.timeoutMs = timeoutMs;
    }

    @Override
    public Health health() {
        try {
            URL url = new URL(pythonHealthUrl);
            HttpURLConnection conn = (HttpURLConnection) url.openConnection();
            conn.setConnectTimeout(timeoutMs);
            conn.setReadTimeout(timeoutMs);
            conn.setRequestMethod("GET");
            int code = conn.getResponseCode();
            conn.disconnect();
            if (code == 200) {
                return Health.up().withDetail("endpoint", pythonHealthUrl).withDetail("status", code).build();
            }
            return Health.down().withDetail("endpoint", pythonHealthUrl).withDetail("status", code).build();
        } catch (IOException e) {
            return Health.down().withDetail("endpoint", pythonHealthUrl)
                    .withDetail("error", e.getClass().getSimpleName() + ": " + e.getMessage()).build();
        }
    }
}
