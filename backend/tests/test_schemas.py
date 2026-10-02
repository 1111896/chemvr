"""schemas 入参校验单测：非法范围/超长字段应被 pydantic 拒绝。"""
import pytest
from pydantic import ValidationError

from app.schemas import OperationPayload, QARequest, ScorePayload, ProgressPayload


def test_operation_negative_temperature_rejected():
    with pytest.raises(ValidationError):
        OperationPayload(temperature=-100.0)


def test_operation_temperature_too_high_rejected():
    with pytest.raises(ValidationError):
        OperationPayload(temperature=9999.0)


def test_operation_negative_volume_rejected():
    with pytest.raises(ValidationError):
        OperationPayload(volume=-1.0)


def test_operation_volume_too_large_rejected():
    with pytest.raises(ValidationError):
        OperationPayload(volume=99999.0)


def test_question_too_long_rejected():
    with pytest.raises(ValidationError):
        QARequest(question="x" * 600)


def test_operation_text_too_long_rejected():
    with pytest.raises(ValidationError):
        OperationPayload(operation="x" * 400)


def test_score_negative_rejected():
    with pytest.raises(ValidationError):
        ScorePayload(score=-1)


def test_progress_out_of_range_rejected():
    with pytest.raises(ValidationError):
        ProgressPayload(progress=150.0)


def test_valid_payload_ok():
    p = OperationPayload(operation="搅拌", temperature=25.0, volume=50.0)
    assert p.operation == "搅拌"
    assert p.temperature == 25.0
