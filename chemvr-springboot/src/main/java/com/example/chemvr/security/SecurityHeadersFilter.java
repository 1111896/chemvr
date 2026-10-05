package com.example.chemvr.security;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;

/**
 * 安全响应头过滤器：给所有 HTTP 响应注入安全相关 Header，
 * 防止点击劫持、MIME 嗅探、XSS 等常见 Web 攻击。
 *
 * <ul>
 *   <li>X-Frame-Options: DENY — 禁止页面被嵌入 iframe（防点击劫持）</li>
 *   <li>X-Content-Type-Options: nosniff — 禁止浏览器 MIME 类型嗅探</li>
 *   <li>Referrer-Policy: strict-origin-when-cross-origin — 控制 Referer 泄露</li>
 *   <li>X-XSS-Protection: 1; mode=block — 启用浏览器 XSS 过滤器</li>
 *   <li>Content-Security-Policy — 限制资源加载来源（CSP）</li>
 * </ul>
 */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE)
public class SecurityHeadersFilter extends OncePerRequestFilter {

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response,
                                    FilterChain filterChain) throws ServletException, IOException {
        response.setHeader("X-Frame-Options", "DENY");
        response.setHeader("X-Content-Type-Options", "nosniff");
        response.setHeader("Referrer-Policy", "strict-origin-when-cross-origin");
        response.setHeader("X-XSS-Protection", "1; mode=block");
        response.setHeader("Content-Security-Policy",
                "default-src 'self'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; "
                + "style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; "
                + "font-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'");
        response.setHeader("Permissions-Policy", "geolocation=(), microphone=(), camera=()");
        filterChain.doFilter(request, response);
    }
}
