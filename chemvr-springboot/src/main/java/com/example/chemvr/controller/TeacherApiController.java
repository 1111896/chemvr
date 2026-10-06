package com.example.chemvr.controller;

import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.model.ScoreRecord;
import com.example.chemvr.service.ChemVRService;
import com.example.chemvr.service.DemoDataService;
import com.example.chemvr.service.ExperimentLogService;
import com.example.chemvr.service.ProgressTrackingService;
import com.example.chemvr.service.QALogService;
import com.example.chemvr.service.SmartQAService;
import com.example.chemvr.service.StatisticsService;
import org.springframework.http.HttpHeaders;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.http.MediaType;
import org.springframework.web.servlet.mvc.method.annotation.SseEmitter;
import org.springframework.web.bind.annotation.*;
import io.swagger.v3.oas.annotations.tags.Tag;

import java.time.LocalDateTime;
import java.util.*;

@RestController
@RequestMapping("/teacher")
@io.github.resilience4j.ratelimiter.annotation.RateLimiter(name = "teacherApi")
@Tag(name = "教师端管理", description = "实验/学生/成绩/日志/危险操作/AI问答/统计分析/CSV导出/审计日志/SSE实时推送")
public class TeacherApiController {
    private final StatisticsService statisticsService;
    private final ExperimentLogService logService;
    private final ChemVRService chemVRService;
    private final QALogService qaLogService;
    private final SmartQAService smartQAService;
    private final DemoDataService demoDataService;
    private final ProgressTrackingService progressTrackingService;
    private final com.example.chemvr.service.RealtimeEventService realtimeEventService;
    private final com.example.chemvr.repository.AuditLogRepository auditLogRepository;

    /** 学生学号脱敏开关（生产环境建议 true；演示/评审默认 false 便于查看完整学号） */
    @org.springframework.beans.factory.annotation.Value("${chemvr.security.mask-student-ids:false}")
    private boolean maskStudentIds;

    public TeacherApiController(StatisticsService statisticsService, ExperimentLogService logService,
                                ChemVRService chemVRService, QALogService qaLogService,
                                SmartQAService smartQAService, DemoDataService demoDataService,
                                ProgressTrackingService progressTrackingService,
                                com.example.chemvr.service.RealtimeEventService realtimeEventService,
                                com.example.chemvr.repository.AuditLogRepository auditLogRepository) {
        this.statisticsService = statisticsService;
        this.logService = logService;
        this.chemVRService = chemVRService;
        this.qaLogService = qaLogService;
        this.smartQAService = smartQAService;
        this.demoDataService = demoDataService;
        this.progressTrackingService = progressTrackingService;
        this.realtimeEventService = realtimeEventService;
        this.auditLogRepository = auditLogRepository;
    }

    @GetMapping("/dangerStats")
    public Map<String, Integer> getDangerStats() {
        return statisticsService.dangerStatistics();
    }

    @GetMapping("/studentDanger")
    public Map<String, List<String>> getStudentDangerStats() {
        return statisticsService.studentDangerOperations();
    }

    @GetMapping("/dashboard")
    public ResponseEntity<Map<String, Object>> getDashboard() {
        return ResponseEntity.ok(statisticsService.getDashboardStats());
    }

    @GetMapping("/dangerLevelDistribution")
    public ResponseEntity<Map<String, Integer>> getDangerLevelDistribution() {
        return ResponseEntity.ok(statisticsService.dangerLevelDistribution());
    }

    @GetMapping("/operationTypeDistribution")
    public ResponseEntity<Map<String, Integer>> getOperationTypeDistribution() {
        return ResponseEntity.ok(statisticsService.operationTypeDistribution());
    }

    @GetMapping("/student/{studentId}/stats")
    public ResponseEntity<Map<String, Object>> getStudentStats(@PathVariable String studentId) {
        return ResponseEntity.ok(statisticsService.getStudentStats(studentId));
    }

    @GetMapping("/recentScores")
    public ResponseEntity<List<ScoreRecord>> getRecentScores(@RequestParam(defaultValue = "10") int limit) {
        return ResponseEntity.ok(statisticsService.getRecentScores(limit));
    }

    @GetMapping("/allLogs")
    public ResponseEntity<List<ExperimentLogEntity>> getAllLogs() {
        return ResponseEntity.ok(logService.getAllLogs());
    }

