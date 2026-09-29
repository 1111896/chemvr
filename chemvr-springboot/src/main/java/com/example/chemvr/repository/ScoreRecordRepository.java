package com.example.chemvr.repository;

import com.example.chemvr.model.ScoreRecord;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.util.List;

@Repository
public interface ScoreRecordRepository extends JpaRepository<ScoreRecord, Long> {
    List<ScoreRecord> findByStudentId(String studentId);
    List<ScoreRecord> findByExperimentId(String experimentId);
    List<ScoreRecord> findByStudentIdOrderBySubmittedAtDesc(String studentId);
    List<ScoreRecord> findByExperimentIdOrderBySubmittedAtDesc(String experimentId);
    List<ScoreRecord> findByStudentIdAndExperimentIdAndRunIdOrderBySubmittedAtDesc(
            String studentId, String experimentId, String runId);
    List<ScoreRecord> findAllByOrderBySubmittedAtDesc();
}
