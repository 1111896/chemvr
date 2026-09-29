package com.example.chemvr.service;

import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.model.QALogEntity;
import com.example.chemvr.model.ScoreRecord;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import com.example.chemvr.repository.QALogRepository;
import com.example.chemvr.repository.ScoreRecordRepository;
import org.springframework.stereotype.Service;
import java.time.LocalDate;
import java.time.LocalDateTime;

import java.util.*;
import java.util.stream.Collectors;

@Service
public class StatisticsService {
    private final ExperimentLogEntityRepository logRepository;
    private final ScoreRecordRepository scoreRepository;
    private final QALogRepository qaLogRepository;

    public StatisticsService(ExperimentLogEntityRepository logRepository,
                             ScoreRecordRepository scoreRepository,
                             QALogRepository qaLogRepository) {
        this.logRepository = logRepository;
        this.scoreRepository = scoreRepository;
        this.qaLogRepository = qaLogRepository;
    }

    public List<Map<String, Object>> getTrends(int days) {
        int safeDays = Math.max(2, Math.min(days, 30));
        LocalDate today = LocalDate.now();
        List<Map<String, Object>> trends = new ArrayList<>();

        for (int i = safeDays - 1; i >= 0; i--) {
            LocalDate date = today.minusDays(i);
            LocalDateTime start = date.atStartOfDay();
            LocalDateTime end = date.plusDays(1).atStartOfDay();

            List<ExperimentLogEntity> dayLogs = logRepository.findByTimestampBetween(start, end);
            long operations = dayLogs.size();
            long dangers = dayLogs.stream().filter(ExperimentLogEntity::isDanger).count();

            long scores = scoreRepository.findAllByOrderBySubmittedAtDesc().stream()
                .filter(record -> {
                    LocalDateTime t = record.getSubmittedAt();
                    return t != null && !t.isBefore(start) && t.isBefore(end);
                })
                .count();

            long questions = qaLogRepository.findAllByOrderByAskedAtDesc().stream()
                .filter(log -> {
                    LocalDateTime t = log.getAskedAt();
                    return t != null && !t.isBefore(start) && t.isBefore(end);
                })
                .count();

            Map<String, Object> point = new LinkedHashMap<>();
            point.put("date", date.toString());
            point.put("operations", operations);
            point.put("dangers", dangers);
            point.put("scores", scores);
            point.put("questions", questions);
            trends.add(point);
        }
        return trends;
    }

    public Map<String, Integer> dangerStatistics() {
        Map<String, Integer> stats = new HashMap<>();
        List<ExperimentLogEntity> logs = logRepository.findByIsDangerTrue();
        for (ExperimentLogEntity log : logs) {
            String type = log.getDangerType();
            if (type != null && !type.isEmpty()) {
                stats.put(type, stats.getOrDefault(type, 0) + 1);
            }
        }
        return stats;
    }

    public Map<String, List<String>> studentDangerOperations() {
        Map<String, List<String>> ops = new HashMap<>();
        List<ExperimentLogEntity> logs = logRepository.findByIsDangerTrue();
        for (ExperimentLogEntity log : logs) {
            String studentId = log.getStudentId();
            if (studentId != null) {
                ops.computeIfAbsent(studentId, k -> new ArrayList<>()).add(log.getDangerType());
            }
        }
        return ops;
    }

    public Map<String, Object> getDashboardStats() {
        long totalLogs = logRepository.count();
        long dangerLogs = logRepository.countByIsDangerTrue();

        Map<String, Object> stats = new HashMap<>();
        stats.put("totalLogs", totalLogs);
        stats.put("dangerLogs", dangerLogs);
        stats.put("dangerRate", totalLogs > 0
            ? String.format("%.1f%%", (double) dangerLogs / totalLogs * 100)
            : "0%");
        stats.put("totalScores", scoreRepository.count());
        return stats;
    }

    public Map<String, Integer> dangerLevelDistribution() {
        Map<String, Integer> distribution = new LinkedHashMap<>();
        distribution.put("提示(1级)", 0);
        distribution.put("警告(2级)", 0);
        distribution.put("危险(3级)", 0);

        List<ExperimentLogEntity> dangerLogs = logRepository.findByIsDangerTrue();
        for (ExperimentLogEntity log : dangerLogs) {
            int level = log.getDangerLevel();
            switch (level) {
                case 1 -> distribution.merge("提示(1级)", 1, Integer::sum);
                case 2 -> distribution.merge("警告(2级)", 1, Integer::sum);
                case 3 -> distribution.merge("危险(3级)", 1, Integer::sum);
            }
        }
        return distribution;
    }

    public Map<String, Integer> operationTypeDistribution() {
        Map<String, Integer> distribution = new HashMap<>();
        List<ExperimentLogEntity> logs = logRepository.findAll();
        for (ExperimentLogEntity log : logs) {
            String type = log.getOperationType();
            if (type != null && !type.isEmpty()) {
                distribution.merge(type, 1, Integer::sum);
            }
        }
        return distribution;
    }

    public List<ScoreRecord> getRecentScores(int limit) {
        int safeLimit = Math.max(1, Math.min(limit, 1000));
        return scoreRepository.findAllByOrderBySubmittedAtDesc().stream()
            .limit(safeLimit)
            .collect(Collectors.toList());
    }

    public Map<String, Object> getStudentStats(String studentId) {
        Map<String, Object> stats = new HashMap<>();
        List<ExperimentLogEntity> studentLogs = logRepository.findByStudentId(studentId);
        List<ScoreRecord> studentScores = scoreRepository.findByStudentId(studentId);

        long dangerCount = studentLogs.stream().filter(ExperimentLogEntity::isDanger).count();
        double avgScore = studentScores.stream()
            .mapToInt(ScoreRecord::getScore)
            .average().orElse(0.0);

        stats.put("totalOperations", studentLogs.size());
        stats.put("dangerOperations", dangerCount);
        stats.put("dangerRate", studentLogs.size() > 0
            ? String.format("%.1f%%", (double) dangerCount / studentLogs.size() * 100)
            : "0%");
        stats.put("averageScore", String.format("%.1f", avgScore));
        stats.put("experimentCount", studentScores.size());
        return stats;
    }
}
