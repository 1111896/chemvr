package com.example.chemvr.service;

import com.example.chemvr.entity.DangerOperation;
import com.example.chemvr.entity.OperationUpload;
import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import org.springframework.stereotype.Service;

import java.time.LocalDateTime;
import java.util.Collections;
import java.util.List;
import java.util.Locale;
import java.util.Optional;

@Service
public class ExperimentLogService {
    /**
     * The Unity client first uploads the physical operation so the AI can
     * classify it, then posts /danger/intercept when the warning boundary is
     * shown.  Both requests describe one safety event.  Correlate them for a
     * short window instead of showing two red events in the teacher timeline.
     */
    private static final long INTERCEPTION_CORRELATION_WINDOW_SECONDS = 15;
    private static final String DANGER_REPORT = "DANGER_REPORT";
    private static final String DANGER_INTERCEPT = "DANGER_INTERCEPT";
    private static final String DANGER_EXECUTION = "DANGER_EXECUTION";

    private final ExperimentLogEntityRepository logRepository;
    private final DangerMonitorService dangerMonitor;

    public ExperimentLogService(ExperimentLogEntityRepository logRepository, DangerMonitorService dangerMonitor) {
        this.logRepository = logRepository;
        this.dangerMonitor = dangerMonitor;
    }

    public ExperimentLogEntity recordOperation(OperationUpload upload) {
        DangerOperation danger = dangerMonitor.detectDanger(upload.getOperation());
        boolean acknowledgedDangerExecution = isAcknowledgedDangerExecution(upload);
        if (danger == null && acknowledgedDangerExecution) {
            // The Unity consequence telemetry intentionally uses a readable
            // caption (for example, "已确认危险体验：水 -> 浓硫酸") rather
            // than repeating the raw detector phrase. Reconstruct the pour
            // order from structured liquid fields so the teacher timeline can
            // distinguish the simulated consequence from a normal operation.
            danger = dangerMonitor.detectDanger(buildAcknowledgedPourDescription(upload));
            if (danger == null) {
                danger = new DangerOperation("已确认危险体验", "学生已确认继续体验危险后果", 3);
            }
        }
        String feedback = dangerMonitor.getWarning(danger);
        int scoreChange = dangerMonitor.getDangerScore(danger);

        ExperimentLogEntity log = new ExperimentLogEntity();
        log.setStudentId(upload.getStudentId());
        log.setExperimentId(upload.getExperimentId());
        log.setRunId(normalizeRunId(upload.getRunId()));
        log.setOperation(upload.getOperation());
        log.setOperationType(acknowledgedDangerExecution ? DANGER_EXECUTION : upload.getOperationType());
        log.setLiquidA(upload.getLiquidA());
        log.setLiquidB(upload.getLiquidB());
        log.setTemperature(upload.getTemperature());
        log.setVolume(upload.getVolume());
        log.setTimestamp(LocalDateTime.now());
        log.setDanger(danger != null);
        log.setDangerType(danger != null ? danger.getDangerType() : "");
        log.setDangerLevel(danger != null ? danger.getLevel() : 0);
        log.setFeedback(feedback);
        log.setScoreChange(scoreChange);
        log.setStudentProceeded(acknowledgedDangerExecution && upload.getStudentProceeded() == null
                ? Boolean.TRUE : upload.getStudentProceeded());

        return logRepository.save(log);
    }

    private boolean isAcknowledgedDangerExecution(OperationUpload upload) {
        if (upload == null || upload.getOperationType() == null) return false;
        String operationType = upload.getOperationType().trim().toLowerCase(Locale.ROOT);
        return operationType.equals(DANGER_EXECUTION.toLowerCase(Locale.ROOT))
                || operationType.contains("danger_confirmed")
                || operationType.contains("danger_execution");
    }

    private String buildAcknowledgedPourDescription(OperationUpload upload) {
        String source = nullToEmpty(upload.getLiquidA()).trim();
        String target = nullToEmpty(upload.getLiquidB()).trim();
        if (!source.isEmpty() && !target.isEmpty()) {
            return "将" + source + "倒入" + target;
        }
        return nullToEmpty(upload.getOperation());
    }

