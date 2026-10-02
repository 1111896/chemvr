package com.example.chemvr.security;

import io.jsonwebtoken.Claims;
import io.jsonwebtoken.Jwts;
import io.jsonwebtoken.security.Keys;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;

import javax.crypto.SecretKey;
import java.nio.charset.StandardCharsets;
import java.time.Instant;
import java.util.Date;

/**
 * 无状态教师端鉴权 Token 服务（标准 JWT / HS256）。
 *
 * <p>Token 为标准三段式 {@code header.payload.signature}：
 * Header {@code {"alg":"HS256","typ":"JWT"}}，Payload {@code {"sub","iat","exp"}}，
 * Signature {@code HMAC-SHA256(base64(header)+"."+base64(payload), secret)}。
 * 可在 jwt.io 等工具直接解码；校验不访问数据库/内存，适合 SSE 断线重连与水平扩展。</p>
 */
@Service
public class AuthTokenService {

    private final SecretKey key;
    private final long ttlSeconds;

    public AuthTokenService(
            @Value("${chemvr.security.token-secret:chemvr-dev-secret-key-please-change-in-prod-0123456789}") String secret,
            @Value("${chemvr.security.token-ttl-hours:12}") long ttlHours) {
        // HS256 要求密钥至少 256 bit（32 字节）；不足则用密钥派生补齐，保证可启动
        byte[] raw = secret.getBytes(StandardCharsets.UTF_8);
        byte[] keyBytes = new byte[32];
        for (int i = 0; i < keyBytes.length; i++) {
            keyBytes[i] = i < raw.length ? raw[i] : (byte) i;
        }
        this.key = Keys.hmacShaKeyFor(keyBytes);
        this.ttlSeconds = ttlHours * 3600L;
    }

    /** 签发标准 JWT。 */
    public String issue(String username) {
        Instant now = Instant.now();
        return Jwts.builder()
                .subject(username)
                .issuedAt(Date.from(now))
                .expiration(Date.from(now.plusSeconds(ttlSeconds)))
                .signWith(key, Jwts.SIG.HS256)
                .compact();
    }

    /**
     * 校验 JWT。
     *
     * @return 有效时返回 subject（用户名），无效/过期返回 null
     */
    public String verify(String token) {
        if (token == null || token.isBlank()) {
            return null;
        }
        try {
            Claims claims = Jwts.parser()
                    .verifyWith(key)
                    .build()
                    .parseSignedClaims(token)
                    .getPayload();
            return claims.getSubject();
        } catch (Exception e) {
            // 签名错误/过期/格式非法一律视为无效 token
            return null;
        }
    }

    public long getTtlSeconds() {
        return ttlSeconds;
    }
}