    @GetMapping("/dangerLogs")
    public ResponseEntity<List<ExperimentLogEntity>> getDangerLogs() {
        return ResponseEntity.ok(logService.getDangerLogs());
    }

    @GetMapping("/student/{studentId}/logs")
    public ResponseEntity<List<ExperimentLogEntity>> getStudentLogs(@PathVariable String studentId) {
        return ResponseEntity.ok(logService.getLogsByStudent(studentId));
    }

    @GetMapping("/experiments")
    public ResponseEntity<List<Map<String, Object>>> getExperiments() {
        return ResponseEntity.ok(chemVRService.getExperimentList());
    }

    @GetMapping("/experiment/{experimentId}/hints")
    public ResponseEntity<Map<String, Object>> getExperimentHints(@PathVariable String experimentId) {
        return ResponseEntity.ok(chemVRService.getExperimentHints(experimentId));
    }

    @GetMapping("/qaLogs")
    public ResponseEntity<List<com.example.chemvr.model.QALogEntity>> getQALogs(
            @RequestParam(defaultValue = "100") int limit) {
        return ResponseEntity.ok(qaLogService.getRecentLogs(limit));
    }

    @GetMapping("/qaStats")
    public ResponseEntity<Map<String, Object>> getQAStats() {
        return ResponseEntity.ok(qaLogService.getQaStats());
    }

    @GetMapping("/student/{studentId}/qaLogs")
    public ResponseEntity<List<com.example.chemvr.model.QALogEntity>> getStudentQALogs(@PathVariable String studentId) {
        return ResponseEntity.ok(qaLogService.getLogsByStudent(studentId));
    }

    @GetMapping("/qa/topics")
    public ResponseEntity<Map<String, Object>> getQATopicsAnalytics() {
        return ResponseEntity.ok(qaLogService.getQaStats());
    }
    @GetMapping("/classOverview")
    public ResponseEntity<Map<String, Object>> getClassOverview() {
        Map<String, Object> overview = new LinkedHashMap<>();
        
        List<ScoreRecord> allScores = chemVRService.getAllScores();
        List<ExperimentLogEntity> allLogs = logService.getAllLogs();
        List<ExperimentLogEntity> dangerLogs = logService.getDangerLogs();
        
        overview.put("totalStudents", allScores.stream().map(ScoreRecord::getStudentId).distinct().count());
        overview.put("totalExperiments", allScores.stream().map(ScoreRecord::getExperimentId).distinct().count());
        overview.put("totalOperations", allLogs.size());
        overview.put("totalDangerEvents", dangerLogs.size());
        overview.put("totalQuestions", qaLogService.getStudentQuestionCount());
        overview.put("averageScore", allScores.isEmpty() ? 0 : 
            allScores.stream().mapToInt(ScoreRecord::getScore).average().orElse(0));
        
        Map<String, Long> experimentCount = new LinkedHashMap<>();
        allScores.forEach(s -> experimentCount.merge(s.getExperimentId(), 1L, Long::sum));
        overview.put("experimentPopularity", experimentCount);
        
        Map<String, Long> dangerByType = new LinkedHashMap<>();
        dangerLogs.forEach(d -> {
            String type = d.getDangerType() != null && !d.getDangerType().isEmpty() ? d.getDangerType() : "未知";
            dangerByType.merge(type, 1L, Long::sum);
        });
        overview.put("dangerByType", dangerByType);
        
        Map<String, Object> studentPerformance = new LinkedHashMap<>();
        allScores.stream()
            .collect(java.util.stream.Collectors.groupingBy(ScoreRecord::getStudentId))
            .forEach((studentId, scores) -> {
                Map<String, Object> perf = new LinkedHashMap<>();
                perf.put("totalExperiments", scores.size());
                perf.put("averageScore", scores.stream().mapToInt(ScoreRecord::getScore).average().orElse(0));
                perf.put("maxScore", scores.stream().mapToInt(ScoreRecord::getScore).max().orElse(0));
                perf.put("minScore", scores.stream().mapToInt(ScoreRecord::getScore).min().orElse(0));
                studentPerformance.put(studentId, perf);
            });
        overview.put("studentPerformance", studentPerformance);
        
        return ResponseEntity.ok(overview);
    }

