package com.example.chemvr.entity;

import java.util.Date;

public class ExperimentLog {
    private String studentId;
    private String experimentId;
    private String operation;
    private Date timestamp;
    private boolean isDanger;
    private String dangerType;
    private String feedback;

    public ExperimentLog() {}

    public ExperimentLog(String studentId, String experimentId, String operation, Date timestamp, boolean isDanger, String dangerType, String feedback) {
        this.studentId = studentId;
        this.experimentId = experimentId;
        this.operation = operation;
        this.timestamp = timestamp;
        this.isDanger = isDanger;
        this.dangerType = dangerType;
        this.feedback = feedback;
    }

    // Getters and Setters...
    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getOperation() { return operation; }
    public void setOperation(String operation) { this.operation = operation; }
    public Date getTimestamp() { return timestamp; }
    public void setTimestamp(Date timestamp) { this.timestamp = timestamp; }
    public boolean isDanger() { return isDanger; }
    public void setDanger(boolean isDanger) { this.isDanger = isDanger; }
    public String getDangerType() { return dangerType; }
    public void setDangerType(String dangerType) { this.dangerType = dangerType; }
    public String getFeedback() { return feedback; }
    public void setFeedback(String feedback) { this.feedback = feedback; }
}