package com.example.chemvr.exception;

import com.example.chemvr.common.Result;
import io.github.resilience4j.ratelimiter.RequestNotPermitted;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.MethodArgumentNotValidException;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.servlet.resource.NoResourceFoundException;

import java.util.stream.Collectors;

/**
 * 全局异常处理器：所有错误统一返回 {@link Result} 格式
 * {@code {code, message, data:null}}，与 {@code ResponseWrapper} 成功响应对齐。
 */
@RestControllerAdvice
public class GlobalExceptionHandler {

    private static final Logger log = LoggerFactory.getLogger(GlobalExceptionHandler.class);

    @Value("${spring.profiles.active:default}")
    private String activeProfile;

    @ExceptionHandler(ResourceNotFoundException.class)
    public ResponseEntity<Result<?>> handleNotFound(ResourceNotFoundException e) {
        return build(HttpStatus.NOT_FOUND, e.getMessage());
    }

    /** 旧版 API 路径或静态资源不存在：返回 404 而非 500 */
    @ExceptionHandler(NoResourceFoundException.class)
    public ResponseEntity<Result<?>> handleNoResource(NoResourceFoundException e) {
        return build(HttpStatus.NOT_FOUND, "resource not found: " + e.getResourcePath());
    }

    @ExceptionHandler(BadRequestException.class)
    public ResponseEntity<Result<?>> handleBadRequest(BadRequestException e) {
        return build(HttpStatus.BAD_REQUEST, e.getMessage());
    }

    @ExceptionHandler(IllegalArgumentException.class)
    public ResponseEntity<Result<?>> handleIllegalArgument(IllegalArgumentException e) {
        return build(HttpStatus.BAD_REQUEST, e.getMessage());
    }

    /** @Valid / Bean Validation 校验失败：返回 400 与字段级提示。 */
    @ExceptionHandler(MethodArgumentNotValidException.class)
    public ResponseEntity<Result<?>> handleValidation(MethodArgumentNotValidException e) {
        String detail = e.getBindingResult().getFieldErrors().stream()
                .map(fe -> fe.getField() + " " + fe.getDefaultMessage())
                .collect(Collectors.joining("; "));
        return build(HttpStatus.BAD_REQUEST, "参数校验失败: " + detail);
    }

    /** Resilience4j 限流：请求超出配额返回 429 Too Many Requests。 */
    @ExceptionHandler(RequestNotPermitted.class)
    public ResponseEntity<Result<?>> handleRateLimit(RequestNotPermitted e) {
        return build(HttpStatus.TOO_MANY_REQUESTS, "请求过于频繁，请稍后再试");
    }

    /** 未预期异常：生产环境隐藏原始 message（防 SQL/路径泄露），详情只进日志。 */
    @ExceptionHandler(Exception.class)
    public ResponseEntity<Result<?>> handleGeneral(Exception e) {
        log.error("Unhandled exception", e);
        boolean isProd = "prod".equalsIgnoreCase(activeProfile);
        String message = isProd
                ? "服务器内部错误，请联系管理员"
                : (e.getMessage() == null ? "服务器内部错误" : e.getMessage());
        return build(HttpStatus.INTERNAL_SERVER_ERROR, message);
    }

    private ResponseEntity<Result<?>> build(HttpStatus status, String message) {
        return ResponseEntity.status(status).body(Result.error(status.value(), message));
    }
}
