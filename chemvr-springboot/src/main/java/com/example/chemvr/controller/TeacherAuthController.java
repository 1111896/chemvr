package com.example.chemvr.controller;

import com.example.chemvr.security.AuthTokenService;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.LinkedHashMap;
import java.util.Map;

/**
 * 教师端登录与鉴权状态。
 *
 * <p>默认账号密码从 {@code chemvr.security.username/password} 读取；
 * {@code chemvr.security.demo-mode=true} 时过滤器放行，但登录接口仍可用（返回 token 供后续切换）。</p>
 */
@RestController
@RequestMapping("/api/teacher")
public class TeacherAuthController {

    private final AuthTokenService tokenService;
    private final String expectedUsername;
    private final String expectedPassword;
    private final boolean demoMode;

    public TeacherAuthController(
            AuthTokenService tokenService,
            @Value("${chemvr.security.username:admin}") String expectedUsername,
            @Value("${chemvr.security.password:chemvr@2026}") String expectedPassword,
            @Value("${chemvr.security.demo-mode:true}") boolean demoMode) {
        this.tokenService = tokenService;
        this.expectedUsername = expectedUsername;
        this.expectedPassword = expectedPassword;
        this.demoMode = demoMode;
    }

    @PostMapping("/login")
    public ResponseEntity<Map<String, Object>> login(@RequestBody Map<String, String> body) {
        String username = body == null ? null : body.get("username");
        String password = body == null ? null : body.get("password");
        if (username == null || password == null
                || !expectedUsername.equals(username) || !expectedPassword.equals(password)) {
            Map<String, Object> error = new LinkedHashMap<>();
            error.put("status", "ERROR");
            error.put("message", "用户名或密码错误");
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED).body(error);
        }
        String token = tokenService.issue(username);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("token", token);
        result.put("username", username);
        result.put("expiresInHours", tokenService.getTtlSeconds() / 3600L);
        result.put("demoMode", demoMode);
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
}
