package com.example.chemvr.entity;

import jakarta.validation.constraints.DecimalMax;
import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.Size;

public class ProgressUpdate {
    @Size(max = 64) private String studentId;
    @Size(max = 64) private String experimentId;
    @Size(max = 64) private String runId;
    @Min(0) @Max(1000) private int currentStep;
    @Min(0) @Max(1000) private int totalSteps;
    @DecimalMin("0.0") @DecimalMax("100.0") private float progress;
    @DecimalMin("0.0") @DecimalMax("1000.0") private float score;
    @Size(max = 64) private String status;
    @Size(max = 128) private String experimentName;
    @Size(max = 128) private String focusedObject;
    @Size(max = 300) private String operation;
    @Size(max = 300) private String reaction;
    @Size(max = 300) private String equation;
    @Size(max = 500) private String chartProfile;
    @DecimalMin("-50.0") @DecimalMax("500.0") private float temperature;
    @DecimalMin("0.0") @DecimalMax("14.0") private float ph;
    @DecimalMin("0.0") @DecimalMax("1000.0") private float gasFlow;
    @DecimalMin("0.0") @DecimalMax("1000.0") private float precipitateAmount;
    @DecimalMin("0.0") @DecimalMax("100.0") private float reactionProgress;

    public String getStudentId() { return studentId; }
    public void setStudentId(String studentId) { this.studentId = studentId; }
    public String getExperimentId() { return experimentId; }
    public void setExperimentId(String experimentId) { this.experimentId = experimentId; }
    public String getRunId() { return runId; }
    public void setRunId(String runId) { this.runId = runId; }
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
}
