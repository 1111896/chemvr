package com.example.chemvr.entity;

public class ScoreSubmission {
    private String studentId;
    private String experimentId;
    private String runId;
    private int score;
    private int maxScore;
    private int completedSteps;
    private int totalSteps;
    private int dangerCount;
    private long durationSeconds;
    private String details;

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
