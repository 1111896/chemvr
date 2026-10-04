#!/bin/sh
# Java 服务启动入口：支持通过 JAVA_OPTS 注入 SkyWalking agent 等 JVM 参数
exec java $JAVA_OPTS -XX:MaxRAMPercentage=75.0 -jar app.jar --spring.profiles.active=prod
