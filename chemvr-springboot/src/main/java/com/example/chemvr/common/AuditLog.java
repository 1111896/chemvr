package com.example.chemvr.common;

import java.lang.annotation.ElementType;
import java.lang.annotation.Retention;
import java.lang.annotation.RetentionPolicy;
import java.lang.annotation.Target;

/**
 * 操作审计注解：标注在 Controller 方法上，AOP 切面自动记录操作日志。
 *
 * <p>用法：{@code @AuditLog(action = "导出成绩", detail = "导出全部学生成绩")}
 * detail 支持 SpEL 表达式，如 {@code "#studentId"} 引用方法参数。</p>
 */
@Target(ElementType.METHOD)
@Retention(RetentionPolicy.RUNTIME)
public @interface AuditLog {
    String action();
    String detail() default "";
}
