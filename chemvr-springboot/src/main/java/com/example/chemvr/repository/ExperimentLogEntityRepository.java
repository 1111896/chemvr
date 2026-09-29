package com.example.chemvr.repository;

import com.example.chemvr.model.ExperimentLogEntity;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.time.LocalDateTime;
import java.util.List;

@Repository
public interface ExperimentLogEntityRepository extends JpaRepository<ExperimentLogEntity, Long> {
    List<ExperimentLogEntity> findByStudentId(String studentId);
    List<ExperimentLogEntity> findByExperimentId(String experimentId);
    List<ExperimentLogEntity> findByIsDangerTrue();
    List<ExperimentLogEntity> findByStudentIdAndExperimentId(String studentId, String experimentId);
    List<ExperimentLogEntity> findByStudentIdAndExperimentIdAndRunId(String studentId, String experimentId, String runId);
    /**
     * Recent danger candidates are used to correlate the low-level VR
     * operation upload with the subsequent explicit AI interception call.
     * Keeping this query scoped to one learner/experiment avoids treating an
     * unrelated learner's event as the same safety boundary.
     */
    List<ExperimentLogEntity> findByStudentIdAndExperimentIdAndIsDangerTrueAndTimestampAfterOrderByTimestampDesc(
            String studentId, String experimentId, LocalDateTime timestamp);
    List<ExperimentLogEntity> findByStudentIdAndExperimentIdAndRunIdAndIsDangerTrueAndTimestampAfterOrderByTimestampDesc(
            String studentId, String experimentId, String runId, LocalDateTime timestamp);
    List<ExperimentLogEntity> findByTimestampBetween(LocalDateTime start, LocalDateTime end);
    List<ExperimentLogEntity> findByDangerType(String dangerType);
    long countByIsDangerTrue();
    long countByStudentId(String studentId);
}
