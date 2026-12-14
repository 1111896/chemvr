package com.example.chemvr.controller;

import com.example.chemvr.model.ExperimentProgressEntity;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import com.example.chemvr.repository.ExperimentProgressRepository;
import com.example.chemvr.repository.QALogRepository;
import com.example.chemvr.service.QALogService;
import java.awt.Color;
import java.awt.Graphics2D;
import java.awt.image.BufferedImage;
import java.io.ByteArrayOutputStream;
import java.util.Base64;
import javax.imageio.ImageIO;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.http.MediaType;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.annotation.DirtiesContext;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.multipart;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.header;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;
import static org.hamcrest.Matchers.hasItems;

@SpringBootTest
@AutoConfigureMockMvc
@TestPropertySource(properties = {
    "spring.datasource.url=jdbc:h2:mem:workflowdb;DB_CLOSE_DELAY=-1;MODE=MySQL",
    "spring.jpa.hibernate.ddl-auto=create-drop",
    "spring.main.allow-bean-definition-overriding=true",
    "chemvr.progress.live-window-seconds=180"
})
@DirtiesContext(classMode = DirtiesContext.ClassMode.AFTER_CLASS)
class ChemVRWorkflowIntegrationTest {

    @Autowired
    private MockMvc mockMvc;

    @Autowired
    private ExperimentProgressRepository progressRepository;

    @Autowired
    private ExperimentLogEntityRepository experimentLogRepository;

    @Autowired
    private QALogService qaLogService;

    @Autowired
    private QALogRepository qaLogRepository;

