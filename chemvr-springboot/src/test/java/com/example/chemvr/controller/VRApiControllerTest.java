package com.example.chemvr.controller;

import com.example.chemvr.entity.QAResponse;
import com.example.chemvr.service.*;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.mock.mockito.MockBean;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;

import java.util.List;
import java.util.Map;

import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.argThat;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.verifyNoInteractions;
import static org.mockito.Mockito.when;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.multipart;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.*;

@SpringBootTest
@AutoConfigureMockMvc
@TestPropertySource(properties = {
    "spring.jpa.hibernate.ddl-auto=none",
    "spring.datasource.url=jdbc:h2:mem:testdb;DB_CLOSE_DELAY=-1;MODE=MySQL"
})
class VRApiControllerTest {
    private static final byte[] FIXTURE_WAV_16K_MONO = {
        'R', 'I', 'F', 'F', 40, 0, 0, 0, 'W', 'A', 'V', 'E',
        'f', 'm', 't', ' ', 16, 0, 0, 0, 1, 0, 1, 0,
        (byte) 0x80, 0x3e, 0, 0, 0, 0x7d, 0, 0, 2, 0, 16, 0,
        'd', 'a', 't', 'a', 4, 0, 0, 0, 0, 0, 0, 0
    };

    @Autowired
    private MockMvc mockMvc;

    @MockBean private DangerMonitorService monitorService;
    @MockBean private ExperimentLogService logService;
    @MockBean private SmartQAService smartQAService;
    @MockBean private PythonAiClient pythonAiClient;
    @MockBean private ChemVRService chemVRService;
    @MockBean private StatisticsService statisticsService;
    @MockBean private VoskSpeechService voskSpeechService;
    @MockBean private OpenCVVisionService openCVVisionService;
    @MockBean private QALogService qaLogService;

    @Test
    void shouldServeAudioBytesInsteadOfWrappingThemInJson() throws Exception {
        when(pythonAiClient.synthesizeSpeech("听课")).thenReturn(
                ResponseEntity.ok().contentType(MediaType.parseMediaType("audio/wav")).body(FIXTURE_WAV_16K_MONO));
        mockMvc.perform(post("/vr/tts/speak").contentType(MediaType.APPLICATION_JSON)
                    .content("{\"text\":\"听课\"}"))
                .andExpect(status().isOk())
                .andExpect(content().contentType("audio/wav"))
                .andExpect(content().bytes(FIXTURE_WAV_16K_MONO));
    }

    @Test
    void shouldReturnDangerRules() throws Exception {
        when(monitorService.getAllDangerRules()).thenReturn(List.of());
        mockMvc.perform(get("/vr/danger/rules")).andExpect(status().isOk());
    }

    @Test
    void shouldReturnSystemStatus() throws Exception {
        when(voskSpeechService.getStatus()).thenReturn(Map.of("available", true));
        when(openCVVisionService.getStatus()).thenReturn(Map.of("available", true));
        when(smartQAService.getKnowledgeBaseSize()).thenReturn(10);
        when(smartQAService.getAllTopics()).thenReturn(List.of());

        mockMvc.perform(get("/vr/system/status"))
               .andExpect(status().isOk())
               .andExpect(jsonPath("$.allOffline").value(true));
    }

