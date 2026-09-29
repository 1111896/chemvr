package com.example.chemvr.service;

import com.example.chemvr.entity.ProgressUpdate;
import com.example.chemvr.model.ExperimentProgressEntity;
import com.example.chemvr.repository.ExperimentProgressRepository;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;

@Service
public class ProgressTrackingService {
    private static final long LIVE_WINDOW_SECONDS = 45;
    private final ExperimentProgressRepository progressRepository;

    public ProgressTrackingService(ExperimentProgressRepository progressRepository) {
        this.progressRepository = progressRepository;
    }

    @Transactional
    public ExperimentProgressEntity update(ProgressUpdate update) {
        String studentId = normalize(update.getStudentId(), "unknown");
        String experimentId = normalize(update.getExperimentId(), "unknown");
        String runId = normalize(update.getRunId(), "");
        Optional<ExperimentProgressEntity> existing = runId.isEmpty()
            ? progressRepository.findByStudentIdAndExperimentId(studentId, experimentId)
            : progressRepository.findByRunId(runId);
        ExperimentProgressEntity progress = existing.orElseGet(ExperimentProgressEntity::new);

        progress.setStudentId(studentId);
        progress.setExperimentId(experimentId);
        progress.setRunId(runId.isEmpty() ? null : runId);
        progress.setExperimentName(normalize(update.getExperimentName(), experimentId));
        progress.setFocusedObject(normalize(update.getFocusedObject(), ""));
        progress.setOperation(normalize(update.getOperation(), ""));
        progress.setReaction(normalize(update.getReaction(), ""));
        progress.setEquation(normalize(update.getEquation(), ""));
        progress.setChartProfile(normalize(update.getChartProfile(), "observe"));
        progress.setTemperature(update.getTemperature());
        progress.setPh(update.getPh());
        progress.setGasFlow(Math.max(0f, update.getGasFlow()));
        progress.setPrecipitateAmount(Math.max(0f, Math.min(1f, update.getPrecipitateAmount())));
        progress.setReactionProgress(Math.max(0f, Math.min(1f, update.getReactionProgress())));
        progress.setCurrentStep(Math.max(0, update.getCurrentStep()));
        progress.setTotalSteps(Math.max(0, update.getTotalSteps()));
        progress.setProgress(Math.max(0f, Math.min(100f, update.getProgress())));
        progress.setScore(Math.max(0f, update.getScore()));
        progress.setStatus(normalize(update.getStatus(), "IN_PROGRESS"));
        progress.setUpdatedAt(LocalDateTime.now());
        return progressRepository.save(progress);
    }

    public List<ExperimentProgressEntity> getActiveProgress() {
        return getRecentProgress().stream()
                .filter(progress -> progress.getStatus() == null
                        || !("COMPLETED".equalsIgnoreCase(progress.getStatus())
                        || "COMPLETE".equalsIgnoreCase(progress.getStatus())
                        || "FINISHED".equalsIgnoreCase(progress.getStatus())
                        || "DONE".equalsIgnoreCase(progress.getStatus())))
                .toList();
    }

    /**
     * Returns the short-lived evidence window used by the teacher console.
     * Completed sessions remain available here so the integration card can
     * show a just-finished result without resurrecting old classroom data.
     */
    public List<ExperimentProgressEntity> getRecentProgress() {
        LocalDateTime cutoff = LocalDateTime.now().minusSeconds(LIVE_WINDOW_SECONDS);
        return progressRepository.findAllByOrderByUpdatedAtDesc().stream()
                .filter(progress -> progress != null)
                .filter(progress -> progress.getUpdatedAt() != null
                        && !progress.getUpdatedAt().isBefore(cutoff))
                .toList();
    }

    private String normalize(String value, String fallback) {
        return value == null || value.isBlank() ? fallback : value.trim();
    }
}