    @Test
    void shouldExposeTeacherManagementActionsAtVersionedPaths() throws Exception {
        mockMvc.perform(post("/experiments/full")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content("""
                            {
                              "name": "路由验证实验",
                              "description": "检查教师端新增课程路径",
                              "category": "验证",
                              "difficulty": 2,
                              "estimatedMinutes": 20,
                              "totalSteps": 4
                            }
                            """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.name").value("路由验证实验"));

        mockMvc.perform(post("/students/full")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content("""
                            {
                              "name": "测试学生",
                              "className": "高三(1)班",
                              "studentNumber": "route-test-001"
                            }
                            """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.studentNumber").value("route-test-001"));
    }

    @Test
    void shouldCompleteCoreAiVrWorkflowEndToEnd() throws Exception {
        progressRepository.deleteAll();
        experimentLogRepository.deleteAll();
        qaLogRepository.deleteAll();

        mockMvc.perform(post("/vr/danger/intercept")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "2024001",
                      "experimentId": "exp_acid_dilution",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "AI识别到水入酸，操作已暂停"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("INTERCEPTED"))
                .andExpect(jsonPath("$.dangerLevel").value(4));

        mockMvc.perform(post("/vr/danger/report")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "2024001",
                      "experimentId": "exp_acid_dilution",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "学生确认继续体验水入酸的危险后果",
                      "studentProceeded": true
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("RECORDED"));

        mockMvc.perform(post("/vr/progress")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "2024001",
                      "experimentId": "exp_acid_dilution",
                      "experimentName": "浓硫酸稀释安全实验",
                      "currentStep": 3,
                      "totalSteps": 6,
                      "progress": 50.0,
                      "score": 68.0,
                      "status": "IN_PROGRESS"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.currentStep").value(3))
                .andExpect(jsonPath("$.progress").value(50.0));

        mockMvc.perform(post("/vr/qa")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "2024001",
                      "experimentId": "exp_acid_dilution",
                      "question": "浓硫酸应该怎么稀释才安全"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.answer").isNotEmpty());

        mockMvc.perform(post("/vr/qa")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "admin",
                      "question": "浓硫酸稀释安全注意事项",
                      "source": "teacher_preview"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.answer").isNotEmpty());

        mockMvc.perform(get("/teacher/qaStats"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totalQuestions").value(1))
                .andExpect(jsonPath("$.accurateQuestions").value(1));

        mockMvc.perform(get("/teacher/qaLogs").param("limit", "20"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$[0].studentId").value("2024001"))
                .andExpect(jsonPath("$[0].experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$[0].source").value("text"));

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.integration.status").value("LIVE"))
                .andExpect(jsonPath("$.integration.studentId").value("2024001"))
                .andExpect(jsonPath("$.integration.experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$.integration.vr.currentStep").value(3))
                .andExpect(jsonPath("$.integration.vr.totalSteps").value(6))
                .andExpect(jsonPath("$.integration.vr.progress").value(50.0))
                .andExpect(jsonPath("$.integration.ai.eventType").value("DANGER_INTERCEPTED"))
                .andExpect(jsonPath("$.integration.ai.studentProceeded").value(true))
                .andExpect(jsonPath("$.integration.ai.decision").value("CONTINUE"))
                .andExpect(jsonPath("$.integration.timeline[0].eventType").value("QUESTION"))
                .andExpect(jsonPath("$.integration.timeline[1].eventType").value("PROGRESS_UPDATE"))
                .andExpect(jsonPath("$.integration.timeline[2].eventType").value("DANGER"))
                .andExpect(jsonPath("$.integration.timeline[2].title").value("学生选择继续体验"))
                .andExpect(jsonPath("$.integration.timeline[2].operationType").value("DANGER_REPORT"))
                .andExpect(jsonPath("$.integration.timeline[3].eventType").value("DANGER"))
                .andExpect(jsonPath("$.integration.timeline[3].title").value("AI危险拦截"))
                .andExpect(jsonPath("$.integration.timeline[3].operationType").value("DANGER_INTERCEPT"))
                .andExpect(jsonPath("$.integration.timeline[3].decision").value("PENDING"));

        mockMvc.perform(post("/vr/submitScore")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "2024001",
                      "experimentId": "exp_acid_dilution",
                      "score": 72,
                      "maxScore": 100,
                      "completedSteps": 5,
                      "totalSteps": 6,
                      "dangerCount": 1,
                      "durationSeconds": 95,
                      "details": "mode=Guided,hintsUsed=0"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.recordId").isNumber())
                .andExpect(jsonPath("$.score").value(72));

        mockMvc.perform(get("/teacher/dashboard"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totalLogs").value(2))
                .andExpect(jsonPath("$.dangerLogs").value(2))
                .andExpect(jsonPath("$.totalScores").value(1));

        mockMvc.perform(get("/teacher/student/2024001/report"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.studentId").value("2024001"))
                .andExpect(jsonPath("$.dangerEvents").value(2))
                .andExpect(jsonPath("$.totalExperiments").value(1))
                .andExpect(jsonPath("$.experimentDetails[0].percentage").value(72.0));
    }

    @Test
    void shouldExposeRealtimeEventStreamForTeacherConsole() throws Exception {
        mockMvc.perform(get("/teacher/realtime/stream"))
                .andExpect(status().isOk())
                .andExpect(header().string("Content-Type", org.hamcrest.Matchers.startsWith("text/event-stream")));
    }

    @Test
    void shouldSeparateRawDangerTelemetryFromInterceptAndChoiceStages() throws Exception {
        progressRepository.deleteAll();
        qaLogRepository.deleteAll();
        experimentLogRepository.deleteAll();

        mockMvc.perform(post("/vr/progress")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "stage-student",
                      "experimentId": "exp_stage",
                      "experimentName": "危险阶段展示实验",
                      "currentStep": 2,
                      "totalSteps": 6,
                      "progress": 33.0,
                      "score": 80.0,
                      "status": "IN_PROGRESS"
                    }
                    """))
                .andExpect(status().isOk());

        mockMvc.perform(post("/vr/uploadOperation")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "stage-student",
                      "experimentId": "exp_stage",
                      "operation": "水倒入浓硫酸",
                      "operationType": "danger_detector"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("DANGER"));

        mockMvc.perform(post("/vr/danger/intercept")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "stage-student",
                      "experimentId": "exp_stage",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "AI已拦截水入酸操作"
                    }
                    """))
                .andExpect(status().isOk());

        mockMvc.perform(post("/vr/danger/report")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "stage-student",
                      "experimentId": "exp_stage",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "学生确认继续体验",
                      "studentProceeded": true
                    }
                    """))
                .andExpect(status().isOk());

        // A confirmed consequence can arrive after the choice. It remains a
        // VR stage in the timeline and must not replace the AI decision card.
        mockMvc.perform(post("/vr/uploadOperation")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "stage-student",
                      "experimentId": "exp_stage",
                      "operation": "已确认危险体验：水 -> 浓硫酸",
                      "operationType": "pour_danger_confirmed",
                      "liquidA": "水",
                      "liquidB": "浓硫酸"
                    }
                    """))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("DANGER"))
                .andExpect(jsonPath("$.dangerType").value("水倒入浓硫酸"));

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.integration.ai.eventType").value("DANGER_INTERCEPTED"))
                .andExpect(jsonPath("$.integration.ai.decision").value("CONTINUE"))
                .andExpect(jsonPath("$.integration.timeline[*].title",
                        hasItems("AI危险拦截", "学生选择继续体验", "危险后果已执行")));
    }

    @Test
    void shouldLabelIntegrationQuestionsByRecordedSource() throws Exception {
        progressRepository.deleteAll();
        qaLogRepository.deleteAll();

        ExperimentProgressEntity session = new ExperimentProgressEntity();
        session.setStudentId("qa-source-student");
        session.setExperimentId("exp_qa_source");
        session.setExperimentName("问答来源实验");
        session.setCurrentStep(2);
        session.setTotalSteps(6);
        session.setProgress(33.3f);
        session.setScore(80f);
        session.setStatus("IN_PROGRESS");
        session.setUpdatedAt(java.time.LocalDateTime.now());
        progressRepository.save(session);

        qaLogService.record("qa-source-student", "exp_qa_source", "文字问题", "文字回答", "", true, "text");
        qaLogService.record("qa-source-student", "exp_qa_source", "语音问题", "语音回答", "", true, "vosk_stream");
        qaLogService.record("qa-source-student", "exp_qa_source", "未知来源问题", "通用回答", "", true, "offline");

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.integration.studentId").value("qa-source-student"))
                .andExpect(jsonPath("$.integration.timeline[*].title",
                        hasItems("AI文字问答", "AI语音问答", "AI问答")))
                .andExpect(jsonPath("$.integration.timeline[*].questionSource",
                        hasItems("text", "vosk_stream", "offline")));
    }

    @Test
    void shouldKeepLiveSessionVisibleWhenCompletedSessionIsNewer() throws Exception {
        progressRepository.deleteAll();

        ExperimentProgressEntity live = new ExperimentProgressEntity();
        live.setStudentId("live-student");
        live.setExperimentId("exp_live");
        live.setExperimentName("进行中的实验");
        live.setCurrentStep(2);
        live.setTotalSteps(6);
        live.setProgress(33.3f);
        live.setScore(80f);
        live.setStatus("IN_PROGRESS");
        live.setUpdatedAt(java.time.LocalDateTime.now().minusSeconds(10));
        progressRepository.save(live);

        ExperimentProgressEntity completed = new ExperimentProgressEntity();
        completed.setStudentId("completed-student");
        completed.setExperimentId("exp_done");
        completed.setExperimentName("已完成的实验");
        completed.setCurrentStep(6);
        completed.setTotalSteps(6);
        completed.setProgress(100f);
        completed.setScore(95f);
        completed.setStatus("COMPLETED");
        completed.setUpdatedAt(java.time.LocalDateTime.now());
        progressRepository.save(completed);

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.integration.status").value("LIVE"))
                .andExpect(jsonPath("$.integration.studentId").value("live-student"))
                .andExpect(jsonPath("$.integration.experimentId").value("exp_live"))
                .andExpect(jsonPath("$.integration.vr.status").value("IN_PROGRESS"));
    }

    @Test
    void shouldExposeJustCompletedSessionInIntegrationButNotActiveList() throws Exception {
        progressRepository.deleteAll();

        ExperimentProgressEntity completed = new ExperimentProgressEntity();
        completed.setStudentId("completed-student");
        completed.setExperimentId("exp_done");
        completed.setExperimentName("刚完成的实验");
        completed.setCurrentStep(6);
        completed.setTotalSteps(6);
        completed.setProgress(100f);
        completed.setScore(95f);
        completed.setStatus("COMPLETED");
        completed.setUpdatedAt(java.time.LocalDateTime.now());
        progressRepository.save(completed);

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.activeSessions").isArray())
                .andExpect(jsonPath("$.activeSessions").isEmpty())
                .andExpect(jsonPath("$.integration.status").value("COMPLETED"))
                .andExpect(jsonPath("$.integration.studentId").value("completed-student"))
                .andExpect(jsonPath("$.integration.experimentId").value("exp_done"))
                .andExpect(jsonPath("$.integration.vr.progress").value(100.0));
    }

    @Test
    void shouldIsolateIntegrationEvidenceByRunId() throws Exception {
        progressRepository.deleteAll();
        qaLogRepository.deleteAll();
        experimentLogRepository.deleteAll();

        String currentRun = "showcase-current-001";
        String earlierRun = "showcase-earlier-001";

        mockMvc.perform(post("/vr/progress")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "video-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "%s",
                      "experimentName": "浓硫酸稀释安全实验",
                      "currentStep": 3,
                      "totalSteps": 6,
                      "progress": 50.0,
                      "score": 70.0,
                      "status": "SHOWCASE_AI_INTERCEPT"
                    }
                    """.formatted(currentRun)))
                .andExpect(status().isOk());

        mockMvc.perform(post("/vr/danger/intercept")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "video-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "%s",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "本次演示的 AI 拦截"
                    }
                    """.formatted(currentRun)))
                .andExpect(status().isOk());

        mockMvc.perform(post("/vr/qa")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "video-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "%s",
                      "question": "本次演示中浓硫酸应如何稀释"
                    }
                    """.formatted(currentRun)))
                .andExpect(status().isOk());

        // Simulate a previous take finishing later than the current take. Its
        // timestamps are newer, so student/experiment filtering alone would
        // leak it into the teacher-console clip.
        mockMvc.perform(post("/vr/danger/intercept")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "video-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "%s",
                      "dangerLevel": 3,
                      "dangerType": "水倒入浓硫酸",
                      "message": "旧演示记录，不应出现"
                    }
                    """.formatted(earlierRun)))
                .andExpect(status().isOk());

        mockMvc.perform(post("/vr/qa")
                .contentType(MediaType.APPLICATION_JSON)
                .content("""
                    {
                      "studentId": "video-student",
                      "experimentId": "exp_acid_dilution",
                      "runId": "%s",
                      "question": "旧演示问题，不应出现"
                    }
                    """.formatted(earlierRun)))
                .andExpect(status().isOk());

        mockMvc.perform(get("/teacher/realtime"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.integration.runId").value(currentRun))
                .andExpect(jsonPath("$.integration.vr.runId").value(currentRun))
                .andExpect(jsonPath("$.integration.ai.eventType").value("DANGER_INTERCEPTED"))
                .andExpect(jsonPath("$.integration.timeline.length()").value(3))
                .andExpect(jsonPath("$.integration.timeline[*].detail",
                        hasItems("本次演示的 AI 拦截", "本次演示中浓硫酸应如何稀释")));
    }

    @Test
    void shouldAnalyzeRealJpegVisionFrame() throws Exception {
        byte[] jpegBytes = createTestJpeg();
        String frameData = Base64.getEncoder().encodeToString(jpegBytes);

        String payload = """
            {
              "frameData": "%s",
              "width": 64,
              "height": 64,
              "studentId": "vision-test",
              "experimentId": "exp_acid_dilution",
              "runId": "vision-frame-001",
              "context": {
                "studentId": "vision-test",
                "currentGesture": "None"
              }
            }
            """.formatted(frameData);

        mockMvc.perform(post("/vr/vision/frame")
                .contentType(MediaType.APPLICATION_JSON)
                .content(payload))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("OK"))
                .andExpect(jsonPath("$.engine").value("opencv"))
                .andExpect(jsonPath("$.experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$.runId").value("vision-frame-001"));
    }

    @Test
    void shouldAnalyzeRealJpegViaMultipartVisionAnalyze() throws Exception {
        byte[] jpegBytes = createTestJpeg();
        MockMultipartFile imageFile = new MockMultipartFile("image", "test.jpg", "image/jpeg", jpegBytes);

        mockMvc.perform(multipart("/vr/vision/analyze")
                .file(imageFile)
                .param("studentId", "vision-multipart-test")
                .param("experimentId", "exp_acid_dilution")
                .param("runId", "vision-image-001")
                .param("handX", "120.0")
                .param("handY", "80.0")
                .param("handZ", "50.0"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("OK"))
                .andExpect(jsonPath("$.engine").value("opencv"))
                .andExpect(jsonPath("$.experimentId").value("exp_acid_dilution"))
                .andExpect(jsonPath("$.runId").value("vision-image-001"));
    }

    private byte[] createTestJpeg() throws Exception {
        BufferedImage image = new BufferedImage(64, 64, BufferedImage.TYPE_INT_RGB);
        Graphics2D graphics = image.createGraphics();
        graphics.setColor(new Color(0, 0, 255));
        graphics.fillRect(0, 0, 64, 64);
        graphics.dispose();

        ByteArrayOutputStream outputStream = new ByteArrayOutputStream();
        ImageIO.write(image, "jpg", outputStream);
        return outputStream.toByteArray();
    }
}