    @GetMapping("/student/{studentId}/report")
    public ResponseEntity<Map<String, Object>> getStudentReport(@PathVariable String studentId) {
        Map<String, Object> report = new LinkedHashMap<>();
        
        List<ScoreRecord> scores = chemVRService.getScoresByStudent(studentId);
        List<ExperimentLogEntity> logs = logService.getLogsByStudent(studentId);
        List<ExperimentLogEntity> dangerLogs = logs.stream()
            .filter(ExperimentLogEntity::isDanger)
            .toList();
        
        report.put("studentId", maskStudentIds ? com.example.chemvr.util.MaskUtil.maskId(studentId) : studentId);
        report.put("totalExperiments", scores.size());
        report.put("averageScore", scores.stream().mapToInt(ScoreRecord::getScore).average().orElse(0));
        report.put("totalOperations", logs.size());
        report.put("dangerEvents", dangerLogs.size());
        report.put("dangerRate", logs.isEmpty() ? 0 : (double) dangerLogs.size() / logs.size() * 100);
        report.put("questionsAsked", qaLogService.getLogsByStudent(studentId).size());
        
        List<Map<String, Object>> experimentDetails = new ArrayList<>();
        scores.forEach(s -> {
            Map<String, Object> detail = new LinkedHashMap<>();
            detail.put("experimentId", s.getExperimentId());
            detail.put("score", s.getScore());
            detail.put("maxScore", s.getMaxScore());
            detail.put("percentage", s.getMaxScore() > 0 ? (double) s.getScore() / s.getMaxScore() * 100 : 0);
            detail.put("submittedAt", s.getSubmittedAt().toString());
            experimentDetails.add(detail);
        });
        report.put("experimentDetails", experimentDetails);
        
        List<String> dangerTypes = dangerLogs.stream()
            .map(d -> d.getDangerType() != null && !d.getDangerType().isEmpty() ? d.getDangerType() : "未知")
            .distinct()
            .toList();
        report.put("commonDangerTypes", dangerTypes);
        
        String level;
        double avg = scores.stream().mapToInt(ScoreRecord::getScore).average().orElse(0);
        if (avg >= 80) level = "优秀";
        else if (avg >= 60) level = "良好";
        else if (avg >= 40) level = "一般";
        else level = "需要加强";
        report.put("overallLevel", level);
        
        List<String> suggestions = new ArrayList<>();
        if (dangerLogs.size() > 3) suggestions.add("安全意识需要加强，建议复习实验安全规范");
        if (avg < 60) suggestions.add("实验操作得分偏低，建议在引导模式下多加练习");
        if (dangerTypes.contains("水倒入浓硫酸")) suggestions.add("浓硫酸稀释操作需要重点复习");
        if (dangerTypes.contains("试管口对人")) suggestions.add("加热操作规范需要加强");
        if (suggestions.isEmpty()) suggestions.add("表现良好，继续保持！");
        report.put("suggestions", suggestions);
        
        return ResponseEntity.ok(report);
    }

    @GetMapping("/realtime")
    public ResponseEntity<Map<String, Object>> getRealtime() {
        Map<String, Object> data = new LinkedHashMap<>();
        data.put("serverTime", java.time.LocalDateTime.now().toString());
        data.put("dashboard", statisticsService.getDashboardStats());
        data.put("classOverview", getClassOverview().getBody());
        data.put("dangerLevelDistribution", statisticsService.dangerLevelDistribution());
        data.put("operationTypeDistribution", statisticsService.operationTypeDistribution());
        data.put("recentScores", statisticsService.getRecentScores(50));
        data.put("allLogs", logService.getAllLogs());
        data.put("dangerLogs", logService.getDangerLogs());
        data.put("qaLogs", qaLogService.getRecentLogs(50));
        data.put("qaStats", qaLogService.getQaStats());
        data.put("trends", statisticsService.getTrends(7));
        // activeSessions powers the "currently running" list, whereas the
        // integration card intentionally uses the short recent window below
        // so a just-completed VR run remains visible for the demo handoff.
        List<com.example.chemvr.model.ExperimentProgressEntity> activeSessions = progressTrackingService.getActiveProgress();
        data.put("activeSessions", activeSessions);
        data.put("integration", buildIntegrationSnapshot(progressTrackingService.getRecentProgress()));
        data.put("dangerAnalysis", getDangerAnalysis().getBody());
        data.put("experiments", chemVRService.getAllExperiments());
        data.put("vrExperiments", chemVRService.getExperimentList());
        data.put("students", chemVRService.getAllStudents());
        data.put("qaTopics", smartQAService.getAllTopics());
        return ResponseEntity.ok(data);
    }

