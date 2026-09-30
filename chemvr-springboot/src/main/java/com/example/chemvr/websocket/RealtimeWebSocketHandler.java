package com.example.chemvr.websocket;

import com.example.chemvr.service.RealtimeEventService;
import org.springframework.stereotype.Component;
import org.springframework.web.socket.CloseStatus;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;
import org.springframework.web.socket.handler.TextWebSocketHandler;

/**
 * 教师实时监控 WebSocket 处理器。
 *
 * <p>连接建立即注册到事件总线（并收到 CONNECTED 欢迎帧），业务事件由
 * {@link RealtimeEventService#publish} 广播；连接关闭/出错时自动注销。
 * 支持客户端发 "ping"、服务端回 "pong" 的应用层心跳，配合前端保活与
 * 反向代理（Nginx 默认 60s 空闲断连）。</p>
 */
@Component
public class RealtimeWebSocketHandler extends TextWebSocketHandler {

    private final RealtimeEventService eventService;

    public RealtimeWebSocketHandler(RealtimeEventService eventService) {
        this.eventService = eventService;
    }

    @Override
    public void afterConnectionEstablished(WebSocketSession session) {
        eventService.registerWebSocket(session);
    }

    @Override
    protected void handleTextMessage(WebSocketSession session, TextMessage message) throws Exception {
        String payload = message.getPayload();
        if (payload != null && "ping".equalsIgnoreCase(payload.trim())) {
            synchronized (session) {
                session.sendMessage(new TextMessage("pong"));
            }
        }
        // 教师监控为服务端单向广播，其他客户端消息一律忽略
    }

    @Override
    public void afterConnectionClosed(WebSocketSession session, CloseStatus status) {
        eventService.unregisterWebSocket(session);
    }

    @Override
    public void handleTransportError(WebSocketSession session, Throwable exception) {
        eventService.unregisterWebSocket(session);
    }
}
