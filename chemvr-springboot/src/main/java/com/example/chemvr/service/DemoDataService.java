package com.example.chemvr.service;

import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.model.QALogEntity;
import com.example.chemvr.model.ScoreRecord;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import com.example.chemvr.repository.QALogRepository;
import com.example.chemvr.repository.ScoreRecordRepository;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Random;

/**
 * 面向项目答辩和功能演示的数据填充服务。
 * 仅操作运行时可观测数据表，不影响实验课程和学生档案主数据。
 */
@Service
public class DemoDataService {
    private final ExperimentLogEntityRepository logRepository;
    private final ScoreRecordRepository scoreRepository;
    private final QALogRepository qaLogRepository;

    private static final String[] STUDENTS = {"2024001", "2024002", "2024003"};
    private static final String[] EXPERIMENTS = {"exp_acid_dilution", "exp_neutralization", "exp_precipitation", "exp_gas_generation"};

    public DemoDataService(ExperimentLogEntityRepository logRepository,
                           ScoreRecordRepository scoreRepository,
                           QALogRepository qaLogRepository) {
        this.logRepository = logRepository;
        this.scoreRepository = scoreRepository;
        this.qaLogRepository = qaLogRepository;
    }

    @Transactional
    public Map<String, Object> seedDemoData(int days, boolean clear) {
        int safeDays = Math.max(2, Math.min(days, 30));
        if (clear) {
            logRepository.deleteAll();
            scoreRepository.deleteAll();
            qaLogRepository.deleteAll();
        }

        Random random = new Random(20260816L);
        int logCount = 0;
        int dangerCount = 0;
        int scoreCount = 0;
        int qaCount = 0;

        LocalDate today = LocalDate.now();
        for (int dayOffset = safeDays - 1; dayOffset >= 0; dayOffset--) {
            LocalDate date = today.minusDays(dayOffset);
            for (String studentId : STUDENTS) {
                int dailyLogs = 2 + random.nextInt(4);
                for (int i = 0; i < dailyLogs; i++) {
                    ExperimentLogEntity log = new ExperimentLogEntity();
                    log.setStudentId(studentId);
                    log.setExperimentId(EXPERIMENTS[random.nextInt(EXPERIMENTS.length)]);
                    log.setTimestamp(LocalDateTime.of(date, LocalTime.of(8 + random.nextInt(10), random.nextInt(60))));

                    boolean isDanger = random.nextDouble() < 0.20;
                    if (isDanger) {
                        String dangerType = pickDangerType(random);
                        int level = dangerLevel(dangerType);
                        log.setOperation("危险操作：" + dangerType);
                        log.setOperationType("DANGER");
                        log.setDanger(true);
                        log.setDangerType(dangerType);
                        log.setDangerLevel(level);
                        log.setFeedback("AI已识别危险并暂停操作：" + dangerType);
                        log.setScoreChange(level == 3 ? -30 : level == 2 ? -15 : -5);
                        log.setStudentProceeded(random.nextBoolean());
                        dangerCount++;
                    } else {
                        log.setOperation(pickSafeOperation(random));
                        log.setOperationType(pickOperationType(random));
                        log.setDanger(false);
                        log.setDangerType("");
                        log.setDangerLevel(0);
                        log.setFeedback("");
                        log.setScoreChange(random.nextInt(3) * 5);
                        log.setStudentProceeded(null);
                    }

                    log.setLiquidA(pickReagent(random));
                    log.setLiquidB(random.nextBoolean() ? pickReagent(random) : "");
                    log.setTemperature(20f + random.nextInt(40));
                    log.setVolume(20f + random.nextInt(80));
                    logRepository.save(log);
                    logCount++;
                }

                if (random.nextDouble() < 0.75) {
                    ScoreRecord score = new ScoreRecord();
                    score.setStudentId(studentId);
                    score.setExperimentId(EXPERIMENTS[random.nextInt(EXPERIMENTS.length)]);
                    score.setScore(62 + random.nextInt(36));
                    score.setMaxScore(100);
                    score.setCompletedSteps(3 + random.nextInt(5));
                    score.setTotalSteps(5);
                    score.setDangerCount(random.nextInt(3));
                    score.setDurationSeconds(300 + random.nextInt(900));
                    score.setDetails("mode=Guided,hintsUsed=" + random.nextInt(4));
                    score.setSubmittedAt(LocalDateTime.of(date, LocalTime.of(15 + random.nextInt(5), random.nextInt(60))));
                    scoreRepository.save(score);
                    scoreCount++;
                }
            }
        }

        qaCount = seedQaLogs(random);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("status", "OK");
        result.put("days", safeDays);
        result.put("cleared", clear);
        result.put("operationLogs", logCount);
        result.put("dangerLogs", dangerCount);
        result.put("scoreRecords", scoreCount);
        result.put("qaLogs", qaCount);
        return result;
    }

