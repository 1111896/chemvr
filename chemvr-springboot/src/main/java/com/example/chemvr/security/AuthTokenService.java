package com.example.chemvr.security;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;

import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.Instant;
import java.util.Base64;

/**
 * 无状态教师端鉴权 Token 服务。
 *
 * <p>Token 结构：Base64Url(payload "username|expiry" + "|" + HMAC-SHA256(secret, payload))。
 * 校验时不访问数据库/内存，适合 SSE 断线重连与水平扩展。</p>
 */
@Service
public class AuthTokenService {

    private final String secret;
    private final long ttlSeconds;

    public AuthTokenService(
            @Value("${chemvr.security.token-secret:chemvr-default-secret-change-me}") String secret,
            @Value("${chemvr.security.token-ttl-hours:12}") long ttlHours) {
        this.secret = secret;
        this.ttlSeconds = ttlHours * 3600L;
    }

    /** 签发 token，返回编码后的完整 token 字符串。 */
    public String issue(String username) {
        long expiry = Instant.now().getEpochSecond() + ttlSeconds;
        String payload = username + "|" + expiry;
        String raw = payload + "|" + sign(payload);
        return Base64.getUrlEncoder().withoutPadding().encodeToString(raw.getBytes(StandardCharsets.UTF_8));
    }

    /**
     * 校验 token。
     *
     * @return 有效时返回用户名，无效/过期返回 null
     */
    public String verify(String token) {
        if (token == null || token.isBlank()) {
            return null;
        }
        try {
            String decoded = new String(Base64.getUrlDecoder().decode(token), StandardCharsets.UTF_8);
            int lastSep = decoded.lastIndexOf('|');
            if (lastSep <= 0) {
                return null;
            }
            String payload = decoded.substring(0, lastSep);
            String signature = decoded.substring(lastSep + 1);
            if (!MessageDigest.isEqual(
                    signature.getBytes(StandardCharsets.UTF_8),
                    sign(payload).getBytes(StandardCharsets.UTF_8))) {
                return null;
            }
            String[] parts = payload.split("\\|");
            if (parts.length != 2) {
                return null;
            }
            long expiry;
            try {
                expiry = Long.parseLong(parts[1]);
            } catch (NumberFormatException e) {
                return null;
            }
            if (Instant.now().getEpochSecond() >= expiry) {
                return null;
            }
            return parts[0];
        } catch (IllegalArgumentException e) {
            // Base64 解码失败视为无效 token
            return null;
        }
    }

    public long getTtlSeconds() {
        return ttlSeconds;
    }

    private String sign(String payload) {
        try {
            Mac mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(secret.getBytes(StandardCharsets.UTF_8), "HmacSHA256"));
            return Base64.getUrlEncoder().withoutPadding()
                    .encodeToString(mac.doFinal(payload.getBytes(StandardCharsets.UTF_8)));
        } catch (Exception e) {
            throw new IllegalStateException("HMAC-SHA256 unavailable", e);
        }
    }
}