    /**
     * Pushes a lightweight invalidation event. The browser then fetches the
     * authoritative /realtime snapshot, so an interrupted stream can never
     * leave the teacher view with a partial or fabricated state.
     */
    @GetMapping(value = "/realtime/stream", produces = MediaType.TEXT_EVENT_STREAM_VALUE)
    public SseEmitter streamRealtime() {
        return realtimeEventService.subscribe();
    }

    /**
     * Build the single evidence object consumed by the teacher console.  VR
     * progress is a snapshot, while operations and questions are events; the
     * selected session key keeps the three sources aligned to one experiment.
     */
    private Map<String, Object> buildIntegrationSnapshot(
            List<com.example.chemvr.model.ExperimentProgressEntity> sessions) {
        Map<String, Object> integration = new LinkedHashMap<>();
        // The service has already applied the live freshness window. Sort again
        // defensively so the card always follows the newest observable session.
        List<com.example.chemvr.model.ExperimentProgressEntity> availableSessions = sessions == null
                ? new ArrayList<>()
                : sessions.stream().filter(Objects::nonNull).collect(java.util.stream.Collectors.toCollection(ArrayList::new));
        availableSessions.sort(Comparator.comparing(
                com.example.chemvr.model.ExperimentProgressEntity::getUpdatedAt,
                Comparator.nullsFirst(Comparator.naturalOrder())).reversed());
        boolean hasActiveSession = availableSessions.stream().anyMatch(this::isActiveSession);
        integration.put("status", availableSessions.isEmpty()
                ? "IDLE" : (hasActiveSession ? "LIVE" : "COMPLETED"));
        integration.put("generatedAt", LocalDateTime.now().toString());

        if (availableSessions.isEmpty()) {
            integration.put("studentId", null);
            integration.put("experimentId", null);
            integration.put("runId", null);
            integration.put("experimentName", null);
            Map<String, Object> waitingVr = new LinkedHashMap<>();
            waitingVr.put("currentStep", 0);
            waitingVr.put("totalSteps", 0);
            waitingVr.put("progress", 0);
            waitingVr.put("score", 0);
            waitingVr.put("status", "WAITING");
            waitingVr.put("updatedAt", null);
            waitingVr.put("scoreSubmitted", false);
            integration.put("vr", waitingVr);
            Map<String, Object> waitingAi = new LinkedHashMap<>();
            waitingAi.put("eventType", "WAITING_FOR_VR");
            waitingAi.put("dangerLevel", 0);
            waitingAi.put("dangerType", "");
            waitingAi.put("studentProceeded", null);
            waitingAi.put("decision", "NONE");
            waitingAi.put("timestamp", null);
            integration.put("ai", waitingAi);
            integration.put("web", Map.of("lastRefresh", LocalDateTime.now().toString(),
                    "refreshIntervalSeconds", 3));
            integration.put("timeline", List.of());
            return integration;
        }

        com.example.chemvr.model.ExperimentProgressEntity session = availableSessions.stream()
                .filter(this::isActiveSession)
                .findFirst()
                .orElse(availableSessions.get(0));
        String studentId = session.getStudentId();
        String experimentId = session.getExperimentId();
        String runId = session.getRunId();
        integration.put("studentId", studentId);
        integration.put("experimentId", experimentId);
        integration.put("runId", hasRunId(runId) ? runId : null);
        integration.put("experimentName", session.getExperimentName());

        Map<String, Object> vr = new LinkedHashMap<>();
        vr.put("currentStep", session.getCurrentStep());
        vr.put("totalSteps", session.getTotalSteps());
        vr.put("progress", session.getProgress());
        vr.put("score", session.getScore());
        vr.put("status", session.getStatus());
        vr.put("focusedObject", session.getFocusedObject());
        vr.put("operation", session.getOperation());
        vr.put("reaction", session.getReaction());
        vr.put("equation", session.getEquation());
        vr.put("chartProfile", session.getChartProfile());
        vr.put("temperature", session.getTemperature());
        vr.put("ph", session.getPh());
        vr.put("gasFlow", session.getGasFlow());
        vr.put("precipitateAmount", session.getPrecipitateAmount());
        vr.put("reactionProgress", session.getReactionProgress());
        vr.put("updatedAt", session.getUpdatedAt());
        vr.put("runId", hasRunId(runId) ? runId : null);
        if (hasRunId(runId)) {
            List<ScoreRecord> runScores = chemVRService.getScoresByStudentAndExperimentAndRunId(
                    studentId, experimentId, runId);
            if (runScores != null && !runScores.isEmpty()) {
                ScoreRecord latestScore = runScores.get(0);
                vr.put("scoreSubmitted", true);
                vr.put("score", latestScore.getScore());
                vr.put("maxScore", latestScore.getMaxScore());
                vr.put("scoreSubmittedAt", latestScore.getSubmittedAt());
            } else {
                vr.put("scoreSubmitted", false);
            }
        }
        integration.put("vr", vr);

        List<ExperimentLogEntity> relatedLogs = hasRunId(runId)
                ? logService.getLogsByStudentAndExperimentAndRunId(studentId, experimentId, runId)
                : logService.getLogsByStudentAndExperiment(studentId, experimentId);
        relatedLogs = relatedLogs == null ? new ArrayList<>() : new ArrayList<>(relatedLogs);
        relatedLogs.sort(Comparator.comparing(ExperimentLogEntity::getTimestamp,
                Comparator.nullsFirst(Comparator.naturalOrder())).reversed());

        List<com.example.chemvr.model.QALogEntity> relatedQuestions;
        if (hasRunId(runId)) {
            relatedQuestions = new ArrayList<>(qaLogService.getLogsByStudentAndExperimentAndRunId(
                    studentId, experimentId, runId));
            relatedQuestions.removeIf(q -> q == null || QALogService.TEACHER_PREVIEW_SOURCE.equals(q.getSource()));
        } else {
            List<com.example.chemvr.model.QALogEntity> studentQuestions = qaLogService.getLogsByStudent(studentId);
            relatedQuestions = studentQuestions == null
                    ? new ArrayList<>()
                    : studentQuestions.stream()
                        .filter(Objects::nonNull)
                        .filter(q -> !QALogService.TEACHER_PREVIEW_SOURCE.equals(q.getSource()))
                        .filter(q -> Objects.equals(experimentId, q.getExperimentId()))
                        .collect(java.util.stream.Collectors.toCollection(ArrayList::new));
        }
        relatedQuestions.sort(Comparator.comparing(com.example.chemvr.model.QALogEntity::getAskedAt,
                Comparator.nullsFirst(Comparator.naturalOrder())).reversed());

        // Prefer the most meaningful risk stage for the AI card. A confirmed
        // choice must remain visible even when the client subsequently uploads
        // the physical consequence as a second (VR) operation record.
        ExperimentLogEntity latestLog = selectLatestAiEvent(relatedLogs);
        Map<String, Object> ai = new LinkedHashMap<>();
        if (latestLog == null) {
            ai.put("eventType", "SAFE_MONITORING");
            ai.put("dangerLevel", 0);
            ai.put("dangerType", "");
            ai.put("studentProceeded", null);
            ai.put("decision", "NONE");
            ai.put("timestamp", null);
        } else {
            ai.put("eventType", aiEventType(latestLog));
            ai.put("dangerLevel", latestLog.getDangerLevel());
            ai.put("dangerType", latestLog.getDangerType());
            ai.put("message", latestLog.getFeedback());
            ai.put("studentProceeded", latestLog.getStudentProceeded());
            ai.put("decision", decisionLabel(latestLog.getStudentProceeded()));
            ai.put("timestamp", latestLog.getTimestamp());
            ai.put("operationType", latestLog.getOperationType());
        }
        integration.put("ai", ai);
        integration.put("web", Map.of("lastRefresh", LocalDateTime.now().toString(),
                "refreshIntervalSeconds", 3));
        integration.put("timeline", buildIntegrationTimeline(session, relatedLogs, relatedQuestions));
        return integration;
    }

