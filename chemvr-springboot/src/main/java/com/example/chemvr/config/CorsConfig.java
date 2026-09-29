package com.example.chemvr.config;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Configuration;
import org.springframework.web.servlet.config.annotation.CorsRegistry;
import org.springframework.web.servlet.config.annotation.WebMvcConfigurer;

/**
 * 全局 CORS 配置（替代原先 Controller 上的 @CrossOrigin(origins = "*")）。
 *
 * <p>教师端看板与后端同源部署（localhost:8080）；Unity VR 客户端不是浏览器，
 * 不受 CORS 约束，因此收紧到本机来源即可，杜绝任何人可跨域读取教师数据。</p>
 */
@Configuration
public class CorsConfig implements WebMvcConfigurer {

    @Value("${chemvr.cors.allowed-origins:http://localhost:8080,http://127.0.0.1:8080}")
    private String allowedOrigins;

    @Override
    public void addCorsMappings(CorsRegistry registry) {
        registry.addMapping("/api/**")
                .allowedOrigins(allowedOrigins.split(","))
                .allowedMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
                .allowedHeaders("*")
                .maxAge(3600);
    }
}
