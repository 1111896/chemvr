package com.example.chemvr.repository;

import com.example.chemvr.model.QALogEntity;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;

public interface QALogRepository extends JpaRepository<QALogEntity, Long> {
    List<QALogEntity> findByStudentIdOrderByAskedAtDesc(String studentId);
    List<QALogEntity> findByExperimentIdOrderByAskedAtDesc(String experimentId);
    List<QALogEntity> findByStudentIdAndExperimentIdAndRunIdOrderByAskedAtDesc(String studentId, String experimentId, String runId);
    List<QALogEntity> findAllByOrderByAskedAtDesc();
    long countBySource(String source);
}