    private boolean isActiveSession(com.example.chemvr.model.ExperimentProgressEntity session) {
        String status = session.getStatus();
        return status == null || !("COMPLETED".equalsIgnoreCase(status)
                || "COMPLETE".equalsIgnoreCase(status)
                || "FINISHED".equalsIgnoreCase(status)
                || "DONE".equalsIgnoreCase(status));
    }

    private boolean hasRunId(String runId) {
        return runId != null && !runId.isBlank();
    }

    private String decisionLabel(Boolean proceeded) {
        if (proceeded == null) return "PENDING";
        return proceeded ? "CONTINUE" : "CANCEL";
    }

    private ExperimentLogEntity selectLatestAiEvent(List<ExperimentLogEntity> logs) {
        if (logs == null || logs.isEmpty()) return null;

        ExperimentLogEntity decision = logs.stream()
                .filter(ExperimentLogEntity::isDanger)
                .filter(log -> isOperationType(log, "DANGER_REPORT"))
                .findFirst()
                .orElse(null);
        if (decision != null) return decision;

        ExperimentLogEntity interception = logs.stream()
                .filter(ExperimentLogEntity::isDanger)
                .filter(log -> isOperationType(log, "DANGER_INTERCEPT"))
                .findFirst()
                .orElse(null);
        if (interception != null) return interception;

        return logs.stream()
                .filter(ExperimentLogEntity::isDanger)
                .findFirst()
                .orElse(logs.get(0));
    }

