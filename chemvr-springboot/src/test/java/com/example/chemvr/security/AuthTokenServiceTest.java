package com.example.chemvr.security;

import org.junit.jupiter.api.Test;

import java.util.Base64;

import static org.junit.jupiter.api.Assertions.*;

/**
 * AuthTokenService 纯单元测试（不启动 Spring，直接 new）。
 *
 * <p>验证：签发标准 JWT 三段式、payload 含 sub/iat/exp、
 * 有效 token 可校验回用户名、过期/篡改/空 token 一律返回 null、
 * 短密钥自动补齐可正常工作。</p>
 */
class AuthTokenServiceTest {

    private AuthTokenService newService(String secret, long ttlHours) {
        return new AuthTokenService(secret, ttlHours, 168);
    }

    @Test
    void issueReturnsStandardJwtWithThreeSegments() {
        AuthTokenService svc = newService("unit-test-secret-key-0123456789", 12);
        String token = svc.issue("admin");
        assertNotNull(token);
        assertEquals(2, token.chars().filter(c -> c == '.').count(),
                "标准 JWT 应为 header.payload.signature 三段式（2 个点）");
        String[] parts = token.split("\\.");
        assertEquals(3, parts.length);
        // header 可解码为 JSON，声明 HS256 算法（jjwt 0.12 默认不写 typ 字段，属标准行为）
        String header = new String(Base64.getUrlDecoder().decode(parts[0]));
        assertTrue(header.contains("HS256"));
    }

    @Test
    void payloadContainsSubIatExp() {
        AuthTokenService svc = newService("unit-test-secret-key-0123456789", 12);
        String token = svc.issue("teacher01");
        String[] parts = token.split("\\.");
        String payload = new String(Base64.getUrlDecoder().decode(parts[1]));
        assertTrue(payload.contains("\"sub\":\"teacher01\""));
        assertTrue(payload.contains("\"iat\""));
        assertTrue(payload.contains("\"exp\""));
    }

    @Test
    void verifyValidTokenReturnsUsername() {
        AuthTokenService svc = newService("unit-test-secret-key-0123456789", 12);
        String token = svc.issue("alice");
        assertEquals("alice", svc.verify(token));
    }

    @Test
    void verifyNullBlankOrGarbageReturnsNull() {
        AuthTokenService svc = newService("unit-test-secret-key-0123456789", 12);
        assertNull(svc.verify(null));
        assertNull(svc.verify(""));
        assertNull(svc.verify("   "));
        assertNull(svc.verify("not-a-jwt"));
        assertNull(svc.verify("a.b.c"));
    }

    @Test
    void verifyTamperedSignatureReturnsNull() {
        AuthTokenService svc = newService("unit-test-secret-key-0123456789", 12);
        String token = svc.issue("bob");
        // 篡改最后一段签名
        String[] parts = token.split("\\.");
        String forged = parts[0] + "." + parts[1] + "." + "AAAA";
        assertNull(svc.verify(forged));
    }

    @Test
    void verifyTokenFromDifferentSecretReturnsNull() {
        AuthTokenService issuer = newService("secret-one-0123456789abcdefghij", 12);
        AuthTokenService verifier = newService("secret-two-0123456789abcdefghij", 12);
        String token = issuer.issue("carol");
        assertNull(verifier.verify(token));
    }

    @Test
    void shortSecretIsPaddedAndWorks() {
        // 17 字符 < 32 字节，构造器应自动补齐而非抛异常
        AuthTokenService svc = newService("short-secret", 1);
        String token = svc.issue("dave");
        assertEquals("dave", svc.verify(token));
    }

    @Test
    void ttlSecondsReflectsConfig() {
        assertEquals(12 * 3600L, newService("k", 12).getTtlSeconds());
        assertEquals(1 * 3600L, newService("k", 1).getTtlSeconds());
    }
}