    public ExperimentLogEntity recordDangerEvent(String studentId, String experimentId,
                                                   String dangerType, int dangerLevel,
                                                   String message, Boolean studentProceeded) {
        return recordDangerEvent(studentId, experimentId, null, dangerType, dangerLevel, message, studentProceeded);
    }

    public ExperimentLogEntity recordDangerEvent(String studentId, String experimentId, String runId,
                                                   String dangerType, int dangerLevel,
                                                   String message, Boolean studentProceeded) {
        int safeLevel = Math.max(1, Math.min(dangerLevel, 3));
        DangerOperation danger = new DangerOperation(dangerType, message, safeLevel);

        ExperimentLogEntity log = new ExperimentLogEntity();
        log.setStudentId(studentId);
        log.setExperimentId(experimentId);
        log.setRunId(normalizeRunId(runId));
        log.setOperation(message);
        log.setOperationType("DANGER_REPORT");
        log.setTimestamp(LocalDateTime.now());
        log.setDanger(true);
        log.setDangerType(dangerType);
        log.setDangerLevel(safeLevel);
        log.setFeedback(dangerMonitor.getWarning(danger));
        log.setScoreChange(dangerMonitor.getDangerScore(danger));
        log.setStudentProceeded(studentProceeded);
        return logRepository.save(log);
    }

    /**
     * Stores the point where the AI stopped the operation.  It deliberately
     * keeps the learner decision null: continuing or cancelling is reported
     * later as a distinct DANGER_REPORT record.
     */
    public ExperimentLogEntity recordDangerInterception(String studentId, String experimentId,
                                                         String dangerType, int dangerLevel,
                                                         String message) {
        return recordDangerInterception(studentId, experimentId, null, dangerType, dangerLevel, message);
    }

    public ExperimentLogEntity recordDangerInterception(String studentId, String experimentId, String runId,
                                                         String dangerType, int dangerLevel,
                                                         String message) {
        int safeLevel = Math.max(1, Math.min(dangerLevel, 3));
        String normalizedRunId = normalizeRunId(runId);
        DangerOperation detectedDanger = dangerMonitor.detectDanger(joinDangerText(dangerType, message));
        String canonicalDangerType = canonicalDangerType(dangerType, detectedDanger);
        if (detectedDanger != null) {
            safeLevel = Math.max(safeLevel, detectedDanger.getLevel());
        }
        final int correlationLevel = safeLevel;
        DangerOperation danger = new DangerOperation(canonicalDangerType, message, safeLevel);

        // A danger candidate is written by /uploadOperation before the
        // explicit interception callback. Promote that candidate in place so
        // the teacher receives one AI boundary event and no duplicate count.
        // The method is synchronized to close the read-then-save race when
        // the VR client retries the callback on a single backend instance.
        synchronized (this) {
            LocalDateTime now = LocalDateTime.now();
            LocalDateTime cutoff = now.minusSeconds(INTERCEPTION_CORRELATION_WINDOW_SECONDS);
            List<ExperimentLogEntity> recent = normalizedRunId.isEmpty()
                    ? logRepository.findByStudentIdAndExperimentIdAndIsDangerTrueAndTimestampAfterOrderByTimestampDesc(
                            studentId, experimentId, cutoff)
                    : logRepository.findByStudentIdAndExperimentIdAndRunIdAndIsDangerTrueAndTimestampAfterOrderByTimestampDesc(
                            studentId, experimentId, normalizedRunId, cutoff);
            if (recent == null) recent = Collections.emptyList();

            Optional<ExperimentLogEntity> candidate = recent.stream()
                    // Legacy callbacks have no run id; never let them rewrite
                    // evidence from a named run returned by the broader query.
                    .filter(log -> normalizeRunId(log.getRunId()).equals(normalizedRunId))
                    .filter(log -> !DANGER_REPORT.equalsIgnoreCase(nullToEmpty(log.getOperationType())))
                    .filter(log -> !DANGER_EXECUTION.equalsIgnoreCase(nullToEmpty(log.getOperationType())))
                    .filter(log -> log.getStudentProceeded() == null)
                    .filter(log -> matchesDanger(log, canonicalDangerType, correlationLevel))
                    .findFirst();
            if (candidate.isPresent()) {
                ExperimentLogEntity log = candidate.get();
                log.setOperation(message);
                log.setOperationType(DANGER_INTERCEPT);
                log.setTimestamp(now);
                log.setDanger(true);
                if (!isPlaceholderDangerType(canonicalDangerType)
                        || isPlaceholderDangerType(log.getDangerType())) {
                    log.setDangerType(canonicalDangerType);
                }
                log.setDangerLevel(Math.max(log.getDangerLevel(), safeLevel));
                log.setFeedback(dangerMonitor.getWarning(danger));
                log.setScoreChange(dangerMonitor.getDangerScore(danger));
                log.setStudentProceeded(null);
                return logRepository.save(log);
            }

            ExperimentLogEntity log = new ExperimentLogEntity();
            log.setStudentId(studentId);
            log.setExperimentId(experimentId);
            log.setRunId(normalizedRunId);
            log.setOperation(message);
            log.setOperationType(DANGER_INTERCEPT);
            log.setTimestamp(now);
            log.setDanger(true);
            log.setDangerType(canonicalDangerType);
            log.setDangerLevel(safeLevel);
            log.setFeedback(dangerMonitor.getWarning(danger));
            log.setScoreChange(dangerMonitor.getDangerScore(danger));
            log.setStudentProceeded(null);
            return logRepository.save(log);
        }
    }

