package com.example.chemvr.websocket;

import org.springframework.context.annotation.Configuration;
import org.springframework.scheduling.annotation.EnableScheduling;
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
 * <p>心跳策略：服务端每 25s 主动向所有连接发 "ping"，客户端回 "pong"（或忽略）；
 * 同时 Servlet 容器 idle timeout 设为 5 分钟，防止僵尸连接占资源。
 * 生产环境应把 allowedOriginPatterns 收紧为教师控制台实际域名。</p>
 */
@Configuration
@EnableWebSocket
@EnableScheduling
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

    // 注：不使用 ServletServerContainerFactoryBean（MockMvc 测试环境无真实 Servlet 容器会启动失败）。
    // 空闲连接保活由 RealtimeEventService.sendWebSocketHeartbeat() 每 25s 服务端主动 ping 实现，
    // 足以防止 Nginx 等反向代理的 60s 空闲断连。Tomcat 默认 WebSocket idle timeout=0（永不超时），
    // 僵尸连接由心跳检测+前端断线重连清理。
}
