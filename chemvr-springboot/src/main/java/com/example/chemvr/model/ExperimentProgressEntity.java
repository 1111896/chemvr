package com.example.chemvr.model;

import jakarta.persistence.*;
import java.time.LocalDateTime;

@Entity
@Table(name = "experiment_progress")
public class ExperimentProgressEntity {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String studentId;
    private String experimentId;
    private String runId;
    private String experimentName;
    private String focusedObject;
    private String operation;
    private String reaction;
    private String equation;
    private String chartProfile;
    private float temperature;
    private float ph;
    private float gasFlow;
    private float precipitateAmount;
    private float reactionProgress;
    private int currentStep;
    private int totalSteps;
    private float progress;
    private float score;
    private String status;

    @Column(nullable = false)
    private LocalDateTime updatedAt;

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
    public String getExperimentName() { return experimentName; }
    public void setExperimentName(String experimentName) { this.experimentName = experimentName; }
    public String getFocusedObject() { return focusedObject; }
    public void setFocusedObject(String focusedObject) { this.focusedObject = focusedObject; }
    public String getOperation() { return operation; }
    public void setOperation(String operation) { this.operation = operation; }
    public String getReaction() { return reaction; }
    public void setReaction(String reaction) { this.reaction = reaction; }
    public String getEquation() { return equation; }
    public void setEquation(String equation) { this.equation = equation; }
    public String getChartProfile() { return chartProfile; }
    public void setChartProfile(String chartProfile) { this.chartProfile = chartProfile; }
    public float getTemperature() { return temperature; }
    public void setTemperature(float temperature) { this.temperature = temperature; }
    public float getPh() { return ph; }
    public void setPh(float ph) { this.ph = ph; }
    public float getGasFlow() { return gasFlow; }
    public void setGasFlow(float gasFlow) { this.gasFlow = gasFlow; }
    public float getPrecipitateAmount() { return precipitateAmount; }
    public void setPrecipitateAmount(float precipitateAmount) { this.precipitateAmount = precipitateAmount; }
    public float getReactionProgress() { return reactionProgress; }
    public void setReactionProgress(float reactionProgress) { this.reactionProgress = reactionProgress; }
    public int getCurrentStep() { return currentStep; }
    public void setCurrentStep(int currentStep) { this.currentStep = currentStep; }
    public int getTotalSteps() { return totalSteps; }
    public void setTotalSteps(int totalSteps) { this.totalSteps = totalSteps; }
    public float getProgress() { return progress; }
    public void setProgress(float progress) { this.progress = progress; }
    public float getScore() { return score; }
    public void setScore(float score) { this.score = score; }
    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }
    public LocalDateTime getUpdatedAt() { return updatedAt; }
    public void setUpdatedAt(LocalDateTime updatedAt) { this.updatedAt = updatedAt; }
}