    private int seedQaLogs(Random random) {
        String[] questions = {
            "浓硫酸稀释时应该注意什么",
            "为什么要把浓硫酸倒入水中",
            "酚酞遇碱会变什么颜色",
            "中和反应的本质是什么",
            "如何检验二氧化碳是否集满",
            "沉淀反应中怎样判断沉淀是否生成",
            "催化剂在反应中的作用是什么",
            "加热试管时为什么管口不能对人",
            "实验废液应该如何正确处理",
            "金属钠为什么要保存在煤油中"
        };
        String[] answers = {
            "应将浓硫酸沿烧杯壁缓慢倒入水中，并不断搅拌散热。",
            "浓硫酸稀释会大量放热，酸入水可避免局部过热导致飞溅。",
            "酚酞遇碱性溶液变红，中性或酸性溶液中保持无色。",
            "中和反应的本质是氢离子与氢氧根离子结合生成水。",
            "将燃着的木条放在集气瓶口，木条熄灭说明二氧化碳已集满。",
            "可根据是否生成不溶于稀硝酸的沉淀来判断。",
            "催化剂能改变反应速率，但本身质量和化学性质在反应前后不变。",
            "防止加热时液体喷溅伤及他人。",
            "实验废液应分类倒入指定废液缸，由专人集中处理。",
            "金属钠化学性质非常活泼，保存在煤油中可隔绝空气和水。"
        };

        LocalDate today = LocalDate.now();
        int count = 0;
        for (int i = 0; i < questions.length; i++) {
            QALogEntity qa = new QALogEntity();
            qa.setStudentId(STUDENTS[i % STUDENTS.length]);
            qa.setExperimentId(EXPERIMENTS[i % EXPERIMENTS.length]);
            qa.setQuestion(questions[i]);
            qa.setAnswer(answers[i]);
            qa.setContext("VR实验现场提问");
            qa.setAccurate(true);
            qa.setSource("text");
            qa.setAskedAt(LocalDateTime.of(today.minusDays(i % 7), LocalTime.of(9 + (i % 7), 10 + (i * 7) % 50)));
            qaLogRepository.save(qa);
            count++;
        }
        return count;
    }

    private String pickSafeOperation(Random random) {
        String[] ops = {"检查实验器材", "取用蒸馏水", "将浓硫酸沿烧杯壁缓慢倒入水中并搅拌", "用玻璃棒搅拌散热", "加入氢氧化钠溶液", "观察并记录实验现象", "清洗玻璃仪器"};
        return ops[random.nextInt(ops.length)];
    }

    private String pickOperationType(Random random) {
        String[] types = {"inspect", "pour", "stir", "observe", "clean"};
        return types[random.nextInt(types.length)];
    }

    private String pickDangerType(Random random) {
        String[] types = {"水倒入浓硫酸", "试管口对人", "直接闻气体", "酒精灯对点", "液体超过试管1/3"};
        return types[random.nextInt(types.length)];
    }

    private int dangerLevel(String dangerType) {
        return switch (dangerType) {
            case "水倒入浓硫酸" -> 3;
            case "试管口对人", "酒精灯对点" -> 2;
            default -> 1;
        };
    }

    private String pickReagent(Random random) {
        String[] reagents = {"水", "浓硫酸", "氢氧化钠", "稀盐酸", "酚酞", "硫酸铜"};
        return reagents[random.nextInt(reagents.length)];
    }
}
