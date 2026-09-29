package com.example.chemvr.model;

import jakarta.persistence.*;
import java.time.LocalDateTime;

@Entity
@Table(name = "qa_logs")
public class QALogEntity {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String studentId;
    private String experimentId;
    private String runId;

    @Lob
    private String question;

    @Lob
    private String answer;

    @Lob
    private String context;

    private boolean accurate;
    private String source;
    private LocalDateTime askedAt;

    public QALogEntity() {
        this.askedAt = LocalDateTime.now();
    }

    public QALogEntity(String studentId, String experimentId, String question, String answer,
                       String context, boolean accurate, String source) {
        this(studentId, experimentId, question, answer, context, accurate, source, null);
    }

    public QALogEntity(String studentId, String experimentId, String question, String answer,
                       String context, boolean accurate, String source, String runId) {
        this();
        this.studentId = studentId;
        this.experimentId = experimentId;
        this.runId = runId;
        this.question = question;
        this.answer = answer;
        this.context = context;
        this.accurate = accurate;
        this.source = source;
    }

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
    public String getQuestion() { return question; }
    public void setQuestion(String question) { this.question = question; }
    public String getAnswer() { return answer; }
    public void setAnswer(String answer) { this.answer = answer; }
    public String getContext() { return context; }
    public void setContext(String context) { this.context = context; }
    public boolean isAccurate() { return accurate; }
    public void setAccurate(boolean accurate) { this.accurate = accurate; }
    public String getSource() { return source; }
    public void setSource(String source) { this.source = source; }
    public LocalDateTime getAskedAt() { return askedAt; }
    public void setAskedAt(LocalDateTime askedAt) { this.askedAt = askedAt; }
}
