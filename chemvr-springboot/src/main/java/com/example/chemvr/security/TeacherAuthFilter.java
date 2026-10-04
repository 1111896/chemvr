package com.example.chemvr.security;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.MediaType;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;

/**
 * 教师端鉴权过滤器（轻量 Filter + 无状态 Token，不引入 Spring Security 依赖）。
 *
 * <p>规则：</p>
 * <ul>
 *   <li>{@code chemvr.security.demo-mode=true}（默认）时全部放行，保证现场演示与冒烟测试不断链；</li>
 *   <li>关闭鉴权后，{@code /api/teacher/**}（除 login）要求 {@code Authorization: Bearer <token>}
 *       或 query 参数 {@code token}（SSE EventSource 无法携带 header，故支持 query）；</li>
 *   <li>VR 端 {@code /api/vr/**} 保持内网直连；若配置了 {@code chemvr.security.vr-token}，
 *       则要求 {@code X-VR-Token} 匹配（可选来源校验，防止局域网内非本客户端直写）。</li>
 * </ul>
 */
@Component
public class TeacherAuthFilter extends OncePerRequestFilter {

    private final AuthTokenService tokenService;
    private final boolean authEnabled;
    private final boolean demoMode;
    private final String vrToken;

    public TeacherAuthFilter(
            AuthTokenService tokenService,
            @Value("${chemvr.security.enabled:true}") boolean authEnabled,
            @Value("${chemvr.security.demo-mode:true}") boolean demoMode,
            @Value("${chemvr.security.vr-token:}") String vrToken) {
        this.tokenService = tokenService;
        this.authEnabled = authEnabled;
        this.demoMode = demoMode;
        this.vrToken = vrToken == null ? "" : vrToken.trim();
    }

    @Override
    protected boolean shouldNotFilter(HttpServletRequest request) {
        String path = request.getRequestURI();
        return path.equals("/api/v1/teacher/login")
                || path.equals("/teacher/login")
                || path.equals("/error")
                || path.startsWith("/h2-console")
                || path.startsWith("/assets")
                || !(path.startsWith("/api/v1/") || path.startsWith("/teacher/") || path.startsWith("/vr/"));
    }

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response,
                                    FilterChain chain) throws ServletException, IOException {
        // 演示模式或鉴权关闭：全部放行
        if (demoMode || !authEnabled) {
            chain.doFilter(request, response);
            return;
        }

        String path = request.getRequestURI();
        if (path.startsWith("/api/v1/vr/") || path.startsWith("/vr/")) {
            if (!vrToken.isEmpty()) {
                String provided = request.getHeader("X-VR-Token");
                if (provided == null || !MessageDigest.isEqual(
                        provided.getBytes(StandardCharsets.UTF_8),
                        vrToken.getBytes(StandardCharsets.UTF_8))) {
                    reject401(response, "invalid vr token");
                    return;
                }
            }
            chain.doFilter(request, response);
            return;
        }

        if (path.startsWith("/api/v1/teacher/") || path.startsWith("/teacher/")) {
            String token = bearerToken(request);
            if (token == null) {
                token = request.getParameter("token");
            }
            String username = tokenService.verify(token);
            if (username == null) {
                reject401(response, "missing or invalid token");
                return;
            }
            request.setAttribute("auth.username", username);
            chain.doFilter(request, response);
            return;
        }

        chain.doFilter(request, response);
    }

    private String bearerToken(HttpServletRequest request) {
        String header = request.getHeader("Authorization");
        if (header == null || !header.startsWith("Bearer ")) {
            return null;
        }
        String token = header.substring("Bearer ".length()).trim();
        return token.isEmpty() ? null : token;
    }

    private void reject401(HttpServletResponse response, String message) throws IOException {
        response.setStatus(HttpServletResponse.SC_UNAUTHORIZED);
        response.setContentType(MediaType.APPLICATION_JSON_VALUE);
        response.setCharacterEncoding(StandardCharsets.UTF_8.name());
        response.getWriter().write("{\"status\":\"ERROR\",\"message\":\"" + message + "\"}");
    }
}
