package com.example.chemvr.controller;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.test.annotation.DirtiesContext;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

/**
 * 演示模式兼容测试：demo-mode=true（默认配置）时未登录即可访问教师端，
 * 保证现场演示与 smoke.ps1 冒烟测试不被鉴权打断。
 */
@SpringBootTest
@AutoConfigureMockMvc
@TestPropertySource(properties = {
    "spring.datasource.url=jdbc:h2:mem:demodb;DB_CLOSE_DELAY=-1;MODE=MySQL",
    "spring.jpa.hibernate.ddl-auto=create-drop",
    "chemvr.security.demo-mode=true"
})
@DirtiesContext(classMode = DirtiesContext.ClassMode.AFTER_CLASS)
class TeacherAuthDemoModeTest {

    @Autowired
    private MockMvc mockMvc;

    @Test
    void demoModeAllowsUnauthenticatedTeacherAccess() throws Exception {
        mockMvc.perform(get("/api/teacher/dashboard"))
                .andExpect(status().isOk());

        mockMvc.perform(get("/api/teacher/auth/status"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.demoMode").value(true))
                .andExpect(jsonPath("$.authenticated").value(false));
    }
}
