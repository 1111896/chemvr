package com.example.chemvr;

import com.example.chemvr.model.Experiment;
import com.example.chemvr.model.Student;
import com.example.chemvr.service.ChemVRService;
import org.springframework.boot.CommandLineRunner;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

import java.util.HashSet;
import java.util.Set;

@Configuration
public class DataInitializer {

    @Bean
    public CommandLineRunner initData(ChemVRService service) {
        return args -> {
            Set<String> experimentNames = new HashSet<>();
            for (Experiment experiment : service.getAllExperiments()) {
                if (experiment.getName() != null) {
                    experimentNames.add(experiment.getName());
                }
            }

            createExperimentIfMissing(service, experimentNames, "浓硫酸稀释实验", "学习浓硫酸的正确稀释方法，理解酸入水的安全原理", "酸碱安全操作", 3, 30, 7);
            createExperimentIfMissing(service, experimentNames, "酸碱中和反应", "观察酸碱中和反应现象，掌握指示剂的使用方法", "中和反应", 2, 25, 5);
            createExperimentIfMissing(service, experimentNames, "沉淀反应实验", "学习常见沉淀反应，掌握沉淀的鉴别方法", "沉淀反应", 2, 20, 4);
            createExperimentIfMissing(service, experimentNames, "气体生成实验", "学习实验室制取二氧化碳的方法，掌握气体验纯操作", "气体制备", 2, 25, 5);
            createExperimentIfMissing(service, experimentNames, "催化分解实验", "观察二氧化锰催化过氧化氢分解，理解催化剂概念", "催化反应", 2, 20, 4);
            createExperimentIfMissing(service, experimentNames, "氯气制备实验（高危）", "学习氯气的实验室制备方法，掌握通风橱操作规范", "有毒气体", 3, 35, 6);
            createExperimentIfMissing(service, experimentNames, "钠与水反应实验（高危）", "观察金属钠与水的剧烈反应，理解活泼金属性质", "活泼金属", 3, 20, 4);
            createExperimentIfMissing(service, experimentNames, "焰色反应实验", "学习焰色反应操作，识别常见金属元素的焰色", "金属检验", 1, 15, 4);

            Set<String> studentNumbers = new HashSet<>();
            for (Student student : service.getAllStudents()) {
                if (student.getStudentNumber() != null) {
                    studentNumbers.add(student.getStudentNumber());
                }
            }

            createStudentIfMissing(service, studentNumbers, "张三", "高三(1)班", "2024001");
            createStudentIfMissing(service, studentNumbers, "李四", "高三(1)班", "2024002");
            createStudentIfMissing(service, studentNumbers, "王五", "高三(2)班", "2024003");
        };
    }

    private static void createExperimentIfMissing(
            ChemVRService service,
            Set<String> existingNames,
            String name,
            String description,
            String category,
            int difficulty,
            int estimatedMinutes,
            int totalSteps) {
        if (existingNames.contains(name)) return;
        service.createExperiment(name, description, category, difficulty, estimatedMinutes, totalSteps);
        existingNames.add(name);
    }

    private static void createStudentIfMissing(
            ChemVRService service,
            Set<String> existingNumbers,
            String name,
            String className,
            String studentNumber) {
        if (existingNumbers.contains(studentNumber)) return;
        service.createStudent(name, className, studentNumber);
        existingNumbers.add(studentNumber);
    }
}