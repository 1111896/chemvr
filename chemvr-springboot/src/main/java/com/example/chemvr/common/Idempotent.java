package com.example.chemvr.common;

import java.lang.annotation.ElementType;
import java.lang.annotation.Retention;
import java.lang.annotation.RetentionPolicy;
import java.lang.annotation.Target;

/**
 * 接口幂等性注解：标注在 Controller 方法上，防止短时间内重复提交。
 *
 * <p>拦截器基于请求参数 + 请求体生成指纹，在 {@link #interval()} 秒内
 * 相同指纹的请求只允许第一次通过，其余返回 409 Conflict。
 * 适用于成绩提交、数据创建、危险操作上报等非幂等 POST 接口。</p>
 */
@Target(ElementType.METHOD)
@Retention(RetentionPolicy.RUNTIME)
public @interface Idempotent {

    /** 幂等窗口（秒），默认 5 秒内相同请求只处理一次 */
    int interval() default 5;

    /** 提示消息 */
    String message() default "请勿重复提交，请稍后再试";
}
