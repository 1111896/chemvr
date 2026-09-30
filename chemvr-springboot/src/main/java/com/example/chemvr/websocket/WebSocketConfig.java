package com.example.chemvr.websocket;

import org.springframework.context.annotation.Configuration;
import org.springframework.web.socket.config.annotation.EnableWebSocket;
import org.springframework.web.socket.config.annotation.WebSocketConfigurer;
import org.springframework.web.socket.config.annotation.WebSocketHandlerRegistry;

/**
 * 注册教师实时监控 WebSocket：{@code /ws/realtime}。
 *
 * <p>采用原生 WebSocket（TextWebSocketHandler）而非 STOMP：监控场景服务端只做
 * 单向事件广播 + 心跳，原生通道最轻、依赖最少。握手鉴权见
 * {@link AuthHandshakeInterceptor}，与教师端 Filter 同口径。</p>
 *
 * <p>生产环境应把 allowedOriginPatterns 收紧为教师控制台实际域名
 * （例如 https://console.example.com）。</p>
 */
@Configuration
@EnableWebSocket
public class WebSocketConfig implements WebSocketConfigurer {

    private final RealtimeWebSocketHandler handler;
    private final AuthHandshakeInterceptor authInterceptor;

    public WebSocketConfig(RealtimeWebSocketHandler handler,
                           AuthHandshakeInterceptor authInterceptor) {
        this.handler = handler;
        this.authInterceptor = authInterceptor;
    }

    @Override
    public void registerWebSocketHandlers(WebSocketHandlerRegistry registry) {
        registry.addHandler(handler, "/ws/realtime")
                .addInterceptors(authInterceptor)
                .setAllowedOriginPatterns("*");
    }
}
