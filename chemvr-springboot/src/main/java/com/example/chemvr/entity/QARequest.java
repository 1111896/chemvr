package com.example.chemvr.entity;

import jakarta.validation.constraints.Size;

public class QARequest {
    @Size(max = 64) private String studentId;
    @Size(max = 64) private String experimentId;
    @Size(max = 64) private String runId;
    @Size(max = 500) private String question;
    @Size(max = 1000) private String context;
    @Size(max = 64) private String source;

    public QARequest() {}

    public QARequest(String studentId, String question, String context) {
        this.studentId = studentId;
        this.question = question;
        this.context = context;
    }

    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
    public String getQuestion() { return question; }
    public void setQuestion(String question) { this.question = question; }
    public String getContext() { return context; }
    public void setContext(String context) { this.context = context; }
    public String getSource() { return source; }
    public void setSource(String source) { this.source = source; }
}