    private boolean matchesDanger(ExperimentLogEntity log, String canonicalDangerType, int dangerLevel) {
        String existingType = nullToEmpty(log.getDangerType()).trim();
        String incomingType = nullToEmpty(canonicalDangerType).trim();
        if (!isPlaceholderDangerType(incomingType) && !isPlaceholderDangerType(existingType)) {
            return incomingType.equals(existingType);
        }
        // If one side has no canonical name, the level still gives a useful
        // guard against coalescing unrelated low/high-risk events.
        return log.getDangerLevel() == dangerLevel;
    }

    private String canonicalDangerType(String requestedType, DangerOperation detectedDanger) {
        if (detectedDanger != null && !isPlaceholderDangerType(detectedDanger.getDangerType())) {
            return detectedDanger.getDangerType();
        }
        return nullToEmpty(requestedType);
    }

    private String joinDangerText(String dangerType, String message) {
        String left = nullToEmpty(dangerType);
        String right = nullToEmpty(message);
        if (left.isEmpty()) return right;
        if (right.isEmpty()) return left;
        return left + " " + right;
    }

    private boolean isPlaceholderDangerType(String dangerType) {
        String normalized = nullToEmpty(dangerType).trim().toLowerCase(Locale.ROOT);
        return normalized.isEmpty() || normalized.equals("unknown")
                || normalized.equals("chemical_reaction") || normalized.equals("chemical-reaction");
    }

    private String nullToEmpty(String value) {
        return value == null ? "" : value;
    }

    public List<ExperimentLogEntity> getAllLogs() {
        return logRepository.findAll();
    }

    public List<ExperimentLogEntity> getLogsByStudent(String studentId) {
        return logRepository.findByStudentId(studentId);
    }

    public List<ExperimentLogEntity> getLogsByExperiment(String experimentId) {
        return logRepository.findByExperimentId(experimentId);
    }

    public List<ExperimentLogEntity> getDangerLogs() {
        return logRepository.findByIsDangerTrue();
    }

    public List<ExperimentLogEntity> getLogsByStudentAndExperiment(String studentId, String experimentId) {
        return logRepository.findByStudentIdAndExperimentId(studentId, experimentId);
    }

    public List<ExperimentLogEntity> getLogsByStudentAndExperimentAndRunId(
            String studentId, String experimentId, String runId) {
        return logRepository.findByStudentIdAndExperimentIdAndRunId(studentId, experimentId, normalizeRunId(runId));
    }

    public long getTotalLogCount() {
        return logRepository.count();
    }

    public long getDangerLogCount() {
        return logRepository.countByIsDangerTrue();
    }

    private String normalizeRunId(String runId) {
        return runId == null ? "" : runId.trim();
    }
}
