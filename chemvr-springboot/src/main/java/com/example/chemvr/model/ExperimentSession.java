package com.example.chemvr.model;

import jakarta.persistence.*;
import java.time.LocalDateTime;

@Entity
public class ExperimentSession {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @ManyToOne
    private Student student;

    @ManyToOne
    private Experiment experiment;

    private LocalDateTime startTime;
    private LocalDateTime endTime;
    private int currentStep;
    private int score;
    private int dangerCount;
    private String status;

    public ExperimentSession() {
        this.status = "IN_PROGRESS";
        this.currentStep = 0;
        this.score = 0;
        this.dangerCount = 0;
    }

    public ExperimentSession(Student student, Experiment experiment) {
        this.student = student;
        this.experiment = experiment;
        this.startTime = LocalDateTime.now();
        this.status = "IN_PROGRESS";
        this.currentStep = 0;
        this.score = 0;
        this.dangerCount = 0;
    }

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }
    public Student getStudent() { return student; }
    public void setStudent(Student student) { this.student = student; }
    public Experiment getExperiment() { return experiment; }
    public void setExperiment(Experiment experiment) { this.experiment = experiment; }
    public LocalDateTime getStartTime() { return startTime; }
    public void setStartTime(LocalDateTime startTime) { this.startTime = startTime; }
    public LocalDateTime getEndTime() { return endTime; }
    public void setEndTime(LocalDateTime endTime) { this.endTime = endTime; }
    public int getCurrentStep() { return currentStep; }
    public void setCurrentStep(int currentStep) { this.currentStep = currentStep; }
    public int getScore() { return score; }
    public void setScore(int score) { this.score = score; }
    public int getDangerCount() { return dangerCount; }
    public void setDangerCount(int dangerCount) { this.dangerCount = dangerCount; }
    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }
}