    private String aiEventType(ExperimentLogEntity log) {
        if (log == null) return "SAFE_MONITORING";
        if (!log.isDanger()) return "SAFE_OPERATION";
        if (isOperationType(log, "DANGER_EXECUTION")) return "DANGER_EXECUTED";
        return "DANGER_INTERCEPTED";
    }

    private boolean isOperationType(ExperimentLogEntity log, String expected) {
        if (log == null || log.getOperationType() == null) return false;
        String actual = log.getOperationType().trim();
        if (expected.equalsIgnoreCase(actual)) return true;
        // Unity's acknowledged-pour telemetry predates the explicit event
        // names. Keep it as a distinct consequence stage for old clients.
        return "DANGER_EXECUTION".equalsIgnoreCase(expected)
                && (actual.toLowerCase(Locale.ROOT).contains("danger_confirmed")
                    || actual.toLowerCase(Locale.ROOT).contains("danger_execution"));
    }

    private List<Map<String, Object>> buildIntegrationTimeline(
            com.example.chemvr.model.ExperimentProgressEntity session,
            List<ExperimentLogEntity> logs,
            List<com.example.chemvr.model.QALogEntity> questions) {
        List<Map<String, Object>> timeline = new ArrayList<>();
        if (session.getUpdatedAt() != null) {
            Map<String, Object> progress = new LinkedHashMap<>();
            progress.put("timestamp", session.getUpdatedAt());
            progress.put("source", "VR");
            progress.put("eventType", "PROGRESS_UPDATE");
            progress.put("title", "VR进度同步");
            progress.put("detail", "步骤 " + session.getCurrentStep() + "/" + session.getTotalSteps()
                    + " · " + Math.round(session.getProgress()) + "%");
            timeline.add(progress);
        }
        for (ExperimentLogEntity log : logs) {
            Map<String, Object> event = new LinkedHashMap<>();
            event.put("timestamp", log.getTimestamp());
            boolean danger = log.isDanger();
            boolean dangerDecision = "DANGER_REPORT".equalsIgnoreCase(log.getOperationType());
            boolean dangerInterception = isOperationType(log, "DANGER_INTERCEPT");
            boolean dangerExecution = isOperationType(log, "DANGER_EXECUTION");
            Boolean proceeded = log.getStudentProceeded();
            event.put("source", danger && (dangerDecision || dangerInterception) ? "AI" : "VR");
            event.put("eventType", !danger ? "OPERATION" : dangerExecution ? "DANGER_EXECUTION" : "DANGER");
            String dangerTitle;
            if (!danger) {
                dangerTitle = "实验操作记录";
            } else if (dangerDecision) {
                dangerTitle = switch (decisionLabel(proceeded)) {
                    case "CONTINUE" -> "学生选择继续体验";
                    case "CANCEL" -> "学生取消危险操作";
                    default -> "等待学生决策";
                };
            } else if (dangerInterception) {
                dangerTitle = "AI危险拦截";
            } else if (dangerExecution) {
                dangerTitle = "危险后果已执行";
            } else {
                dangerTitle = "VR危险操作记录";
            }
            event.put("title", dangerTitle);
            // Keep the raw risk type in detail. DANGER_REPORT already carries
            // its human-readable decision in the title, so the web console
            // does not repeat it in the detail row.
            // The intercept node should show the AI's explanation in the
            // evidence timeline. The normalized danger type remains available
            // as its own field for filtering and analytics.
            event.put("detail", dangerInterception ? log.getOperation()
                    : danger ? log.getDangerType() : log.getOperation());
            event.put("dangerLevel", log.getDangerLevel());
            event.put("studentProceeded", log.getStudentProceeded());
            event.put("decision", dangerExecution ? "EXECUTED" : decisionLabel(log.getStudentProceeded()));
            event.put("operationType", log.getOperationType());
            timeline.add(event);
        }
        for (com.example.chemvr.model.QALogEntity question : questions) {
            Map<String, Object> event = new LinkedHashMap<>();
            event.put("timestamp", question.getAskedAt());
            event.put("source", "AI");
            event.put("eventType", "QUESTION");
            event.put("title", questionTimelineTitle(question.getSource()));
            event.put("detail", question.getQuestion());
            event.put("answer", question.getAnswer());
            event.put("questionSource", question.getSource());
            timeline.add(event);
        }
        timeline.sort(Comparator.comparing(
                (Map<String, Object> event) -> (LocalDateTime) event.get("timestamp"),
                Comparator.nullsFirst(Comparator.naturalOrder())).reversed());
        return timeline.stream().limit(20).toList();
    }

