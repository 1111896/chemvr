package com.example.chemvr.controller;

import com.example.chemvr.service.PythonAiClient;
import io.github.resilience4j.ratelimiter.annotation.RateLimiter;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/vr/tts")
@RateLimiter(name = "vrApi")
public class VoicePlaybackController {
    public record SpeakRequest(String text) {}

    private final PythonAiClient ai;

    public VoicePlaybackController(PythonAiClient ai) {
        this.ai = ai;
    }

    @PostMapping("/speak")
    public ResponseEntity<byte[]> speak(@RequestBody SpeakRequest request) {
        String text = request.text() == null ? "" : request.text().strip();
        if (text.isEmpty() || text.length() > 200)
            return ResponseEntity.badRequest().build();
        return ai.synthesizeSpeech(text);
    }
}
