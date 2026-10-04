package com.example.chemvr.service;

import com.example.chemvr.entity.OperationUpload;
import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;

import java.time.LocalDateTime;
import java.util.List;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.Mockito.*;

class ExperimentLogServiceTest {

    private ExperimentLogEntityRepository repository;
    private ExperimentLogService service;

    @BeforeEach
    void setUp() {
        repository = mock(ExperimentLogEntityRepository.class);
        service = new ExperimentLogService(repository, new DangerMonitorService());
        when(repository.save(any(ExperimentLogEntity.class)))
            .thenAnswer(invocation -> invocation.getArgument(0));
    }

    @Test
    void shouldMarkNormalOperationAsSafe() {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId("s1");
        upload.setExperimentId("exp_acid_dilution");
        upload.setOperation("取用蒸馏水");

        ExperimentLogEntity log = service.recordOperation(upload);

        assertNotNull(log);
        assertFalse(log.isDanger());
        assertEquals(0, log.getDangerLevel());
        assertEquals("", log.getFeedback());
    }

    @Test
    void shouldDetectDangerFromOperationText() {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId("s1");
        upload.setExperimentId("exp_acid_dilution");
        upload.setOperation("将水倒入浓硫酸");

        ExperimentLogEntity log = service.recordOperation(upload);

        assertTrue(log.isDanger());
        assertEquals(4, log.getDangerLevel());
        assertEquals(-50, log.getScoreChange());
    }

    @Test
    void shouldClassifyConfirmedUnityConsequenceAsDangerExecution() {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId("s1");
        upload.setExperimentId("exp_acid_dilution");
        upload.setOperation("已确认危险体验：水 -> 浓硫酸");
        upload.setOperationType("pour_danger_confirmed");
        upload.setLiquidA("水");
        upload.setLiquidB("浓硫酸");

        ExperimentLogEntity log = service.recordOperation(upload);

        assertTrue(log.isDanger());
        assertEquals("DANGER_EXECUTION", log.getOperationType());
        assertEquals("水倒入浓硫酸", log.getDangerType());
        assertEquals(4, log.getDangerLevel());
        assertEquals(Boolean.TRUE, log.getStudentProceeded());
    }

    @Test
    void shouldRecordDangerEventWithStudentChoice() {
        ExperimentLogEntity log = service.recordDangerEvent(
            "s1", "exp_sodium_water", "钠与水", 3, "学生选择继续体验钠与水反应", true);

        assertTrue(log.isDanger());
        assertEquals(3, log.getDangerLevel());
        assertEquals("钠与水", log.getDangerType());
        assertEquals(Boolean.TRUE, log.getStudentProceeded());
        assertEquals("DANGER_REPORT", log.getOperationType());
        verify(repository, times(1)).save(log);
    }

    @Test
    void shouldPromoteRecentDangerCandidateInsteadOfCreatingDuplicateInterception() {
        ExperimentLogEntity candidate = new ExperimentLogEntity();
        candidate.setId(41L);
        candidate.setStudentId("s1");
        candidate.setExperimentId("exp_acid_dilution");
        candidate.setTimestamp(LocalDateTime.now());
        candidate.setDanger(true);
        candidate.setDangerType("水倒入浓硫酸");
        candidate.setDangerLevel(3);
        candidate.setOperationType("pour");
        when(repository.findByStudentIdAndExperimentIdAndIsDangerTrueAndTimestampAfterOrderByTimestampDesc(
                eq("s1"), eq("exp_acid_dilution"), any(LocalDateTime.class)))
                .thenReturn(List.of(candidate));

        ExperimentLogEntity result = service.recordDangerInterception(
                "s1", "exp_acid_dilution", "chemical_reaction", 3,
                "AI已拦截水入酸操作");

        assertSame(candidate, result);
        assertEquals(41L, result.getId());
        assertEquals("DANGER_INTERCEPT", result.getOperationType());
        assertEquals("水倒入浓硫酸", result.getDangerType());
        assertNull(result.getStudentProceeded());
        verify(repository, times(1)).save(candidate);
    }

    @Test
    void shouldPreserveAutonomousLearningOperationType() {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId("s1");
        upload.setExperimentId("exp_acid_dilution");
        upload.setOperation("切换学习模式：半自主模式");
        upload.setOperationType("autonomous_mode");

        ExperimentLogEntity log = service.recordOperation(upload);

        assertFalse(log.isDanger());
        assertEquals("autonomous_mode", log.getOperationType());
        assertEquals("切换学习模式：半自主模式", log.getOperation());
    }

    @Test
    void shouldPreserveHintRequestOperationType() {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId("s1");
        upload.setExperimentId("exp_acid_dilution");
        upload.setOperation("请求第1级提示");
        upload.setOperationType("hint_requested");

        ExperimentLogEntity log = service.recordOperation(upload);

        assertFalse(log.isDanger());
        assertEquals("hint_requested", log.getOperationType());
        assertEquals("请求第1级提示", log.getOperation());
    }
}
