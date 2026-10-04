package com.example.chemvr.service;

import com.example.chemvr.entity.ScoreSubmission;
import com.example.chemvr.exception.BadRequestException;
import com.example.chemvr.exception.ResourceNotFoundException;
import com.example.chemvr.model.*;
import com.example.chemvr.repository.*;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.cache.annotation.CacheEvict;
import org.springframework.cache.annotation.Cacheable;
import org.springframework.stereotype.Service;

import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

@Service
public class ChemVRService {

    @Autowired
    private ExperimentRepository experimentRepository;

    @Autowired
    private StudentRepository studentRepository;

    @Autowired
    private ExperimentSessionRepository experimentSessionRepository;

    @Autowired
    private OperationLogRepository operationLogRepository;

    @Autowired
    private DangerousOperationRepository dangerousOperationRepository;

    @Autowired
    private ScoreRecordRepository scoreRecordRepository;

    @CacheEvict(cacheNames = {"experiments", "experimentList"}, allEntries = true)
    public Experiment createExperiment(String name, String description) {
        Experiment experiment = new Experiment(name, description);
        return experimentRepository.save(experiment);
    }

    @CacheEvict(cacheNames = {"experiments", "experimentList"}, allEntries = true)
    public Experiment createExperiment(String name, String description, String category, int difficulty, int estimatedMinutes, int totalSteps) {
        Experiment experiment = new Experiment(name, description, category, difficulty, estimatedMinutes, totalSteps);
        return experimentRepository.save(experiment);
    }

    @CacheEvict(cacheNames = "students", allEntries = true)
    public Student createStudent(String name) {
        Student student = new Student(name);
        return studentRepository.save(student);
    }

    @CacheEvict(cacheNames = "students", allEntries = true)
    public Student createStudent(String name, String className, String studentNumber) {
        Student student = new Student(name, className, studentNumber);
        return studentRepository.save(student);
    }

    public ExperimentSession startExperimentSession(Long studentId, Long experimentId) {
        Student student = studentRepository.findById(studentId).orElseThrow(() -> new ResourceNotFoundException("学生不存在"));
        Experiment experiment = experimentRepository.findById(experimentId).orElseThrow(() -> new ResourceNotFoundException("实验不存在"));
        ExperimentSession session = new ExperimentSession(student, experiment);
        return experimentSessionRepository.save(session);
    }

    public OperationLog logOperation(Long sessionId, String operation) {
        ExperimentSession session = experimentSessionRepository.findById(sessionId).orElseThrow(() -> new ResourceNotFoundException("实验会话不存在"));
        OperationLog log = new OperationLog(session, operation);
        return operationLogRepository.save(log);
    }

    public DangerousOperation logDangerousOperation(Long sessionId, String operation, String description) {
        ExperimentSession session = experimentSessionRepository.findById(sessionId).orElseThrow(() -> new ResourceNotFoundException("实验会话不存在"));
        DangerousOperation dangerousOperation = new DangerousOperation(session, operation, description);
        return dangerousOperationRepository.save(dangerousOperation);
    }

    public ScoreRecord submitScore(ScoreSubmission submission) {
        if (submission == null) {
            throw new BadRequestException("成绩信息不能为空");
        }
        if (submission.getStudentId() == null || submission.getStudentId().isBlank()) {
            throw new BadRequestException("学生ID不能为空");
        }
        if (submission.getExperimentId() == null || submission.getExperimentId().isBlank()) {
            throw new BadRequestException("实验ID不能为空");
        }
        if (submission.getMaxScore() <= 0) {
            throw new BadRequestException("满分必须大于0");
        }
        if (submission.getScore() < 0 || submission.getScore() > submission.getMaxScore()) {
            throw new BadRequestException("成绩必须在0到满分之间");
        }

        ScoreRecord record = new ScoreRecord();
        record.setStudentId(submission.getStudentId());
        record.setExperimentId(submission.getExperimentId());
        record.setRunId(submission.getRunId() == null || submission.getRunId().isBlank()
                ? null : submission.getRunId().trim());
        record.setScore(submission.getScore());
        record.setMaxScore(submission.getMaxScore());
        record.setCompletedSteps(submission.getCompletedSteps());
        record.setTotalSteps(submission.getTotalSteps());
        record.setDangerCount(submission.getDangerCount());
        record.setDurationSeconds(submission.getDurationSeconds());
        record.setDetails(submission.getDetails());
        record.setSubmittedAt(LocalDateTime.now());
        return scoreRecordRepository.save(record);
    }

    public ExperimentSession updateSessionProgress(Long sessionId, int currentStep, int score, int dangerCount) {
        ExperimentSession session = experimentSessionRepository.findById(sessionId).orElseThrow(() -> new ResourceNotFoundException("实验会话不存在"));
        session.setCurrentStep(currentStep);
        session.setScore(score);
        session.setDangerCount(dangerCount);
        return experimentSessionRepository.save(session);
    }

