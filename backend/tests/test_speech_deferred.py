import asyncio

from app.routers import speech


def test_deferred_speech_question_does_not_call_model_or_create_qa_record(monkeypatch):
    def unexpected(*args, **kwargs):
        raise AssertionError("Transcription must not answer or log a deferred question")

    monkeypatch.setattr(speech.llm, "answer", unexpected)
    monkeypatch.setattr(speech.database, "insert", unexpected)
    result = asyncio.run(speech._build_final_payload(
        "气泡为什么会上升？", 0.93, "test", "exp_gas_generation", "run-1",
        defer_answer=True,
    ))
    assert result["isQuestion"] is True
    assert result["answerDeferred"] is True
    assert result["answer"] == ""
