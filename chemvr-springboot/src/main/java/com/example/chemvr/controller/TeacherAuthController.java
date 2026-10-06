package com.example.chemvr.controller;

import com.example.chemvr.security.AuthTokenService;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;
import io.swagger.v3.oas.annotations.tags.Tag;

import java.util.LinkedHashMap;
import java.util.Map;

/**
 * 教师端登录与鉴权状态。
 *
 * <p>密码使用 BCrypt 哈希比对（不再明文）；配置 {@code chemvr.security.password}
 * 支持明文（启动时自动哈希）或 BCrypt 哈希值（{@code $2a$} 开头直接使用）。
 * 双 Token 机制：登录返回 accessToken(12h) + refreshToken(7d)，
 * /auth/refresh 用 refreshToken 换取新 accessToken。</p>
 */
@RestController
@RequestMapping("/teacher")
@Tag(name = "教师端鉴权", description = "教师登录、JWT双Token签发/续期、密码修改、鉴权状态探测")
public class TeacherAuthController {

    private final AuthTokenService tokenService;
    private final String expectedUsername;
    private volatile String passwordHash;
    private final boolean demoMode;
    private static final BCryptPasswordEncoder BCRYPT = new BCryptPasswordEncoder();

    public TeacherAuthController(
            AuthTokenService tokenService,
            @Value("${chemvr.security.username:admin}") String expectedUsername,
            @Value("${chemvr.security.password:chemvr@2026}") String expectedPassword,
            @Value("${chemvr.security.demo-mode:true}") boolean demoMode) {
        this.tokenService = tokenService;
        this.expectedUsername = expectedUsername;
        // 配置密码已是 BCrypt 哈希（$2a$/$2b$/$2y$ 开头）则直接使用，否则明文启动时哈希
        this.passwordHash = (expectedPassword != null && expectedPassword.startsWith("$2"))
                ? expectedPassword : BCRYPT.encode(expectedPassword);
        this.demoMode = demoMode;
    }

    @PostMapping("/login")
    public ResponseEntity<Map<String, Object>> login(@RequestBody Map<String, String> body) {
        String username = body == null ? null : body.get("username");
        String password = body == null ? null : body.get("password");
        if (username == null || password == null
                || !expectedUsername.equals(username)
                || !BCRYPT.matches(password, passwordHash)) {
            Map<String, Object> error = new LinkedHashMap<>();
            error.put("status", "ERROR");
            error.put("message", "用户名或密码错误");
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED).body(error);
        }
        String accessToken = tokenService.issue(username);
        String refreshToken = tokenService.issueRefresh(username);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("token", accessToken);
        result.put("accessToken", accessToken);
        result.put("refreshToken", refreshToken);
        result.put("username", username);
        result.put("expiresInHours", tokenService.getTtlSeconds() / 3600L);
        result.put("refreshExpiresInHours", tokenService.getRefreshTtlSeconds() / 3600L);
        result.put("demoMode", demoMode);
        return ResponseEntity.ok(result);
    }

    /** Refresh Token 换取新 Access Token。 */
    @PostMapping("/auth/refresh")
    public ResponseEntity<Map<String, Object>> refresh(@RequestBody Map<String, String> body) {
        String refreshToken = body == null ? null : body.get("refreshToken");
        String username = tokenService.verifyRefresh(refreshToken);
        if (username == null) {
            Map<String, Object> error = new LinkedHashMap<>();
            error.put("status", "ERROR");
            error.put("message", "refresh token 无效或已过期");
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED).body(error);
        }
        String newAccessToken = tokenService.issue(username);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("token", newAccessToken);
        result.put("accessToken", newAccessToken);
        result.put("username", username);
        result.put("expiresInHours", tokenService.getTtlSeconds() / 3600L);
        return ResponseEntity.ok(result);
    }

    @GetMapping("/auth/status")
    public ResponseEntity<Map<String, Object>> status(jakarta.servlet.http.HttpServletRequest request) {
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("demoMode", demoMode);
        result.put("authenticated", request.getAttribute("auth.username") != null);
        return ResponseEntity.ok(result);
    }

    /**
     * 修改教师密码：校验旧密码（BCrypt），更新为新密码哈希。
     * 需要已登录（携带有效 access token），新密码长度至少 6 位。
     */
    @com.example.chemvr.common.AuditLog(action = "修改密码", detail = "教师修改登录密码")
    @PostMapping("/auth/change-password")
    public ResponseEntity<Map<String, Object>> changePassword(
            @RequestBody Map<String, String> body,
            jakarta.servlet.http.HttpServletRequest request) {
        String oldPassword = body == null ? null : body.get("oldPassword");
        String newPassword = body == null ? null : body.get("newPassword");
        if (oldPassword == null || newPassword == null || newPassword.length() < 6) {
            Map<String, Object> error = new LinkedHashMap<>();
            error.put("status", "ERROR");
            error.put("message", "新密码长度至少 6 位");
            return ResponseEntity.status(HttpStatus.BAD_REQUEST).body(error);
        }
        if (!BCRYPT.matches(oldPassword, passwordHash)) {
            Map<String, Object> error = new LinkedHashMap<>();
            error.put("status", "ERROR");
            error.put("message", "旧密码错误");
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED).body(error);
        }
        this.passwordHash = BCRYPT.encode(newPassword);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("message", "密码修改成功，请使用新密码重新登录");
        return ResponseEntity.ok(result);
    }
}
