package com.example.chemvr.controller;

import com.example.chemvr.entity.ScoreSubmission;
import com.example.chemvr.model.*;
import com.example.chemvr.service.ChemVRService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;

@RestController
@RequestMapping("/api")
@CrossOrigin(origins = "*")
public class ChemVRController {

    @Autowired
    private ChemVRService chemVRService;

    @PostMapping("/experiments")
    public Experiment createExperiment(@RequestBody Experiment experiment) {
        return chemVRService.createExperiment(experiment.getName(), experiment.getDescription());
    }

    @PostMapping("/experiments/full")
    public Experiment createExperimentFull(@RequestBody Map<String, Object> body) {
        String name = (String) body.getOrDefault("name", "");
        String description = (String) body.getOrDefault("description", "");
        String category = (String) body.getOrDefault("category", "化学实验");
        int difficulty = (int) body.getOrDefault("difficulty", 1);
        int estimatedMinutes = (int) body.getOrDefault("estimatedMinutes", 30);
        int totalSteps = (int) body.getOrDefault("totalSteps", 5);
        return chemVRService.createExperiment(name, description, category, difficulty, estimatedMinutes, totalSteps);
    }

    @PostMapping("/students")
    public Student createStudent(@RequestBody Student student) {
        return chemVRService.createStudent(student.getName());
    }

    @PostMapping("/students/full")
    public Student createStudentFull(@RequestBody Map<String, Object> body) {
        String name = (String) body.getOrDefault("name", "");
        String className = (String) body.getOrDefault("className", "");
        String studentNumber = (String) body.getOrDefault("studentNumber", "");
        return chemVRService.createStudent(name, className, studentNumber);
    }

    @PostMapping("/sessions/start")
    public ExperimentSession startExperimentSession(@RequestParam Long studentId, @RequestParam Long experimentId) {
        return chemVRService.startExperimentSession(studentId, experimentId);
    }

    @PostMapping("/sessions/{sessionId}/log")
    public OperationLog logOperation(@PathVariable Long sessionId, @RequestBody String operation) {
        return chemVRService.logOperation(sessionId, operation);
    }

    @PostMapping("/sessions/{sessionId}/dangerous-operation")
    public DangerousOperation logDangerousOperation(@PathVariable Long sessionId, @RequestBody DangerousOperation operation) {
        return chemVRService.logDangerousOperation(sessionId, operation.getOperation(), operation.getDescription());
    }

    @PostMapping("/sessions/{sessionId}/progress")
    public ResponseEntity<ExperimentSession> updateSessionProgress(
            @PathVariable Long sessionId,
            @RequestBody Map<String, Integer> body) {
        int currentStep = body.getOrDefault("currentStep", 0);
        int score = body.getOrDefault("score", 0);
        int dangerCount = body.getOrDefault("dangerCount", 0);
        return ResponseEntity.ok(chemVRService.updateSessionProgress(sessionId, currentStep, score, dangerCount));
    }

    @PostMapping("/sessions/{sessionId}/end")
    public ResponseEntity<ExperimentSession> endSession(@PathVariable Long sessionId) {
        return ResponseEntity.ok(chemVRService.endSession(sessionId));
    }

    @GetMapping("/experiments")
    public List<Experiment> getAllExperiments() {
        return chemVRService.getAllExperiments();
    }

    @GetMapping("/students")
    public List<Student> getAllStudents() {
        return chemVRService.getAllStudents();
    }

    @GetMapping("/students/{studentId}/sessions")
    public List<ExperimentSession> getSessionsByStudent(@PathVariable Long studentId) {
        return chemVRService.getSessionsByStudent(studentId);
    }

    @GetMapping("/sessions/active")
    public List<ExperimentSession> getActiveSessions() {
        return chemVRService.getActiveSessions();
    }
}
