package com.example.chemvr.service;

import com.example.chemvr.entity.QARequest;
import com.example.chemvr.entity.QAResponse;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class SmartQAServiceTest {

    private final SmartQAService service = new SmartQAService();

    @Test
    void shouldAnswerNeutralizationQuestion() {
        QARequest req = new QARequest();
        req.setQuestion("\u4e2d\u548c\u53cd\u5e94\u662f\u4ec0\u4e48");
        req.setStudentId("s1");
        QAResponse resp = service.answer(req);
        assertNotNull(resp);
        assertTrue(resp.isAccurate());
        assertEquals("java-knowledge-base", resp.getEngine());
    }

    @Test
    void shouldAnswerSulfuricAcidQuestion() {
        QARequest req = new QARequest();
        req.setQuestion("\u6d53\u786b\u9178\u600e\u4e48\u7a00\u91ca");
        req.setStudentId("s1");
        QAResponse resp = service.answer(req);
        assertNotNull(resp);
        assertTrue(resp.isAccurate());
    }

    @Test
    void shouldHandleUnknownQuestion() {
        QARequest req = new QARequest();
        req.setQuestion("What is the weather today");
        req.setStudentId("s1");
        QAResponse resp = service.answer(req);
        assertNotNull(resp);
        assertFalse(resp.isAccurate());
        assertEquals("fallback", resp.getEngine());
    }

    @Test
    void shouldReportPythonAndModelAvailabilityInsteadOfAssumingLlm() {
        var status = service.getEngineStatus();
        assertFalse((Boolean) status.get("serviceAvailable"));
        assertFalse((Boolean) status.get("llmEnabled"));
        assertEquals("java-knowledge-base", status.get("engine"));
    }

    @Test
    void shouldReturnTopics() {
        var topics = service.getAllTopics();
        assertNotNull(topics);
        assertTrue(topics.size() > 0);
    }

    @Test
    void knowledgeBaseShouldHaveEntries() {
        assertTrue(service.getKnowledgeBaseSize() > 0);
    }

    @Test
    void shouldNormalizeWhitespaceFromVoiceRecognition() {
        QARequest req = new QARequest();
        req.setQuestion("\u6d53 \u786b\u9178 \u5e94\u8be5 \u600e\u4e48 \u7a00\u91ca");
        req.setStudentId("s1");
        QAResponse resp = service.answer(req);
        assertNotNull(resp);
        assertTrue(resp.isAccurate());
    }
}
