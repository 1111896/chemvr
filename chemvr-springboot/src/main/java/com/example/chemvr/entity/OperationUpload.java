package com.example.chemvr.entity;

import jakarta.validation.constraints.DecimalMax;
import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.Size;

public class OperationUpload {
    @Size(max = 64) private String studentId;
    @Size(max = 64) private String experimentId;
    @Size(max = 64) private String runId;
    @Size(max = 300) private String operation;
    @Size(max = 64) private String operationType;
    @Size(max = 64) private String liquidA;
    @Size(max = 64) private String liquidB;
    @DecimalMin("-50.0") @DecimalMax("500.0") private float temperature;
    @DecimalMin("0.0") @DecimalMax("10000.0") private float volume;
    private Boolean studentProceeded;

    public OperationUpload() {}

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
    public Boolean getStudentProceeded() { return studentProceeded; }
    public void setStudentProceeded(Boolean studentProceeded) { this.studentProceeded = studentProceeded; }
}