    private String questionTimelineTitle(String source) {
        if (source == null || source.isBlank()) return "AI问答";

        String normalized = source.trim().toLowerCase(Locale.ROOT);
        if (normalized.contains("voice") || normalized.contains("vosk") || normalized.contains("speech")) {
            return "AI语音问答";
        }
        if (normalized.equals("text") || normalized.contains("typed") || normalized.contains("keyboard")) {
            return "AI文字问答";
        }
        return "AI问答";
    }

    @GetMapping("/trends")
    public ResponseEntity<List<Map<String, Object>>> getTrends(@RequestParam(defaultValue = "7") int days) {
        return ResponseEntity.ok(statisticsService.getTrends(days));
    }

    @com.example.chemvr.common.AuditLog(action = "生成演示数据", detail = "生成/重置演示数据")
    @PostMapping("/demo/seed")
    public ResponseEntity<Map<String, Object>> seedDemoData(
            @RequestParam(defaultValue = "7") int days,
            @RequestParam(defaultValue = "false") boolean clear) {
        return ResponseEntity.ok(demoDataService.seedDemoData(days, clear));
    }

    @com.example.chemvr.common.AuditLog(action = "导出成绩", detail = "导出学生成绩CSV")
    @GetMapping(value = "/export/scores", produces = "text/csv;charset=UTF-8")
    public ResponseEntity<String> exportScores() {
        StringBuilder csv = new StringBuilder("\uFEFF");
        // Keep the run boundary in exported evidence so a replayed showcase
        // can be matched to its VR frames and teacher timeline without
        // relying on a timestamp guess.
        csv.append("学号,实验ID,运行批次,成绩,满分,完成步骤,总步骤,危险次数,用时(秒),提交时间\n");
        for (ScoreRecord record : chemVRService.getAllScores()) {
            csv.append(csvCell(record.getStudentId())).append(',')
               .append(csvCell(record.getExperimentId())).append(',')
               .append(csvCell(record.getRunId())).append(',')
               .append(record.getScore()).append(',')
               .append(record.getMaxScore()).append(',')
               .append(record.getCompletedSteps()).append(',')
               .append(record.getTotalSteps()).append(',')
               .append(record.getDangerCount()).append(',')
               .append(record.getDurationSeconds()).append(',')
               .append(csvCell(record.getSubmittedAt() == null ? "" : record.getSubmittedAt().toString())).append('\n');
        }
        return csvResponse("chemvr_scores.csv", csv.toString());
    }

    @com.example.chemvr.common.AuditLog(action = "导出日志", detail = "导出实验操作日志CSV")
    @GetMapping(value = "/export/logs", produces = "text/csv;charset=UTF-8")
    public ResponseEntity<String> exportLogs() {
        StringBuilder csv = new StringBuilder("\uFEFF");
        csv.append("时间,学号,实验ID,运行批次,操作,类型,是否危险,危险类型,危险等级,反馈\n");
        for (ExperimentLogEntity log : logService.getAllLogs()) {
            csv.append(csvCell(log.getTimestamp() == null ? "" : log.getTimestamp().toString())).append(',')
               .append(csvCell(log.getStudentId())).append(',')
               .append(csvCell(log.getExperimentId())).append(',')
               .append(csvCell(log.getRunId())).append(',')
               .append(csvCell(log.getOperation())).append(',')
               .append(csvCell(log.getOperationType())).append(',')
               .append(log.isDanger() ? "是" : "否").append(',')
               .append(csvCell(log.getDangerType())).append(',')
               .append(log.getDangerLevel()).append(',')
               .append(csvCell(log.getFeedback())).append('\n');
        }
        return csvResponse("chemvr_logs.csv", csv.toString());
    }

