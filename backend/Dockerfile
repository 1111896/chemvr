# ChemVR Python AI 服务（多阶段构建：依赖构建 → Slim 运行，镜像 ~250MB）
# Build context: ./backend

# ---- 依赖构建阶段 ----
FROM python:3.11-slim AS builder
WORKDIR /install

# 装编译工具（部分依赖可能需要编译），依赖装到 /install 供运行阶段拷贝
RUN pip install --no-cache-dir --upgrade pip
COPY requirements.txt .
RUN pip install --no-cache-dir --target /install -r requirements.txt

# ---- 运行阶段 ----
FROM python:3.11-slim
WORKDIR /app

# ffmpeg：音频处理；libgomp1：vosk/onnx 运行依赖
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg libgomp1 \
    && rm -rf /var/lib/apt/lists/*

# 从构建阶段拷贝已安装依赖（不含 pip 缓存与编译工具）
COPY --from=builder /install /usr/local/lib/python3.11/site-packages

# 拷应用代码（模型与数据通过卷挂载，见 docker-compose.yml）
COPY app ./app
COPY pytest.ini ./pytest.ini

EXPOSE 8090

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8090", "--proxy-headers"]
