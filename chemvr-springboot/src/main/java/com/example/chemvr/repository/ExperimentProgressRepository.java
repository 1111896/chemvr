package com.example.chemvr.repository;

import com.example.chemvr.model.ExperimentProgressEntity;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.util.List;
import java.util.Optional;

@Repository
public interface ExperimentProgressRepository extends JpaRepository<ExperimentProgressEntity, Long> {
    Optional<ExperimentProgressEntity> findByStudentIdAndExperimentId(String studentId, String experimentId);
    Optional<ExperimentProgressEntity> findByRunId(String runId);
    List<ExperimentProgressEntity> findAllByOrderByUpdatedAtDesc();
    long countByStatus(String status);
}
