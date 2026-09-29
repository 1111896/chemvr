package com.example.chemvr.service;

import org.springframework.http.MediaType;
import org.springframework.stereotype.Service;
import org.springframework.web.servlet.mvc.method.annotation.SseEmitter;

import java.io.IOException;
import java.time.LocalDateTime;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.concurrent.atomic.AtomicLong;

/**
 * Small in-process event bus for the teacher console.
 *
 * Unity remains the source of truth and the existing REST endpoints remain
 * usable. SSE only removes the visual delay between an uploaded VR event and
 * the Web evidence panel; clients can fall back to the existing snapshot API.
 */
@Service
public class RealtimeEventService {
    private static final long EMITTER_TIMEOUT_MS = 30L * 60L * 1000L;

    private final AtomicLong sequence = new AtomicLong();
    private final CopyOnWriteArrayList<SseEmitter> emitters = new CopyOnWriteArrayList<>();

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
    }

    public int connectedClients() {
        return emitters.size();
    }
}
