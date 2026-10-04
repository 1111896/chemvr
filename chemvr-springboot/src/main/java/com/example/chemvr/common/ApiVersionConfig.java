package com.example.chemvr.common;

import org.springframework.context.annotation.Configuration;
import org.springframework.web.servlet.config.annotation.PathMatchConfigurer;
import org.springframework.web.servlet.config.annotation.WebMvcConfigurer;

/**
 * API 版本化：给所有业务 Controller 自动加 {@code /api/v1} 前缀。
 *
 * <p>通过 {@code addPathPrefix} 全局注入，无需修改每个 Controller 的
 * {@code @RequestMapping}。只对 {@code com.example.chemvr.controller} 包下的
 * {@code @RestController} 生效，actuator、swagger、静态资源不受影响。</p>
 *
 * <p>WebSocket 端点 {@code /ws/realtime} 不加前缀（WS 与 HTTP 路径独立）。</p>
 */
@Configuration
@org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(
        prefix = "chemvr.api", name = "versioning", havingValue = "true", matchIfMissing = true)
public class ApiVersionConfig implements WebMvcConfigurer {

    @Override
    public void configurePathMatch(PathMatchConfigurer configurer) {
        configurer.addPathPrefix("/api/v1",
                c -> c.isAnnotationPresent(org.springframework.web.bind.annotation.RestController.class)
                        && c.getPackage().getName().startsWith("com.example.chemvr.controller"));
    }
}
