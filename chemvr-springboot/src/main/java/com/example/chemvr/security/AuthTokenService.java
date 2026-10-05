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
 * <p>支持双 Token 机制：
 * <ul>
 *   <li><b>Access Token</b>（type=access，默认 12h）：用于业务接口鉴权</li>
 *   <li><b>Refresh Token</b>（type=refresh，默认 7d）：仅用于 /auth/refresh 换取新 access token</li>
 * </ul>
 * Token 为标准三段式 {@code header.payload.signature}，可在 jwt.io 解码；
 * 校验不访问数据库/内存，适合 SSE 断线重连与水平扩展。</p>
 */
@Service
public class AuthTokenService {

    private static final String CLAIM_TYPE = "type";
    private static final String TYPE_ACCESS = "access";
    private static final String TYPE_REFRESH = "refresh";

    private final SecretKey key;
    private final long ttlSeconds;
    private final long refreshTtlSeconds;

    public AuthTokenService(
            @Value("${chemvr.security.token-secret:chemvr-dev-secret-key-please-change-in-prod-0123456789}") String secret,
            @Value("${chemvr.security.token-ttl-hours:12}") long ttlHours,
            @Value("${chemvr.security.refresh-ttl-hours:168}") long refreshTtlHours) {
        byte[] raw = secret.getBytes(StandardCharsets.UTF_8);
        byte[] keyBytes = new byte[32];
        for (int i = 0; i < keyBytes.length; i++) {
            keyBytes[i] = i < raw.length ? raw[i] : (byte) i;
        }
        this.key = Keys.hmacShaKeyFor(keyBytes);
        this.ttlSeconds = ttlHours * 3600L;
        this.refreshTtlSeconds = refreshTtlHours * 3600L;
    }

    /** 签发 Access Token（业务接口用）。 */
    public String issue(String username) {
        return buildToken(username, TYPE_ACCESS, ttlSeconds);
    }

    /** 签发 Refresh Token（仅用于换取新 access token）。 */
    public String issueRefresh(String username) {
        return buildToken(username, TYPE_REFRESH, refreshTtlSeconds);
    }

    private String buildToken(String username, String type, long ttl) {
        Instant now = Instant.now();
        return Jwts.builder()
                .subject(username)
                .claim(CLAIM_TYPE, type)
                .issuedAt(Date.from(now))
                .expiration(Date.from(now.plusSeconds(ttl)))
                .signWith(key, Jwts.SIG.HS256)
                .compact();
    }

    /**
     * 校验 Access Token。
     *
     * @return 有效时返回 subject（用户名），无效/过期/类型不符返回 null
     */
    public String verify(String token) {
        Claims claims = parseClaims(token);
        if (claims == null) return null;
        if (!TYPE_ACCESS.equals(claims.get(CLAIM_TYPE, String.class))) return null;
        return claims.getSubject();
    }

    /**
     * 校验 Refresh Token 并返回用户名。
     *
     * @return 有效时返回 username，无效/过期/类型不符返回 null
     */
    public String verifyRefresh(String token) {
        Claims claims = parseClaims(token);
        if (claims == null) return null;
        if (!TYPE_REFRESH.equals(claims.get(CLAIM_TYPE, String.class))) return null;
        return claims.getSubject();
    }

    private Claims parseClaims(String token) {
        if (token == null || token.isBlank()) return null;
        try {
            return Jwts.parser()
                    .verifyWith(key)
                    .build()
                    .parseSignedClaims(token)
                    .getPayload();
        } catch (Exception e) {
            return null;
        }
    }

    public long getTtlSeconds() {
        return ttlSeconds;
    }

    public long getRefreshTtlSeconds() {
        return refreshTtlSeconds;
    }
}
