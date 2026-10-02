package com.example.chemvr.entity;

import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.Size;

public class ScoreSubmission {
    @Size(max = 64) private String studentId;
    @Size(max = 64) private String experimentId;
    @Size(max = 64) private String runId;
    @Min(0) @Max(10000) private int score;
    @Min(0) @Max(10000) private int maxScore;
    @Min(0) @Max(1000) private int completedSteps;
    @Min(0) @Max(1000) private int totalSteps;
    @Min(0) @Max(1000) private int dangerCount;
    @Min(0) private long durationSeconds;
    @Size(max = 2000) private String details;

    public ScoreSubmission() {}

    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
    public int getScore() { return score; }
    public void setScore(int score) { this.score = score; }
    public int getMaxScore() { return maxScore; }
    public void setMaxScore(int maxScore) { this.maxScore = maxScore; }
    public int getCompletedSteps() { return completedSteps; }
    public void setCompletedSteps(int completedSteps) { this.completedSteps = completedSteps; }
    public int getTotalSteps() { return totalSteps; }
    public void setTotalSteps(int totalSteps) { this.totalSteps = totalSteps; }
    public int getDangerCount() { return dangerCount; }
    public void setDangerCount(int dangerCount) { this.dangerCount = dangerCount; }
    public long getDurationSeconds() { return durationSeconds; }
    public void setDurationSeconds(long durationSeconds) { this.durationSeconds = durationSeconds; }
    public String getDetails() { return details; }
    public void setDetails(String details) { this.details = details; }
}
