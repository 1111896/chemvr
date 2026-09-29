package com.example.chemvr.model;

import jakarta.persistence.*;
import java.time.LocalDateTime;

@Entity
@Table(name = "experiment_logs")
public class ExperimentLogEntity {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String studentId;
    private String experimentId;
    private String runId;
    private String operation;
    private String operationType;
    private String liquidA;
    private String liquidB;
    private float temperature;
    private float volume;

    @Column(nullable = false)
    private LocalDateTime timestamp;

    private boolean isDanger;
    private String dangerType;
    private int dangerLevel;
    private String feedback;
    private int scoreChange;
    private Boolean studentProceeded;

    public ExperimentLogEntity() {}

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
    public String getOperation() { return operation; }
    public void setOperation(String operation) { this.operation = operation; }
    public String getOperationType() { return operationType; }
    public void setOperationType(String operationType) { this.operationType = operationType; }
    public String getLiquidA() { return liquidA; }
    public void setLiquidA(String liquidA) { this.liquidA = liquidA; }
    public String getLiquidB() { return liquidB; }
    public void setLiquidB(String liquidB) { this.liquidB = liquidB; }
    public float getTemperature() { return temperature; }
    public void setTemperature(float temperature) { this.temperature = temperature; }
    public float getVolume() { return volume; }
    public void setVolume(float volume) { this.volume = volume; }
    public LocalDateTime getTimestamp() { return timestamp; }
    public void setTimestamp(LocalDateTime timestamp) { this.timestamp = timestamp; }
    public boolean isDanger() { return isDanger; }
    public void setDanger(boolean danger) { isDanger = danger; }
    public String getDangerType() { return dangerType; }
    public void setDangerType(String dangerType) { this.dangerType = dangerType; }
    public int getDangerLevel() { return dangerLevel; }
    public void setDangerLevel(int dangerLevel) { this.dangerLevel = dangerLevel; }
    public String getFeedback() { return feedback; }
    public void setFeedback(String feedback) { this.feedback = feedback; }
    public int getScoreChange() { return scoreChange; }
    public void setScoreChange(int scoreChange) { this.scoreChange = scoreChange; }
    public Boolean getStudentProceeded() { return studentProceeded; }
    public void setStudentProceeded(Boolean studentProceeded) { this.studentProceeded = studentProceeded; }
}
