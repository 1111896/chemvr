# ChemVR Python AI 服务（FastAPI：ASR/TTS/LLM/Vision/危险规则）
# Build context: ./backend

FROM python:3.11-slim

# ffmpeg：音频处理；libgomp1：vosk/onnx 运行依赖
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg libgomp1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

# 先装依赖（利用层缓存）
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

# 拷应用代码（模型与数据通过卷挂载，见 docker-compose.yml）
COPY app ./app
COPY pytest.ini ./pytest.ini

EXPOSE 8090

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8090", "--proxy-headers"]
