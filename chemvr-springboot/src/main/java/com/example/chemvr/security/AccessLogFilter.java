package com.example.chemvr.security;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;

/**
 * 请求访问日志过滤器：记录每个 HTTP 请求的方法、路径、状态码、耗时(ms)、客户端IP。
 *
 * <p>慢请求（>1000ms）用 WARN 级别记录，便于性能排查；
 * 静态资源（/assets/、/h2-console/）和 actuator 健康检查不记录，避免日志噪音。</p>
 */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE + 10)
public class AccessLogFilter extends OncePerRequestFilter {

    private static final Logger log = LoggerFactory.getLogger("ACCESS_LOG");
    private static final long SLOW_REQUEST_THRESHOLD_MS = 1000L;

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response,
                                    FilterChain filterChain) throws ServletException, IOException {
        String path = request.getRequestURI();
        // 跳过静态资源和健康检查，减少日志噪音
        if (path.startsWith("/assets/") || path.startsWith("/h2-console")
                || path.equals("/actuator/health") || path.equals("/actuator/prometheus")) {
            filterChain.doFilter(request, response);
            return;
        }

        long start = System.currentTimeMillis();
        try {
            filterChain.doFilter(request, response);
        } finally {
            long duration = System.currentTimeMillis() - start;
            int status = response.getStatus();
            String ip = resolveIp(request);
            String message = String.format("%s %s -> %d (%dms) ip=%s",
                    request.getMethod(), path, status, duration, ip);
            if (duration >= SLOW_REQUEST_THRESHOLD_MS) {
                log.warn("SLOW {}", message);
            } else if (status >= 500) {
                log.error("ERROR {}", message);
            } else if (status >= 400) {
                log.info("CLIENT_ERR {}", message);
            } else {
                log.info(message);
            }
        }
    }

    private String resolveIp(HttpServletRequest request) {
        String xf = request.getHeader("X-Forwarded-For");
        if (xf != null && !xf.isBlank()) return xf.split(",")[0].trim();
        return request.getRemoteAddr();
    }
}
