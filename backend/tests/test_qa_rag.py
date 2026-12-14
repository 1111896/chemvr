import asyncio

from app.routers import qa as qa_router
from app.schemas import QARequest
from app.services import java_forward


def _fail_if_qa_is_forwarded_back_to_java(*_args, **_kwargs):
    raise AssertionError("QA must not forward back to Java")


def test_qa_injects_retrieved_knowledge_into_llm_context(monkeypatch):
    captured = {}

    async def retrieve(question):
        assert question == "这次实验如何正确稀释浓硫酸？"
        return "知识片段：将浓硫酸沿玻璃棒缓慢倒入水中。"

    async def answer(question, context):
        captured["question"] = question
        captured["context"] = context
        return "酸入水并不断搅拌。"

    monkeypatch.setattr(qa_router.rag, "retrieve", retrieve)
    monkeypatch.setattr(qa_router.llm, "enabled", lambda: True)
    monkeypatch.setattr(qa_router.llm, "answer", answer)
    monkeypatch.setattr(qa_router.database, "ensure_run", lambda *args: None)
    monkeypatch.setattr(qa_router.database, "insert", lambda *args, **kwargs: None)
    monkeypatch.setattr(java_forward, "forward", _fail_if_qa_is_forwarded_back_to_java)
    response = asyncio.run(qa_router.qa(QARequest(
        runId="rag-test-run",
        question="这次实验如何正确稀释浓硫酸？",
        context="当前步骤：稀释浓硫酸",
    )))

    assert response["answer"] == "酸入水并不断搅拌。"
    assert response["engine"] == "llm"
    assert response["usedRetrieval"] is True
    assert "当前步骤：稀释浓硫酸" in captured["context"]
    assert "知识库检索结果:" in captured["context"]
    assert "将浓硫酸沿玻璃棒缓慢倒入水中" in captured["context"]


def test_qa_reports_knowledge_base_fallback(monkeypatch):
    async def retrieve(_question):
        return ""

    async def no_answer(_question, _context):
        return None

    monkeypatch.setattr(qa_router.rag, "retrieve", retrieve)
    monkeypatch.setattr(qa_router.llm, "enabled", lambda: True)
    monkeypatch.setattr(qa_router.llm, "answer", no_answer)
    monkeypatch.setattr(qa_router.database, "ensure_run", lambda *args: None)
    monkeypatch.setattr(qa_router.database, "insert", lambda *args, **kwargs: None)
    response = asyncio.run(qa_router.qa(QARequest(
        runId="qa-fallback-test",
        question="浓硫酸怎么稀释？",
    )))

    assert response["engine"] == "knowledge-base"
    assert "酸入水" in response["answer"]


def test_qa_reports_configured_offline_fallback(monkeypatch):
    async def retrieve(_question):
        return ""

    monkeypatch.setattr(qa_router.rag, "retrieve", retrieve)
    monkeypatch.setattr(qa_router.llm, "enabled", lambda: False)
    monkeypatch.setattr(qa_router.database, "ensure_run", lambda *args: None)
    monkeypatch.setattr(qa_router.database, "insert", lambda *args, **kwargs: None)
    response = asyncio.run(qa_router.qa(QARequest(
        runId="qa-offline-test",
        question="一个没有匹配主题的陌生问题",
    )))

    assert response["engine"] == "fallback"
    assert response["accurate"] is False
