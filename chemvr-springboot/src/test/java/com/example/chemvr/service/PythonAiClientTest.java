package com.example.chemvr.service;

import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.test.util.ReflectionTestUtils;

import static org.junit.jupiter.api.Assertions.*;

/**
 * PythonAiClient 单元测试：验证 LLM 调用链路的降级逻辑。
 * Python 服务未启动时，askQuestion 应返回 null（调用方降级到本地知识库）。
 */
class PythonAiClientTest {

    private PythonAiClient client;

    @BeforeEach
    void setUp() {
        // 指向一个不存在的端口，模拟 Python 服务不可用
        client = new PythonAiClient("http://localhost:19999", 1000);
    }

    @Test
    void askQuestion_shouldReturnNull_whenPythonUnavailable() {
        String answer = client.askQuestion("浓硫酸怎么稀释", "实验上下文", "S01", "exp_acid_dilution", "run1");
        assertNull(answer, "Python不可用时应返回null，由调用方降级");
    }

    @Test
    void askQuestion_shouldHandleNullQuestion() {
        // 不应抛出异常
        assertDoesNotThrow(() -> client.askQuestion(null, null, null, null, null));
    }

    @Test
    void isAvailable_shouldReturnFalse_whenPythonUnavailable() {
        assertFalse(client.isAvailable());
    }

    @Test
    void getStatus_shouldReturnDown_whenPythonUnavailable() {
        var status = client.getStatus();
        assertNotNull(status);
        assertEquals("DOWN", status.get("status"));
    }

    @Test
    void constructor_shouldNormalizeTrailingSlash() {
        PythonAiClient c = new PythonAiClient("http://localhost:8090/", 5000);
        String baseUrl = (String) ReflectionTestUtils.getField(c, "pythonBaseUrl");
        assertNotNull(baseUrl);
        assertFalse(baseUrl.endsWith("/"), "baseUrl不应以斜杠结尾");
    }
}
