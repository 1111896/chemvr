# ChemVR Java 业务服务（多阶段构建：Maven 编译 → Alpine JRE 运行，镜像 ~180MB）
# Build context: ./chemvr-springboot

# ---- 构建阶段 ----
FROM maven:3.9-eclipse-temurin-17 AS build
WORKDIR /build

# 先拷 pom 预热依赖缓存（源码变更不重复下载依赖）
COPY pom.xml .
RUN mvn -B -q dependency:go-offline

# 拷源码并构建（跳过测试，测试在 CI/本地执行）
COPY src ./src
RUN mvn -B -q clean package -DskipTests

# ---- 运行阶段（Alpine 精简 JRE，比标准 jre 小约 40%） ----
FROM eclipse-temurin:17-jre-alpine
WORKDIR /app

# 非 root 用户（Alpine 用 addgroup/adduser）
RUN addgroup -S chemvr && adduser -S -G chemvr chemvr

# SkyWalking Java Agent（可选链路追踪；通过 JAVA_OPTS 启用，未设置时不影响启动）
ADD https://archive.apache.org/dist/skywalking/java-agent/8.16.0/apache-skywalking-java-agent-8.16.0.tgz /opt/sw-agent.tgz
RUN tar -xzf /opt/sw-agent.tgz -C /opt/ && rm /opt/sw-agent.tgz && chmod -R go+rX /opt/skywalking-agent

COPY --from=build /build/target/chemvr-springboot-1.0.0.jar app.jar
COPY entrypoint.sh /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh && chown chemvr:chemvr /app/entrypoint.sh
USER chemvr

EXPOSE 8080

# 生产 profile：PostgreSQL + Flyway + 强制鉴权；JAVA_OPTS 可注入 SkyWalking agent
ENTRYPOINT ["/app/entrypoint.sh"]