    @Test
    void shouldEchoRunIdForVoiceAndVisionMetadata() throws Exception {
        when(monitorService.detectDanger("继续")).thenReturn(null);

        mockMvc.perform(post("/vr/voice/recognize")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "voice-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "voice-run-001",
                      "text": "继续"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$.runId").value("voice-run-001"));

        mockMvc.perform(post("/vr/vision/upload")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "vision-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "vision-run-001",
                      "gestureCount": 1
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$.runId").value("vision-run-001"));
    }

    @Test
    void shouldDeferVoiceQuestionsInBothSpeechTransportsWithoutCallingQa() throws Exception {
        Map<String, Object> transcript = Map.of(
                "status", "COMPLETED", "text", "气泡为什么往上走", "confidence", 0.9);
        when(voskSpeechService.recognizeAudio(any(byte[].class), eq(16000), eq("speaker")))
                .thenReturn(transcript);
        when(voskSpeechService.endStreamingSession("deferred-voice")).thenReturn(transcript);

        mockMvc.perform(multipart("/vr/speech/recognize")
                    .file(new MockMultipartFile("audio", "voice.wav", "audio/wav", FIXTURE_WAV_16K_MONO))
                    .param("studentId", "speaker")
                    .param("deferAnswer", "true"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.answerDeferred").value(true))
                .andExpect(jsonPath("$.answer").value(""));
        mockMvc.perform(post("/vr/speech/stream/end").contentType(MediaType.APPLICATION_JSON)
                    .content("{\"sessionId\":\"deferred-voice\",\"deferAnswer\":true}"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.answerDeferred").value(true))
                .andExpect(jsonPath("$.answer").value(""));
        verifyNoInteractions(smartQAService, qaLogService);
    }

    @Test
    void shouldKeepSpeechResponsesStableForFixedMonoWavAndStreamFailures() throws Exception {
        QAResponse answer = new QAResponse("浓硫酸应缓慢倒入水中并持续搅拌。", true, "");
        when(voskSpeechService.recognizeAudio(any(byte[].class), eq(16000), eq("voice-student")))
            .thenReturn(Map.of(
                "status", "COMPLETED",
                "text", "浓硫酸怎么稀释",
                "confidence", 0.91,
                "engine", "vosk",
                "isQuestion", true,
                "audioDurationMs", 1250,
                "audioRms", 0.08,
                "audioPeak", 0.34,
                "speechDetected", true,
                "audioQuality", "CLEAR"));
        when(smartQAService.answer(any())).thenReturn(answer);

        MockMultipartFile wav = new MockMultipartFile(
            "audio", "voice_fixture_16k_mono.wav", "audio/wav", FIXTURE_WAV_16K_MONO);
        mockMvc.perform(multipart("/vr/speech/recognize")
                .file(wav)
                .param("sampleRate", "16000")
                .param("studentId", "voice-student")
                .param("experimentId", "exp_acid_dilution")
                .param("runId", "voice-run-002"))
            .andExpect(status().isOk())
            .andExpect(jsonPath("$.status").value("COMPLETED"))
            .andExpect(jsonPath("$.text").value("浓硫酸怎么稀释"))
            .andExpect(jsonPath("$.answer").value(answer.getAnswer()))
            .andExpect(jsonPath("$.audioQuality").value("CLEAR"))
            .andExpect(jsonPath("$.speechDetected").value(true))
            .andExpect(jsonPath("$.experimentId").value("exp_acid_dilution"))
            .andExpect(jsonPath("$.runId").value("voice-run-002"));

        verify(voskSpeechService).recognizeAudio(
            argThat(bytes -> bytes != null && bytes.length == FIXTURE_WAV_16K_MONO.length &&
                bytes[0] == 'R' && bytes[8] == 'W'),
            eq(16000), eq("voice-student"));
        verify(qaLogService, times(1)).record(any(), eq(answer), eq("vosk"));

        when(voskSpeechService.startStreamingSession("missing-model", 16000))
            .thenReturn(Map.of(
                "status", "UNAVAILABLE", "sessionId", "missing-model", "text", "",
                "confidence", 0.0, "engine", "vosk", "message", "Vosk模型未加载"));
        mockMvc.perform(post("/vr/speech/stream/start")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {"sessionId":"missing-model","sampleRate":16000,"studentId":"voice-student",
                     "experimentId":"exp_acid_dilution","runId":"voice-run-003"}
                    """))
            .andExpect(status().isOk())
            .andExpect(jsonPath("$.status").value("UNAVAILABLE"))
            .andExpect(jsonPath("$.text").value(""))
            .andExpect(jsonPath("$.confidence").value(0.0));

        when(voskSpeechService.processStreamingChunk(eq("expired-session"), any(byte[].class)))
            .thenReturn(Map.of(
                "status", "SESSION_NOT_FOUND", "sessionId", "expired-session", "text", "",
                "confidence", 0.0, "engine", "vosk", "message", "语音会话不存在或已超时"));
        MockMultipartFile chunk = new MockMultipartFile(
            "audio", "voice_fixture_16k_mono.pcm", "audio/pcm", new byte[] {0, 0, 0, 0});
        mockMvc.perform(multipart("/vr/speech/stream/chunk")
                .file(chunk)
                .param("sessionId", "expired-session")
                .param("studentId", "voice-student")
                .param("experimentId", "exp_acid_dilution")
                .param("runId", "voice-run-004"))
            .andExpect(status().isOk())
            .andExpect(jsonPath("$.status").value("SESSION_NOT_FOUND"))
            .andExpect(jsonPath("$.text").value(""))
            .andExpect(jsonPath("$.confidence").value(0.0));
    }
}
