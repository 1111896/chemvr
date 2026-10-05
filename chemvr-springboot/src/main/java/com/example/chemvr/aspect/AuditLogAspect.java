package com.example.chemvr.aspect;

import com.example.chemvr.common.AuditLog;
import com.example.chemvr.repository.AuditLogRepository;
import jakarta.servlet.http.HttpServletRequest;
import org.aspectj.lang.ProceedingJoinPoint;
import org.aspectj.lang.annotation.Around;
import org.aspectj.lang.annotation.Aspect;
import org.aspectj.lang.reflect.MethodSignature;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;
import org.springframework.web.context.request.RequestContextHolder;
import org.springframework.web.context.request.ServletRequestAttributes;

/**
 * 操作审计 AOP 切面：拦截标注 {@code @AuditLog} 的 Controller 方法，
 * 自动记录操作人、动作、详情、IP 和时间。审计写入失败不影响业务流程。
 */
@Aspect
@Component
public class AuditLogAspect {

    private static final Logger log = LoggerFactory.getLogger(AuditLogAspect.class);

    private final AuditLogRepository auditLogRepository;

    public AuditLogAspect(AuditLogRepository auditLogRepository) {
        this.auditLogRepository = auditLogRepository;
    }

    @Around("@annotation(auditLogAnnotation)")
    public Object around(ProceedingJoinPoint pjp, AuditLog auditLogAnnotation) throws Throwable {
        Object result = pjp.proceed();
        try {
            String username = resolveUsername();
            String action = auditLogAnnotation.action();
            String detail = resolveDetail(auditLogAnnotation.detail(), pjp);
            String ip = resolveIp();
            auditLogRepository.save(new com.example.chemvr.model.AuditLog(username, action, detail, ip));
        } catch (Exception e) {
            log.warn("审计日志写入失败（不影响业务）: {}", e.getMessage());
        }
        return result;
    }

    private String resolveUsername() {
        HttpServletRequest req = currentRequest();
        if (req != null) {
            Object attr = req.getAttribute("auth.username");
            if (attr != null) return attr.toString();
        }
        return "anonymous";
    }

    private String resolveIp() {
        HttpServletRequest req = currentRequest();
        if (req == null) return null;
        String xf = req.getHeader("X-Forwarded-For");
        if (xf != null && !xf.isBlank()) return xf.split(",")[0].trim();
        return req.getRemoteAddr();
    }

    private String resolveDetail(String detail, ProceedingJoinPoint pjp) {
        if (detail == null || detail.isBlank()) return "";
        // 简单 SpEL 子集：#paramName 替换为方法参数值
        if (detail.contains("#")) {
            MethodSignature sig = (MethodSignature) pjp.getSignature();
            String[] paramNames = sig.getParameterNames();
            Object[] args = pjp.getArgs();
            String resolved = detail;
            if (paramNames != null) {
                for (int i = 0; i < paramNames.length; i++) {
                    resolved = resolved.replace("#" + paramNames[i],
                            args[i] != null ? args[i].toString() : "null");
                }
            }
            return resolved.length() > 500 ? resolved.substring(0, 500) : resolved;
        }
        return detail;
    }

    private HttpServletRequest currentRequest() {
        ServletRequestAttributes attrs = (ServletRequestAttributes) RequestContextHolder.getRequestAttributes();
        return attrs != null ? attrs.getRequest() : null;
    }
}
