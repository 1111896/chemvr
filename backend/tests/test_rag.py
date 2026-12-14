import asyncio

from app import config
from app.services import rag
from app.services.rag import _chunks, _read_file


def test_chunks_cover_text_with_configured_overlap():
    text = "a" * 1900

    chunks = _chunks(text, size=900, overlap=120)

    assert len(chunks) == 3
    assert chunks[0][-120:] == chunks[1][:120]
    assert chunks[1][-120:] == chunks[2][:120]
    assert "".join((chunks[0], chunks[1][120:], chunks[2][120:])) == text


def test_chunks_ignore_whitespace_only_text():
    assert _chunks(" \n\t ") == []


def test_read_markdown_and_text_files(tmp_path):
    markdown = tmp_path / "guide.md"
    text = tmp_path / "notes.txt"
    markdown.write_text("# 安全\n酸入水", encoding="utf-8")
    text.write_text("实验记录", encoding="utf-8")

    assert _read_file(markdown) == "# 安全\n酸入水"
    assert _read_file(text) == "实验记录"


def test_local_embeddings_work_without_an_api_key(monkeypatch):
    class FakeEmbedder:
        def embed(self, texts):
            return ([float(index), 0.5] for index, _ in enumerate(texts))

    monkeypatch.setattr(config, "EMBEDDING_PROVIDER", "local")
    monkeypatch.setattr(config, "EMBEDDING_API_KEY", "")
    monkeypatch.setattr(rag, "_local_embedder", lambda: FakeEmbedder())

    vectors = asyncio.run(rag._embeddings(["酸入水", "护目镜"]))

    assert vectors == [[0.0, 0.5], [1.0, 0.5]]


def test_local_collection_uses_chinese_model_dimension(monkeypatch):
    monkeypatch.setattr(config, "EMBEDDING_PROVIDER", "local")
    monkeypatch.setattr(config, "LOCAL_EMBEDDING_DIMENSION", 512)

    assert rag._embedding_dimension() == 512


def test_retrieve_local_chinese_observation_without_vector_service(tmp_path, monkeypatch):
    monkeypatch.setattr(config, "RAG_DOCUMENTS_DIR", tmp_path)
    monkeypatch.setattr(rag, "vector_enabled", lambda: False)
    (tmp_path / "observations.md").write_text(
        "## 沉淀反应\n蓝色絮状固体向下沉降。\n\n"
        "## 焰色反应\n钾焰可能呈浅紫色。", encoding="utf-8"
    )
    result = asyncio.run(rag.retrieve("沉淀反应中的蓝色絮状物是什么？"))
    assert "[来源: observations.md]" in result
    assert "蓝色絮状固体向下沉降" in result
    assert "钾焰" not in result
    assert asyncio.run(rag.retrieve("astronomy")) == ""
