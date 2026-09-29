package com.example.chemvr.controller;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.http.MediaType;
import org.springframework.test.annotation.DirtiesContext;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.MvcResult;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

/**
 * 教师端鉴权集成测试。
 *
 * <p>本测试类强制 {@code chemvr.security.demo-mode=false}，验证：未登录 401、
 * 登录签发 token、带 token 放行、伪造 token 拒绝、学号脱敏生效。</p>
 */
@SpringBootTest
@AutoConfigureMockMvc
@TestPropertySource(properties = {
    "spring.datasource.url=jdbc:h2:mem:authdb;DB_CLOSE_DELAY=-1;MODE=MySQL",
    "spring.jpa.hibernate.ddl-auto=create-drop",
    "chemvr.security.demo-mode=false",
    "chemvr.security.enabled=true",
    "chemvr.security.username=admin",
    "chemvr.security.password=chemvr@2026",
    "chemvr.security.token-secret=test-secret-2026",
    "chemvr.security.mask-student-ids=true"
})
@DirtiesContext(classMode = DirtiesContext.ClassMode.AFTER_CLASS)
class TeacherAuthIntegrationTest {

    @Autowired
    private MockMvc mockMvc;

    @Test
    void unauthTeacherRequestRejectedWith401() throws Exception {
        mockMvc.perform(get("/api/teacher/dashboard"))
                .andExpect(status().isUnauthorized());
    }

    @Test
    void wrongPasswordRejectedWith401() throws Exception {
        mockMvc.perform(post("/api/teacher/login")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content("{\"username\":\"admin\",\"password\":\"wrong\"}"))
                .andExpect(status().isUnauthorized())
                .andExpect(jsonPath("$.status").value("ERROR"));
    }

    @Test
    void loginIssuesTokenAndTokenGrantsAccess() throws Exception {
        MvcResult login = mockMvc.perform(post("/api/teacher/login")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content("{\"username\":\"admin\",\"password\":\"chemvr@2026\"}"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.status").value("OK"))
                .andExpect(jsonPath("$.token").isNotEmpty())
                .andReturn();

        String body = login.getResponse().getContentAsString();
        String token = body.replaceAll(".*\"token\":\"([^\"]+)\".*", "$1");

        mockMvc.perform(get("/api/teacher/dashboard")
                        .header("Authorization", "Bearer " + token))
                .andExpect(status().isOk());

        // SSE 端点支持 query 参数 token（EventSource 无法携带 Authorization header）
        mockMvc.perform(get("/api/teacher/auth/status").param("token", token))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.authenticated").value(true));
    }

    @Test
    void forgedTokenRejectedWith401() throws Exception {
        mockMvc.perform(get("/api/teacher/dashboard")
                        .header("Authorization", "Bearer forged.token.value"))
                .andExpect(status().isUnauthorized());
    }

    @Test
    void studentReportStudentIdMaskedWhenEnabled() throws Exception {
        // 先登录拿 token
        MvcResult login = mockMvc.perform(post("/api/teacher/login")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content("{\"username\":\"admin\",\"password\":\"chemvr@2026\"}"))
                .andExpect(status().isOk())
                .andReturn();
        String body = login.getResponse().getContentAsString();
        String token = body.replaceAll(".*\"token\":\"([^\"]+)\".*", "$1");

        mockMvc.perform(get("/api/teacher/student/2024001/report")
                        .header("Authorization", "Bearer " + token))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.studentId").value("20****01"));
    }
}
