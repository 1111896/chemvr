package com.example.chemvr.service;

import com.example.chemvr.entity.DangerOperation;
import org.junit.jupiter.api.Test;

import static org.junit.jupiter.api.Assertions.*;

class DangerMonitorServiceTest {

    private final DangerMonitorService service = new DangerMonitorService();

    @Test
    void shouldDetectExactDangerPhrase() {
        DangerOperation danger = service.detectDanger("将水倒入浓硫酸");
        assertNotNull(danger);
        assertEquals(3, danger.getLevel());
    }

    @Test
    void shouldDetectAliasDangerPhrase() {
        DangerOperation danger = service.detectDanger("向浓硫酸中加水");
        assertNotNull(danger);
        assertEquals("水倒入浓硫酸", danger.getDangerType());
    }

    @Test
    void shouldReturnNullForEmptyOrSafeOperation() {
        assertNull(service.detectDanger(" "));
        assertNull(service.detectDanger("取用蒸馏水"));
    }

    @Test
    void shouldTreatAcidIntoWaterAsSafe() {
        assertNull(service.detectDanger("将浓硫酸倒入水"));
        assertNull(service.detectDanger("酸入水"));
    }

    @Test
    void shouldReturnAllMatchedDangers() {
        assertFalse(service.detectAllDangers("水倒入浓硫酸且试管口对人").isEmpty());
    }

    @Test
    void shouldNormalizePunctuationAndWhitespace() {
        DangerOperation danger = service.detectDanger("水，倒入 浓硫酸？");
        assertNotNull(danger);
        assertEquals("水倒入浓硫酸", danger.getDangerType());
    }
}
