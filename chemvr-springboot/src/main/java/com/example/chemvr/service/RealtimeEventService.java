package com.example.chemvr.service;

import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.http.MediaType;
import org.springframework.stereotype.Service;
import org.springframework.web.servlet.mvc.method.annotation.SseEmitter;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;

import java.io.IOException;
import java.time.LocalDateTime;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.concurrent.atomic.AtomicLong;

/**
 * In-process realtime event bus for the teacher console, fanning out over two
 * transports: SSE (existing) and WebSocket (preferred, full-duplex + heartbeat).
 *
 * Unity remains the source of truth and the existing REST endpoints remain
 * usable. The push only removes the visual delay between an uploaded VR event
 * and the Web evidence panel; clients can fall back to the snapshot API.
 */
@Service
public class RealtimeEventService {
    private static final long EMITTER_TIMEOUT_MS = 30L * 60L * 1000L;
    private static final ObjectMapper MAPPER = new ObjectMapper();

    private final AtomicLong sequence = new AtomicLong();
    private final CopyOnWriteArrayList<SseEmitter> emitters = new CopyOnWriteArrayList<>();
    private final CopyOnWriteArrayList<WebSocketSession> wsSessions = new CopyOnWriteArrayList<>();

    public SseEmitter subscribe() {
        SseEmitter emitter = new SseEmitter(EMITTER_TIMEOUT_MS);
        emitters.add(emitter);
        Runnable remove = () -> emitters.remove(emitter);
        emitter.onCompletion(remove);
        emitter.onTimeout(remove);
        emitter.onError(error -> remove.run());
        try {
            emitter.send(SseEmitter.event()
                    .id(Long.toString(sequence.get()))
                    .name("connected")
                    .data(Map.of("status", "CONNECTED", "serverTime", LocalDateTime.now().toString()),
                            MediaType.APPLICATION_JSON));
        } catch (IOException ex) {
            remove.run();
        }
        return emitter;
    }

    /* ---------------- WebSocket session registry ---------------- */

    public void registerWebSocket(WebSocketSession session) {
        wsSessions.add(session);
        Map<String, Object> hello = new LinkedHashMap<>();
        hello.put("eventId", sequence.get());
        hello.put("type", "CONNECTED");
        hello.put("status", "CONNECTED");
        hello.put("serverTime", LocalDateTime.now().toString());
        sendToWebSocket(session, hello);
    }

    public void unregisterWebSocket(WebSocketSession session) {
        wsSessions.remove(session);
    }

    /** 服务端主动心跳：每 25s 向所有 WebSocket 连接发 ping，防止反向代理空闲断连。 */
    @org.springframework.scheduling.annotation.Scheduled(fixedRate = 25000)
    public void sendWebSocketHeartbeat() {
        if (wsSessions.isEmpty()) return;
        for (WebSocketSession session : wsSessions) {
            if (!session.isOpen()) {
                wsSessions.remove(session);
                continue;
            }
            try {
                synchronized (session) {
                    session.sendMessage(new TextMessage("ping"));
                }
            } catch (IOException ex) {
                wsSessions.remove(session);
            }
        }
    }

    private void sendToWebSocket(WebSocketSession session, Map<String, Object> event) {
        if (!session.isOpen()) {
            wsSessions.remove(session);
            return;
        }
        try {
            // WebSocketSession.send is not guaranteed thread-safe; serialize per session
            synchronized (session) {
                session.sendMessage(new TextMessage(MAPPER.writeValueAsString(event)));
            }
        } catch (IOException ex) {
            wsSessions.remove(session);
        }
    }

    public void publish(String type, String studentId, String experimentId, String runId) {
        Map<String, Object> event = new LinkedHashMap<>();
        event.put("eventId", sequence.incrementAndGet());
        event.put("type", type == null || type.isBlank() ? "VR_EVENT" : type);
        event.put("studentId", studentId);
        event.put("experimentId", experimentId);
        event.put("runId", runId);
        event.put("serverTime", LocalDateTime.now().toString());

        for (SseEmitter emitter : emitters) {
            try {
                emitter.send(SseEmitter.event()
                        .id(Long.toString((Long) event.get("eventId")))
                        .name((String) event.get("type"))
                        .data(event, MediaType.APPLICATION_JSON));
            } catch (IOException | IllegalStateException ex) {
                emitters.remove(emitter);
            }
        }

        for (WebSocketSession session : wsSessions) {
            sendToWebSocket(session, event);
        }
    }

    public int connectedClients() {
        return emitters.size() + wsSessions.size();
    }

    public int webSocketClients() {
        return wsSessions.size();
    }
}
