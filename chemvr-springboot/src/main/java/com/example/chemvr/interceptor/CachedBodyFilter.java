package com.example.chemvr.interceptor;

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
 * 对 POST/PUT JSON 请求包装为 {@link CachedBodyHttpServletRequest}，
 * 使请求体可被幂等拦截器和 Controller 重复读取。
 */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE + 5)
public class CachedBodyFilter extends OncePerRequestFilter {

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response,
                                    FilterChain filterChain) throws ServletException, IOException {
        String method = request.getMethod();
        String contentType = request.getContentType();
        boolean cacheable = ("POST".equalsIgnoreCase(method) || "PUT".equalsIgnoreCase(method))
                && contentType != null && contentType.contains("application/json");
        if (cacheable) {
            filterChain.doFilter(new CachedBodyHttpServletRequest(request), response);
        } else {
            filterChain.doFilter(request, response);
        }
    }
}