    @GetMapping(value = "/export/qa", produces = "text/csv;charset=UTF-8")
    public ResponseEntity<String> exportQa() {
        StringBuilder csv = new StringBuilder("\uFEFF");
        csv.append("学号,实验ID,运行批次,问题,回答,准确,来源,提问时间\n");
        for (com.example.chemvr.model.QALogEntity log : qaLogService.getRecentLogs(500)) {
            csv.append(csvCell(log.getStudentId())).append(',')
               .append(csvCell(log.getExperimentId())).append(',')
               .append(csvCell(log.getRunId())).append(',')
               .append(csvCell(log.getQuestion())).append(',')
               .append(csvCell(log.getAnswer())).append(',')
               .append(log.isAccurate() ? "是" : "否").append(',')
               .append(csvCell(log.getSource())).append(',')
               .append(csvCell(log.getAskedAt() == null ? "" : log.getAskedAt().toString())).append('\n');
        }
        return csvResponse("chemvr_qa.csv", csv.toString());
    }

    private ResponseEntity<String> csvResponse(String filename, String content) {
        return ResponseEntity.ok()
            .header(HttpHeaders.CONTENT_DISPOSITION, "attachment; filename=\"" + filename + "\"")
            .contentType(MediaType.parseMediaType("text/csv;charset=UTF-8"))
            .body(content);
    }

    private String csvCell(String value) {
        if (value == null) return "";
        String escaped = value.replace("\"", "\"\"");
        if (escaped.contains(",") || escaped.contains("\n") || escaped.contains("\"")) {
            return "\"" + escaped + "\"";
        }
        return escaped;
    }

    @GetMapping("/dangerAnalysis")
    public ResponseEntity<Map<String, Object>> getDangerAnalysis() {
        Map<String, Object> analysis = new LinkedHashMap<>();
        
        List<ExperimentLogEntity> dangerLogs = logService.getDangerLogs();
        
        Map<String, Long> dangerFrequency = new LinkedHashMap<>();
        dangerLogs.forEach(d -> {
            String type = d.getDangerType() != null && !d.getDangerType().isEmpty() ? d.getDangerType() : "未知";
            dangerFrequency.merge(type, 1L, Long::sum);
        });
        analysis.put("dangerFrequency", dangerFrequency);
        
        List<Map.Entry<String, Long>> sortedDangers = new ArrayList<>(dangerFrequency.entrySet());
        sortedDangers.sort((a, b) -> b.getValue().compareTo(a.getValue()));
        analysis.put("topDangers", sortedDangers.subList(0, Math.min(5, sortedDangers.size())));
        
        Map<String, Long> dangerByStudent = new LinkedHashMap<>();
        dangerLogs.forEach(d -> dangerByStudent.merge(d.getStudentId(), 1L, Long::sum));
        analysis.put("dangerByStudent", dangerByStudent);
        
        List<String> recommendations = new ArrayList<>();
        if (dangerFrequency.containsKey("水倒入浓硫酸"))
            recommendations.add("建议增加浓硫酸稀释专项训练");
        if (dangerFrequency.containsKey("试管口对人"))
            recommendations.add("建议加强加热操作安全培训");
        if (dangerFrequency.containsKey("钠与水") || dangerFrequency.containsKey("金属钠"))
            recommendations.add("建议在VR中增加活泼金属实验的安全演示");
        if (!dangerFrequency.isEmpty())
            recommendations.add("建议定期进行安全知识测试");
        analysis.put("recommendations", recommendations);
        
        return ResponseEntity.ok(analysis);
    }

    // ==================== 操作审计日志查询 ====================

    /** 分页查询操作审计日志。 */
    @GetMapping("/audit/logs")
    public Map<String, Object> getAuditLogs(
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size) {
        org.springframework.data.domain.Page<com.example.chemvr.model.AuditLog> p =
                auditLogRepository.findByOrderByCreatedAtDesc(
                        org.springframework.data.domain.PageRequest.of(page, size));
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("content", p.getContent());
        result.put("totalElements", p.getTotalElements());
        result.put("totalPages", p.getTotalPages());
        result.put("page", p.getNumber());
        result.put("size", p.getSize());
        return result;
    }
}
