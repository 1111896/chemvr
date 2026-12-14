# ChemVR Java 业务服务运行镜像。
# 本地 target JAR 已由项目构建流程生成；直接封装它可避免 WSL 首次部署
# 依赖 Maven Central 的网络可用性。
FROM eclipse-temurin:17-jre-jammy
WORKDIR /app

# Vosk ships a glibc-native library and requires the C++ runtime.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libstdc++6 \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --system chemvr \
    && useradd --system --gid chemvr --home-dir /app chemvr

COPY target/chemvr-springboot-1.0.0-exec.jar app.jar
COPY entrypoint.sh /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh && chown chemvr:chemvr /app/entrypoint.sh
USER chemvr

EXPOSE 8080

# 生产 profile：PostgreSQL + Flyway + 强制鉴权；JAVA_OPTS 可注入 SkyWalking agent
ENTRYPOINT ["/app/entrypoint.sh"]
