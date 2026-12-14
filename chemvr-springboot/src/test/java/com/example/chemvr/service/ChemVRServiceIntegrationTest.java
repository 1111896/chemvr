package com.example.chemvr.service;

import com.example.chemvr.entity.ScoreSubmission;
import com.example.chemvr.exception.BadRequestException;
import com.example.chemvr.model.ExperimentLogEntity;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.mock.mockito.MockBean;
import org.springframework.test.context.TestPropertySource;

import static org.junit.jupiter.api.Assertions.*;

@SpringBootTest
@TestPropertySource(properties = {
    "spring.datasource.url=jdbc:h2:mem:service_integration;DB_CLOSE_DELAY=-1;MODE=MySQL",
    "spring.datasource.driverClassName=org.h2.Driver",
    "spring.datasource.username=sa",
    "spring.datasource.password=",
    "spring.jpa.hibernate.ddl-auto=create-drop",
    "spring.flyway.enabled=false"
})
class ChemVRServiceIntegrationTest {

    @MockBean private VoskSpeechService voskSpeechService;
    @MockBean private OpenCVVisionService openCVVisionService;

    @Autowired private ChemVRService chemVRService;
    @Autowired private ExperimentLogService experimentLogService;

    @Test
    void shouldSeedFullChineseExperimentCatalog() {
        assertEquals(8, chemVRService.getAllExperiments().size());
        assertEquals(3, chemVRService.getAllStudents().size());
    }

    @Test
    void shouldRejectInvalidScoreSubmission() {
        assertThrows(BadRequestException.class, () -> chemVRService.submitScore(null));

        ScoreSubmission blankStudent = new ScoreSubmission();
        blankStudent.setExperimentId("exp_acid_dilution");
        blankStudent.setMaxScore(100);
        assertThrows(BadRequestException.class, () -> chemVRService.submitScore(blankStudent));

        ScoreSubmission blankExperiment = new ScoreSubmission();
        blankExperiment.setStudentId("2024001");
        blankExperiment.setMaxScore(100);
        assertThrows(BadRequestException.class, () -> chemVRService.submitScore(blankExperiment));
    }

    @Test
    void shouldPersistDangerEventWithStudentChoice() {
        ExperimentLogEntity log = experimentLogService.recordDangerEvent(
            "2024001", "exp_acid_dilution", "水倒入浓硫酸", 3,
            "学生选择继续体验危险操作", true);

        assertNotNull(log.getId());
        assertTrue(log.isDanger());
        assertEquals(3, log.getDangerLevel());
        assertEquals(Boolean.TRUE, log.getStudentProceeded());
    }
}
