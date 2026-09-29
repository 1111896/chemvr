package com.example.chemvr.entity;

public class DangerOperation {
    private String dangerType;
    private String description;
    private int level;

    public DangerOperation() {}

    public DangerOperation(String dangerType, String description, int level) {
        this.dangerType = dangerType;
        this.description = description;
        this.level = level;
    }

    public String getDangerType() { return dangerType; }
    public void setDangerType(String dangerType) { this.dangerType = dangerType; }
    public String getDescription() { return description; }
    public void setDescription(String description) { this.description = description; }
    public int getLevel() { return level; }
    public void setLevel(int level) { this.level = level; }
}