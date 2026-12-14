package com.example.chemvr.common;

import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.core.MethodParameter;
import org.springframework.http.MediaType;
import org.springframework.http.converter.HttpMessageConverter;
import org.springframework.http.converter.ByteArrayHttpMessageConverter;
import org.springframework.http.server.ServerHttpRequest;
import org.springframework.http.server.ServerHttpResponse;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.servlet.mvc.method.annotation.ResponseBodyAdvice;

/**
 * 全局响应体包装：把所有业务 Controller 的返回值自动包装成 {@link Result}。
 *
 * <p>排除 Spring 内置端点（actuator、swagger、springdoc），避免破坏其原生响应格式。
 * String 返回值特殊处理：序列化为 JSON 字符串并设置 Content-Type，防止
 * StringHttpMessageConverter 直接写纯文本。</p>
 */
@RestControllerAdvice
@org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(
        prefix = "chemvr.api", name = "wrap-response", havingValue = "true", matchIfMissing = true)
public class ResponseWrapper implements ResponseBodyAdvice<Object> {

    private final ObjectMapper objectMapper;

    public ResponseWrapper(ObjectMapper objectMapper) {
        this.objectMapper = objectMapper;
    }

    @Override
    public boolean supports(MethodParameter returnType,
                            Class<? extends HttpMessageConverter<?>> converterType) {
        String className = returnType.getContainingClass().getName();
        // 只包装业务 Controller（com.example.chemvr 包下），排除 Spring 内置/第三方
        return className.startsWith("com.example.chemvr")
                && !ByteArrayHttpMessageConverter.class.isAssignableFrom(converterType)
                && !className.contains("springdoc")
                && !className.contains("swagger");
    }

    @Override
    public Object beforeBodyWrite(Object body, MethodParameter returnType,
                                  MediaType selectedContentType,
                                  Class<? extends HttpMessageConverter<?>> selectedConverterType,
                                  ServerHttpRequest request, ServerHttpResponse response) {
        // 已经是 Result 不重复包装
        if (body instanceof Result) {
            return body;
        }
        // void 返回
        if (body == null) {
            return Result.success(null);
        }
        // String 特殊处理：转 JSON 字符串并设置 Content-Type
        if (body instanceof String) {
            try {
                response.getHeaders().setContentType(MediaType.APPLICATION_JSON);
                return objectMapper.writeValueAsString(Result.success(body));
            } catch (JsonProcessingException e) {
                return Result.success(body);
            }
        }
        return Result.success(body);
    }
}
