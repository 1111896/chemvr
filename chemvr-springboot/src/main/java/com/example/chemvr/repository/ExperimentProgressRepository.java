package com.example.chemvr.repository;

import com.example.chemvr.model.ExperimentProgressEntity;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Modifying;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.stereotype.Repository;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;

@Repository
public interface ExperimentProgressRepository extends JpaRepository<ExperimentProgressEntity, Long> {
    Optional<ExperimentProgressEntity> findByStudentIdAndExperimentId(String studentId, String experimentId);
    Optional<ExperimentProgressEntity> findByRunId(String runId);
    List<ExperimentProgressEntity> findAllByOrderByUpdatedAtDesc();
    long countByStatus(String status);

    @Modifying
    @Query("DELETE FROM ExperimentProgressEntity e WHERE e.updatedAt < :cutoff")
    int deleteByUpdatedAtBefore(@Param("cutoff") LocalDateTime cutoff);
}
