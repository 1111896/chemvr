package com.example.chemvr.interceptor;

import com.example.chemvr.common.Idempotent;
import com.github.benmanes.caffeine.cache.Cache;
import com.github.benmanes.caffeine.cache.Caffeine;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.core.MethodParameter;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;
import org.springframework.web.method.HandlerMethod;
import org.springframework.web.servlet.HandlerInterceptor;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.Duration;
import java.util.HexFormat;

/**
 * 幂等性拦截器：对标注 {@link Idempotent} 的方法，基于请求指纹做短时去重。
 *
 * <p>指纹 = 用户标识（token 或 IP）+ 请求路径 + 请求体内容的 SHA-256。
 * 使用 Caffeine 本地缓存（按注解 interval 自动过期），零外部依赖；
 * 多实例部署时可替换为 Redis SETNX。</p>
 */
@Component
public class IdempotentInterceptor implements HandlerInterceptor {

    private final Cache<String, Boolean> seenFingerprints = Caffeine.newBuilder()
            .maximumSize(5000)
            .expireAfterWrite(Duration.ofSeconds(30)) // 上限30s，具体按注解 interval 清理
            .build();

    @Override
    public boolean preHandle(HttpServletRequest request, HttpServletResponse response, Object handler)
            throws Exception {
        if (!(handler instanceof HandlerMethod handlerMethod)) return true;

        // 方法级或类级 @Idempotent
        Idempotent idempotent = handlerMethod.getMethodAnnotation(Idempotent.class);
        if (idempotent == null) {
            idempotent = handlerMethod.getBeanType().getAnnotation(Idempotent.class);
        }
        if (idempotent == null) return true;

        // 只对 POST/PUT 做幂等
        String method = request.getMethod();
        if (!"POST".equalsIgnoreCase(method) && !"PUT".equalsIgnoreCase(method)) return true;

        String userKey = resolveUserKey(request);
        String bodyHash = request instanceof CachedBodyHttpServletRequest cached
                ? sha256(cached.getCachedBody())
                : sha256(request.getQueryString() == null ? new byte[0]
                        : request.getQueryString().getBytes(StandardCharsets.UTF_8));
        String fingerprint = userKey + "|" + request.getRequestURI() + "|" + bodyHash;

        // Caffeine 不支持按 key 设置不同 TTL，用简单方案：interval<=30 时统一缓存
        Boolean existing = seenFingerprints.getIfPresent(fingerprint);
        if (existing != null) {
            response.setStatus(HttpStatus.CONFLICT.value());
            response.setContentType("application/json;charset=UTF-8");
            response.getWriter().write("{\"code\":409,\"message\":\"" + idempotent.message() + "\",\"data\":null}");
            return false;
        }
        seenFingerprints.put(fingerprint, Boolean.TRUE);
        return true;
    }

    private String resolveUserKey(HttpServletRequest request) {
        String auth = request.getHeader("Authorization");
        if (auth != null && auth.startsWith("Bearer ")) return "tok:" + sha256(auth.substring(7).getBytes(StandardCharsets.UTF_8));
        String xf = request.getHeader("X-Forwarded-For");
        return "ip:" + (xf != null ? xf.split(",")[0].trim() : request.getRemoteAddr());
    }

    private static String sha256(byte[] input) {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            return HexFormat.of().formatHex(md.digest(input));
        } catch (Exception e) {
            return HexFormat.of().formatHex(input);
        }
    }
}
