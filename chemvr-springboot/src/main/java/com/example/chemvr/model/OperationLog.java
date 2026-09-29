package com.example.chemvr.model;

import jakarta.persistence.*;
import java.time.LocalDateTime;

@Entity
public class OperationLog {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @ManyToOne
    private ExperimentSession experimentSession;

    private String operation;
    private LocalDateTime timestamp;

    public OperationLog() {
    }

    public OperationLog(ExperimentSession experimentSession, String operation) {
        this.experimentSession = experimentSession;
        this.operation = operation;
        this.timestamp = LocalDateTime.now();
    }

    public Long getId() {
        return id;
    }

    public void setId(Long id) {
        this.id = id;
    }

    public ExperimentSession getExperimentSession() {
        return experimentSession;
    }

    public void setExperimentSession(ExperimentSession experimentSession) {
        this.experimentSession = experimentSession;
    }

    public String getOperation() {
        return operation;
    }

    public void setOperation(String operation) {
        this.operation = operation;
    }

    public LocalDateTime getTimestamp() {
        return timestamp;
    }

    public void setTimestamp(LocalDateTime timestamp) {
        this.timestamp = timestamp;
    }
}