    public ExperimentSession endSession(Long sessionId) {
        ExperimentSession session = experimentSessionRepository.findById(sessionId).orElseThrow(() -> new ResourceNotFoundException("实验会话不存在"));
        session.setEndTime(LocalDateTime.now());
        session.setStatus("COMPLETED");
        return experimentSessionRepository.save(session);
    }

    @Cacheable(cacheNames = "experiments")
    public List<Experiment> getAllExperiments() {
        return experimentRepository.findAll();
    }

    @Cacheable(cacheNames = "students")
    public List<Student> getAllStudents() {
        return studentRepository.findAll();
    }

    public List<ExperimentSession> getSessionsByStudent(Long studentId) {
        Student student = studentRepository.findById(studentId).orElseThrow(() -> new ResourceNotFoundException("学生不存在"));
        return experimentSessionRepository.findAll().stream().filter(s -> s.getStudent().equals(student)).toList();
    }

    public List<ScoreRecord> getScoresByStudent(String studentId) {
        return scoreRecordRepository.findByStudentIdOrderBySubmittedAtDesc(studentId);
    }

    public List<ScoreRecord> getScoresByExperiment(String experimentId) {
        return scoreRecordRepository.findByExperimentIdOrderBySubmittedAtDesc(experimentId);
    }

    public List<ScoreRecord> getScoresByStudentAndExperimentAndRunId(
            String studentId, String experimentId, String runId) {
        if (runId == null || runId.isBlank()) return List.of();
        return scoreRecordRepository.findByStudentIdAndExperimentIdAndRunIdOrderBySubmittedAtDesc(
                studentId, experimentId, runId.trim());
    }

    public List<ScoreRecord> getAllScores() {
        return scoreRecordRepository.findAll();
    }

    public List<ExperimentSession> getActiveSessions() {
        return experimentSessionRepository.findAll().stream()
            .filter(s -> "IN_PROGRESS".equals(s.getStatus()))
            .toList();
    }

    @Cacheable(cacheNames = "experimentList")
    public List<Map<String, Object>> getExperimentList() {
        List<Map<String, Object>> experiments = new ArrayList<>();
        
        experiments.add(createExperimentEntry("exp_acid_dilution", "浓硫酸稀释实验", "酸碱安全操作", 
            "学习浓硫酸的正确稀释方法，理解酸入水的安全原理", 3, 30, 7,
            new String[]{"检查器材", "取蒸馏水", "稀释浓硫酸", "搅拌散热", "加入氢氧化钠", "滴加酚酞", "记录结果"}));
        
        experiments.add(createExperimentEntry("exp_neutralization", "酸碱中和反应", "中和反应", 
            "观察酸碱中和反应现象，掌握指示剂的使用方法", 2, 25, 5,
            new String[]{"取稀盐酸", "加入氢氧化钠", "搅拌反应", "滴加酚酞检验", "记录现象"}));
        
        experiments.add(createExperimentEntry("exp_precipitation", "沉淀反应实验", "沉淀反应", 
            "学习常见沉淀反应，掌握沉淀的鉴别方法", 2, 20, 4,
            new String[]{"取硫酸铜溶液", "加入氢氧化钠", "观察蓝色沉淀", "加稀硝酸检验"}));
        
        experiments.add(createExperimentEntry("exp_gas_generation", "气体生成实验", "气体制备", 
            "学习实验室制取二氧化碳的方法，掌握气体验纯操作", 2, 25, 5,
            new String[]{"组装装置", "加入碳酸钠", "滴加盐酸", "收集气体", "验纯"}));
        
        experiments.add(createExperimentEntry("exp_catalyst_decomposition", "催化分解实验", "催化反应", 
            "观察二氧化锰催化过氧化氢分解，理解催化剂概念", 2, 20, 4,
            new String[]{"取过氧化氢溶液", "加入二氧化锰", "观察气泡产生", "检验氧气"}));
        
        experiments.add(createExperimentEntry("exp_chlorine_preparation", "氯气制备实验（高危）", "有毒气体", 
            "学习氯气的实验室制备方法，掌握通风橱操作规范", 3, 35, 6,
            new String[]{"检查通风橱", "加入二氧化锰", "滴加浓盐酸", "加热反应", "收集氯气", "尾气处理"}));
        
        experiments.add(createExperimentEntry("exp_sodium_water", "钠与水反应实验（高危）", "活泼金属", 
            "观察金属钠与水的剧烈反应，理解活泼金属性质", 3, 20, 4,
            new String[]{"取金属钠", "切割钠块", "投入水中", "观察反应现象"}));
        
        experiments.add(createExperimentEntry("exp_flame_test", "焰色反应实验", "金属检验", 
            "学习焰色反应操作，识别常见金属元素的焰色", 1, 15, 4,
            new String[]{"清洗铂丝", "蘸取钠盐", "观察黄色火焰", "蘸取钾盐观察"}));
        
        return experiments;
    }

