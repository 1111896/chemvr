package com.example.chemvr.service;

import com.example.chemvr.entity.QARequest;
import com.example.chemvr.entity.QAResponse;
import com.example.chemvr.model.QALogEntity;
import com.example.chemvr.repository.QALogRepository;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

@Service
public class QALogService {
    public static final String TEACHER_PREVIEW_SOURCE = "teacher_preview";

    private final QALogRepository qaLogRepository;

    public QALogService(QALogRepository qaLogRepository) {
        this.qaLogRepository = qaLogRepository;
    }

    public QALogEntity record(QARequest request, QAResponse response, String source) {
        String question = request != null ? request.getQuestion() : "";
        String answer = response != null ? response.getAnswer() : "";
        String context = request != null ? request.getContext() : "";
        String studentId = request != null ? request.getStudentId() : "unknown";
        String experimentId = request != null ? request.getExperimentId() : "";
        String runId = request != null ? request.getRunId() : "";
        boolean accurate = response != null && response.isAccurate();
        return record(studentId, experimentId, question, answer, context, accurate, source, runId);
    }

    public QALogEntity record(String studentId, String experimentId, String question,
                               String answer, String context, boolean accurate, String source) {
        return record(studentId, experimentId, question, answer, context, accurate, source, null);
    }

    public QALogEntity record(String studentId, String experimentId, String question,
                               String answer, String context, boolean accurate, String source, String runId) {
        if (question == null || question.isBlank()) {
            return null;
        }

        QALogEntity log = new QALogEntity(
            studentId == null || studentId.isBlank() ? "unknown" : studentId,
            experimentId,
            question.trim(),
            answer == null ? "" : answer,
            context == null ? "" : context,
            accurate,
            source == null ? "unknown" : source,
            runId == null || runId.isBlank() ? null : runId.trim()
        );
        return qaLogRepository.save(log);
    }

    public List<QALogEntity> getRecentLogs(int limit) {
        int safeLimit = Math.max(1, Math.min(limit, 500));
        List<QALogEntity> logs = qaLogRepository.findAllByOrderByAskedAtDesc().stream()
            .filter(this::isStudentQuestion)
            .collect(Collectors.toList());
        return logs.size() <= safeLimit ? logs : new ArrayList<>(logs.subList(0, safeLimit));
    }

    public List<QALogEntity> getLogsByStudent(String studentId) {
        return qaLogRepository.findByStudentIdOrderByAskedAtDesc(studentId);
    }

    public List<QALogEntity> getLogsByExperiment(String experimentId) {
        return qaLogRepository.findByExperimentIdOrderByAskedAtDesc(experimentId);
    }

    public List<QALogEntity> getLogsByStudentAndExperimentAndRunId(
            String studentId, String experimentId, String runId) {
        if (runId == null || runId.isBlank()) return List.of();
        return qaLogRepository.findByStudentIdAndExperimentIdAndRunIdOrderByAskedAtDesc(
                studentId, experimentId, runId.trim());
    }

    public long getTotalCount() {
        return qaLogRepository.count();
    }

    public long getStudentQuestionCount() {
        return qaLogRepository.findAllByOrderByAskedAtDesc().stream()
            .filter(this::isStudentQuestion)
            .count();
    }

    public Map<String, Object> getQaStats() {
        Map<String, Object> stats = new LinkedHashMap<>();
        List<QALogEntity> all = qaLogRepository.findAllByOrderByAskedAtDesc().stream()
            .filter(this::isStudentQuestion)
            .collect(Collectors.toList());

        stats.put("totalQuestions", all.size());
        stats.put("accurateQuestions", all.stream().filter(QALogEntity::isAccurate).count());
        stats.put("accuracyRate", all.isEmpty() ? 0 : (double) all.stream().filter(QALogEntity::isAccurate).count() / all.size() * 100);

        Map<String, Long> sourceDistribution = all.stream()
            .collect(Collectors.groupingBy(QALogEntity::getSource, LinkedHashMap::new, Collectors.counting()));
        stats.put("sourceDistribution", sourceDistribution);

        Map<String, Long> topicFrequency = new LinkedHashMap<>();
        for (QALogEntity log : all) {
            String topic = detectTopic(log.getQuestion());
            topicFrequency.merge(topic, 1L, Long::sum);
        }
        List<Map.Entry<String, Long>> sortedTopics = new ArrayList<>(topicFrequency.entrySet());
        sortedTopics.sort((a, b) -> b.getValue().compareTo(a.getValue()));
        stats.put("topTopics", sortedTopics.stream()
            .limit(10)
            .map(entry -> Map.of("topic", entry.getKey(), "count", entry.getValue()))
            .toList());

        Map<String, Long> questionsByStudent = all.stream()
            .collect(Collectors.groupingBy(QALogEntity::getStudentId, LinkedHashMap::new, Collectors.counting()));
        stats.put("questionsByStudent", questionsByStudent);

        return stats;
    }

    private boolean isStudentQuestion(QALogEntity log) {
        return !TEACHER_PREVIEW_SOURCE.equals(log.getSource());
    }

    private String detectTopic(String question) {
        if (question == null) return "其他";
        String normalized = question.replaceAll("[\\s\\p{Punct}]+", "");
        String[] topics = {
            "浓硫酸", "硫酸稀释", "中和反应", "酚酞", "石蕊", "盐酸", "氢氧化钠",
            "沉淀", "过氧化氢", "金属钠", "氯气", "氧化还原", "焰色反应"
        };
        for (String topic : topics) {
            if (normalized.contains(topic)) return topic;
        }
        return "其他";
    }
    }
