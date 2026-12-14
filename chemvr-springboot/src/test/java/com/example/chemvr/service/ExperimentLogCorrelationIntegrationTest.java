package com.example.chemvr.service;

import com.example.chemvr.entity.OperationUpload;
import com.example.chemvr.model.ExperimentLogEntity;
import com.example.chemvr.repository.ExperimentLogEntityRepository;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.orm.jpa.DataJpaTest;
import org.springframework.context.annotation.Import;

import java.time.LocalDateTime;

import static org.junit.jupiter.api.Assertions.*;

@DataJpaTest(properties = {
        "spring.flyway.enabled=false",
        "spring.jpa.show-sql=false"
}, showSql = false)
@Import({ExperimentLogService.class, DangerMonitorService.class})
class ExperimentLogCorrelationIntegrationTest {
    @Autowired private ExperimentLogService service;
    @Autowired private ExperimentLogEntityRepository repository;

    @Test
    void shouldPromoteOnlyTheCandidateInTheRequestedRun() {
        ExperimentLogEntity current = operation("s1", "exp1", "run-current", "pour", null);
        ExperimentLogEntity other = operation("s1", "exp1", "run-other", "pour", null);

        ExperimentLogEntity result = intercept("s1", "exp1", "run-current");

        assertEquals(current.getId(), result.getId());
        assertEquals("DANGER_INTERCEPT", current.getOperationType());
        assertEquals("pour", other.getOperationType());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldKeepStudentsAndExperimentsSeparate() {
        ExperimentLogEntity candidate = operation("s1", "exp1", "run1", "pour", null);
        ExperimentLogEntity otherStudent = operation("s2", "exp1", "run1", "pour", null);
        ExperimentLogEntity otherExperiment = operation("s1", "exp2", "run1", "pour", null);

        assertEquals(candidate.getId(), intercept("s1", "exp1", "run1").getId());
        assertEquals("pour", otherStudent.getOperationType());
        assertEquals("pour", otherExperiment.getOperationType());
        assertEquals(3, repository.count());
    }

    @Test
    void shouldNotLetRunlessCallbacksRewriteNamedRunEvidence() {
        ExperimentLogEntity named = operation("s1", "exp1", "run1", "pour", null);

        ExperimentLogEntity legacy = intercept("s1", "exp1", null);

        assertNotEquals(named.getId(), legacy.getId());
        assertEquals("pour", named.getOperationType());
        assertEquals("run1", named.getRunId());
        assertEquals("", legacy.getRunId());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldStillCorrelateLegacyOperationsWithoutRunIds() {
        ExperimentLogEntity candidate = operation("s1", "exp1", null, "pour", null);

        assertEquals(candidate.getId(), intercept("s1", "exp1", null).getId());
        assertEquals(1, repository.count());
    }

    @Test
    void shouldNormalizeRunIdsAcrossOperationInterceptionAndDecision() {
        ExperimentLogEntity candidate = operation("s1", "exp1", "  run1  ", "pour", null);
        ExperimentLogEntity boundary = intercept("s1", "exp1", " run1 ");
        ExperimentLogEntity decision = service.recordDangerEvent(
                "s1", "exp1", "  run1 ", "水倒入浓硫酸", 3, "取消虚拟操作", false);

        assertEquals(candidate.getId(), boundary.getId());
        assertEquals("run1", boundary.getRunId());
        assertEquals("run1", decision.getRunId());
        assertEquals(Boolean.FALSE, decision.getStudentProceeded());
        assertNull(boundary.getStudentProceeded());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldPreserveConfirmedExecutionWhenInterceptionArrivesLate() {
        ExperimentLogEntity execution = operation(
                "s1", "exp1", "run1", "pour_danger_confirmed", null);

        ExperimentLogEntity boundary = intercept("s1", "exp1", "run1");

        assertNotEquals(execution.getId(), boundary.getId());
        assertEquals("DANGER_EXECUTION", execution.getOperationType());
        assertEquals(Boolean.TRUE, execution.getStudentProceeded());
        assertEquals("DANGER_INTERCEPT", boundary.getOperationType());
        assertNull(boundary.getStudentProceeded());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldPreserveAnExplicitChoiceOnAnUploadedOperation() {
        ExperimentLogEntity decided = operation("s1", "exp1", "run1", "pour", false);

        ExperimentLogEntity boundary = intercept("s1", "exp1", "run1");

        assertNotEquals(decided.getId(), boundary.getId());
        assertEquals(Boolean.FALSE, decided.getStudentProceeded());
        assertEquals("pour", decided.getOperationType());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldPreserveCancellationReportAsASeparateStage() {
        ExperimentLogEntity decision = service.recordDangerEvent(
                "s1", "exp1", "run1", "水倒入浓硫酸", 3, "取消虚拟操作", false);

        ExperimentLogEntity boundary = intercept("s1", "exp1", "run1");

        assertNotEquals(decision.getId(), boundary.getId());
        assertEquals("DANGER_REPORT", decision.getOperationType());
        assertEquals(Boolean.FALSE, decision.getStudentProceeded());
        assertNull(boundary.getStudentProceeded());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldReuseAnInterceptionOnAnImmediateSequentialRetry() {
        ExperimentLogEntity first = intercept("s1", "exp1", "run1");
        ExperimentLogEntity retry = intercept("s1", "exp1", "run1");

        assertEquals(first.getId(), retry.getId());
        assertEquals(1, repository.count());
        assertNull(retry.getStudentProceeded());
    }

    @Test
    void shouldNotMergeDifferentNamedDangersAtTheSameLevel() {
        ExperimentLogEntity first = service.recordDangerInterception(
                "s1", "exp1", "run1", "test_danger_a", 2, "test boundary a");
        ExperimentLogEntity second = service.recordDangerInterception(
                "s1", "exp1", "run1", "test_danger_b", 2, "test boundary b");

        assertNotEquals(first.getId(), second.getId());
        assertEquals("test_danger_a", first.getDangerType());
        assertEquals("test_danger_b", second.getDangerType());
        assertEquals(2, repository.count());
    }

    @Test
    void shouldNotPromoteACandidateOutsideTheCorrelationWindow() {
        ExperimentLogEntity old = operation("s1", "exp1", "run1", "pour", null);
        old.setTimestamp(LocalDateTime.now().minusSeconds(30));
        repository.saveAndFlush(old);

        ExperimentLogEntity boundary = intercept("s1", "exp1", "run1");

        assertNotEquals(old.getId(), boundary.getId());
        assertEquals("pour", old.getOperationType());
        assertEquals(2, repository.count());
    }

    private ExperimentLogEntity operation(String student, String experiment, String run,
                                          String type, Boolean proceeded) {
        OperationUpload upload = new OperationUpload();
        upload.setStudentId(student);
        upload.setExperimentId(experiment);
        upload.setRunId(run);
        upload.setOperation("将水倒入浓硫酸");
        upload.setOperationType(type);
        upload.setStudentProceeded(proceeded);
        return service.recordOperation(upload);
    }

    private ExperimentLogEntity intercept(String student, String experiment, String run) {
        return service.recordDangerInterception(
                student, experiment, run, "水倒入浓硫酸", 3, "虚拟危险操作已暂停");
    }
}