    private Map<String, Object> createExperimentEntry(String id, String name, String category,
        String description, int difficulty, int minutes, int steps, String[] stepNames) {
        Map<String, Object> exp = new LinkedHashMap<>();
        exp.put("id", id);
        exp.put("name", name);
        exp.put("category", category);
        exp.put("description", description);
        exp.put("difficulty", difficulty);
        exp.put("estimatedMinutes", minutes);
        exp.put("totalSteps", steps);
        exp.put("stepNames", stepNames);
        exp.put("dangerLevel", difficulty >= 3 ? "高危" : difficulty >= 2 ? "中等" : "低风险");
        return exp;
    }

    public Map<String, Object> getExperimentHints(String experimentId) {
        Map<String, Object> hints = new LinkedHashMap<>();
        hints.put("experimentId", experimentId);

        List<Map<String, String>> hintList = new ArrayList<>();
        
        switch (experimentId) {
            case "exp_acid_dilution":
                hintList.add(createHint("安全第一", "稀释浓硫酸时，必须将酸沿容器壁缓慢倒入水中，切勿反向操作！"));
                hintList.add(createHint("搅拌技巧", "使用玻璃棒沿同一方向缓慢搅拌，帮助热量散开"));
                hintList.add(createHint("温度观察", "稀释过程会放出大量热，注意观察温度变化"));
                hintList.add(createHint("指示剂使用", "酚酞在碱性溶液中变红，中性或酸性中无色"));
                break;
            case "exp_neutralization":
                hintList.add(createHint("反应本质", "中和反应的本质是H⁺和OH⁻结合生成H₂O"));
                hintList.add(createHint("操作要点", "碱液中加酚酞变红后，逐滴加入酸直到红色消失"));
                hintList.add(createHint("安全提示", "酸碱混合会放热，应缓慢加入避免飞溅"));
                break;
            case "exp_precipitation":
                hintList.add(createHint("蓝色沉淀", "CuSO₄ + 2NaOH → Cu(OH)₂↓(蓝色) + Na₂SO₄"));
                hintList.add(createHint("检验方法", "加稀硝酸：沉淀不消失为BaSO₄或AgCl，消失为碳酸盐"));
                hintList.add(createHint("观察要点", "注意沉淀的颜色、状态和溶解性"));
                break;
            case "exp_gas_generation":
                hintList.add(createHint("反应原理", "Na₂CO₃ + 2HCl → 2NaCl + H₂O + CO₂↑"));
                hintList.add(createHint("收集方法", "向上排空气法收集CO₂（密度比空气大）"));
                hintList.add(createHint("验满方法", "燃着的木条放在瓶口，熄灭则满"));
                break;
            case "exp_catalyst_decomposition":
                hintList.add(createHint("催化剂概念", "MnO₂加速H₂O₂分解，但本身质量和化学性质不变"));
                hintList.add(createHint("检验O₂", "带火星的木条伸入，复燃则为O₂"));
                hintList.add(createHint("对比实验", "不加MnO₂时H₂O₂分解很慢，加入后迅速产生大量气泡"));
                break;
            case "exp_chlorine_preparation":
            case "exp_chlorine_prep": // 旧 ID 别名，兼容历史数据
                hintList.add(createHint("⚠高危警告", "氯气有毒！必须在通风橱中操作"));
                hintList.add(createHint("反应原理", "MnO₂ + 4HCl(浓) →(加热) MnCl₂ + Cl₂↑ + 2H₂O"));
                hintList.add(createHint("尾气处理", "用NaOH溶液吸收：Cl₂ + 2NaOH = NaCl + NaClO + H₂O"));
                hintList.add(createHint("收集方法", "向上排空气法（Cl₂密度比空气大）"));
                break;
            case "exp_sodium_water":
                hintList.add(createHint("⚠高危警告", "金属钠与水反应剧烈，可能燃烧爆炸！"));
                hintList.add(createHint("反应现象", "钠浮在水面→熔成银白色小球→四处游动→发出嘶嘶声→可能燃烧"));
                hintList.add(createHint("反应原理", "2Na + 2H₂O → 2NaOH + H₂↑"));
                hintList.add(createHint("安全操作", "取用钠用镊子，切取绿豆大小，剩余放回煤油中"));
                break;
            case "exp_flame_test":
                hintList.add(createHint("操作步骤", "铂丝蘸稀盐酸→在火焰上灼烧至无色→蘸取待测物→观察焰色"));
                hintList.add(createHint("钠的焰色", "钠的焰色为黄色（最常见干扰）"));
                hintList.add(createHint("钾的焰色", "钾的焰色为紫色，需透过蓝色钴玻璃观察（滤去钠的黄光）"));
                break;
            default:
                hintList.add(createHint("通用提示", "操作前请仔细阅读实验步骤和安全注意事项"));
                break;
        }
        
        hints.put("hints", hintList);
        hints.put("totalHints", hintList.size());
        return hints;
    }

    private Map<String, String> createHint(String title, String content) {
        Map<String, String> hint = new LinkedHashMap<>();
        hint.put("title", title);
        hint.put("content", content);
        return hint;
    }
}
