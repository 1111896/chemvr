"""请求体模型。字段名与 Unity 端 JsonUtility 序列化结果保持一致（小驼峰）。

所有字段保留默认值以兼容现有 VR 客户端；新增长度/范围约束用于拦截异常输入。
"""
from typing import Optional

from pydantic import BaseModel, Field


class QARequest(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    question: str = Field(default="", max_length=500)
    context: str = Field(default="", max_length=1000)


class OperationPayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    operation: str = Field(default="", max_length=300)
    operationType: str = Field(default="", max_length=64)
    liquidA: str = Field(default="", max_length=64)
    liquidB: str = Field(default="", max_length=64)
    temperature: float = Field(default=0.0, ge=-50.0, le=500.0)
    volume: float = Field(default=0.0, ge=0.0, le=10000.0)


class StreamStartPayload(BaseModel):
    sessionId: str = Field(default="", max_length=64)
    sampleRate: int = Field(default=16000, ge=8000, le=96000)
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)


class StreamEndPayload(BaseModel):
    sessionId: str = Field(default="", max_length=64)
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)


class ScorePayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    score: float = Field(default=0.0, ge=0.0, le=1000.0)
    maxScore: float = Field(default=100.0, ge=0.0, le=10000.0)


class ProgressPayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    stepIndex: int = Field(default=0, ge=0, le=1000)
    stepTitle: str = Field(default="", max_length=200)
    progress: float = Field(default=0.0, ge=0.0, le=100.0)


class DangerInterceptPayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    operation: str = Field(default="", max_length=300)
    liquidA: str = Field(default="", max_length=64)
    liquidB: str = Field(default="", max_length=64)
    dangerType: str = Field(default="", max_length=64)
    level: int = Field(default=0, ge=0, le=5)
    message: str = Field(default="", max_length=500)


class VisionAnalyzePayload(BaseModel):
    studentId: str = Field(default="", max_length=64)
    experimentId: str = Field(default="", max_length=64)
    runId: str = Field(default="", max_length=64)
    frameId: Optional[str] = Field(default="", max_length=128)
    prompt: str = Field(default="", max_length=1000)
