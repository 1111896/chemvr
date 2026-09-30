package com.example.chemvr.websocket;

import com.example.chemvr.security.AuthTokenService;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.server.ServerHttpRequest;
import org.springframework.http.server.ServerHttpResponse;
import org.springframework.http.server.ServletServerHttpRequest;
import org.springframework.stereotype.Component;
import org.springframework.web.socket.WebSocketHandler;
import org.springframework.web.socket.server.HandshakeInterceptor;

import jakarta.servlet.http.HttpServletRequest;
import java.util.Map;

/**
 * WebSocket 握手鉴权：与 {@link com.example.chemvr.security.TeacherAuthFilter} 同一套口径。
 *
 * <ul>
 *   <li>demo-mode=true 或鉴权关闭：放行（现场演示/冒烟不断链）；</li>
 *   <li>否则要求 {@code Authorization: Bearer <token>} 或 query 参数 {@code token}
 *       （浏览器原生 WebSocket 无法自定义 header，故支持 query token）；</li>
 *   <li>校验失败拒绝握手（返回 401），不建立连接。</li>
 * </ul>
 */
@Component
public class AuthHandshakeInterceptor implements HandshakeInterceptor {

    private final AuthTokenService tokenService;
    private final boolean authEnabled;
    private final boolean demoMode;

    public AuthHandshakeInterceptor(
            AuthTokenService tokenService,
            @Value("${chemvr.security.enabled:true}") boolean authEnabled,
            @Value("${chemvr.security.demo-mode:true}") boolean demoMode) {
        this.tokenService = tokenService;
        this.authEnabled = authEnabled;
        this.demoMode = demoMode;
    }

    @Override
    public boolean beforeHandshake(ServerHttpRequest request, ServerHttpResponse response,
                                   WebSocketHandler wsHandler, Map<String, Object> attributes) {
        if (demoMode || !authEnabled) {
            return true;
        }

        String token = null;
        String auth = request.getHeaders().getFirst("Authorization");
        if (auth != null && auth.startsWith("Bearer ")) {
            token = auth.substring("Bearer ".length()).trim();
        }
        if ((token == null || token.isEmpty()) && request instanceof ServletServerHttpRequest servletRequest) {
            HttpServletRequest sr = servletRequest.getServletRequest();
            token = sr.getParameter("token");
        }

        String username = tokenService.verify(token);
        if (username == null) {
            response.setStatusCode(org.springframework.http.HttpStatus.UNAUTHORIZED);
            return false;
        }
        attributes.put("auth.username", username);
        return true;
    }

    @Override
    public void afterHandshake(ServerHttpRequest request, ServerHttpResponse response,
                               WebSocketHandler wsHandler, Exception exception) {
        // no-op
    }
}
