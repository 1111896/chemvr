"""Optional Qdrant-backed retrieval augmented generation support."""
from __future__ import annotations

import asyncio
import math
import re
import uuid
from functools import lru_cache
from pathlib import Path
from typing import Any

import httpx

from .. import config

try:
    from qdrant_client import QdrantClient
    from qdrant_client.http import models
except Exception:  # pragma: no cover
    QdrantClient = None
    models = None

try:
    from pypdf import PdfReader
except Exception:  # pragma: no cover
    PdfReader = None


def vector_enabled() -> bool:
    return bool(config.RAG_ENABLED and QdrantClient and models)


def local_documents() -> list[Path]:
    root = config.RAG_DOCUMENTS_DIR
    if not root.is_dir():
        return []
    return sorted(
        path for path in root.rglob("*")
        if path.suffix.lower() in {".md", ".txt", ".pdf"}
        and path.is_file()
    )


def enabled() -> bool:
    return vector_enabled() or bool(local_documents())


def _client():
    if not vector_enabled():
        return None
    return QdrantClient(url=config.QDRANT_URL, api_key=config.QDRANT_API_KEY or None)


def _embedding_dimension() -> int:
    if config.EMBEDDING_PROVIDER == "local":
        return config.LOCAL_EMBEDDING_DIMENSION
    return config.EMBEDDING_DIMENSION


@lru_cache(maxsize=1)
def _local_embedder():
    from fastembed import TextEmbedding

    return TextEmbedding(
        model_name=config.LOCAL_EMBEDDING_MODEL,
        cache_dir=str(config.LOCAL_EMBEDDING_CACHE_DIR),
    )


def _local_embeddings(texts: list[str]) -> list[list[float]]:
    vectors = _local_embedder().embed(texts)
    return [
        vector.tolist() if hasattr(vector, "tolist") else list(vector)
        for vector in vectors
    ]


def _chunks(text: str, size: int = 900, overlap: int = 120) -> list[str]:
    text = re.sub(r"\s+", " ", text).strip()
    result = []
    start = 0
    while text and start < len(text):
        end = min(len(text), start + size)
        result.append(text[start:end])
        if end == len(text):
            break
        start = max(0, end - overlap)
    return result


def _read_file(path: Path) -> str:
    if path.suffix.lower() == ".pdf":
        if PdfReader is None:
            return ""
        return "\n".join((page.extract_text() or "") for page in PdfReader(str(path)).pages)
    if path.suffix.lower() in {".md", ".txt"}:
        return path.read_text(encoding="utf-8", errors="ignore")
    return ""


def _tokens(text: str) -> set[str]:
    normalized = text.lower()
    terms = set(re.findall(r"[a-z0-9+#.-]+", normalized))
    for run in re.findall(r"[\u4e00-\u9fff]+", normalized):
        if len(run) == 1:
            terms.add(run)
        else:
            terms.update(run[index:index + 2] for index in range(len(run) - 1))
    return terms


def retrieve_local(question: str, limit: int = 2) -> str:
    query_terms = _tokens(question)
    if not query_terms:
        return ""

    ranked: list[tuple[float, str, str]] = []
    for path in local_documents():
        try:
            text = _read_file(path)
        except Exception as exc:  # noqa: BLE001
            print(f"[RAG] skipped {path.name}: {type(exc).__name__}: {exc}")
            continue
        sections = re.split(r"(?m)(?=^##\s)", text) if path.suffix.lower() == ".md" else [text]
        chunks = [chunk for section in sections for chunk in _chunks(section)]
        for chunk in chunks:
            terms = _tokens(chunk)
            overlap = query_terms.intersection(terms)
            if not overlap:
                continue
            coverage = len(overlap) / math.sqrt(len(query_terms) * max(1, len(terms)))
            matched_phrase = sum(1 for term in overlap if len(term) > 2)
            score = coverage + min(0.18, matched_phrase * 0.03)
            ranked.append((score, path.name, chunk))

    ranked.sort(key=lambda row: row[0], reverse=True)
    if not ranked or ranked[0][0] < 0.04:
        return ""
    selected = [row for row in ranked[:limit] if row[0] >= ranked[0][0] * 0.60]
    return "\n\n".join(
        f"[来源: {name}]\n{text}" for _, name, text in selected
    )


async def _embeddings(texts: list[str]) -> list[list[float]]:
    if config.EMBEDDING_PROVIDER == "local":
        try:
            return await asyncio.to_thread(_local_embeddings, texts)
        except Exception as exc:  # noqa: BLE001
            print(f"[RAG] local embedding unavailable: {type(exc).__name__}: {exc}")
            if not config.EMBEDDING_API_KEY:
                return []
    if not config.EMBEDDING_API_KEY:
        return []
    url = f"{config.EMBEDDING_BASE_URL}/embeddings"
    headers = {"Authorization": f"Bearer {config.EMBEDDING_API_KEY}"}
    async with httpx.AsyncClient(timeout=config.LLM_TIMEOUT) as client:
        response = await client.post(
            url, headers=headers,
            json={"model": config.EMBEDDING_MODEL, "input": texts},
        )
        response.raise_for_status()
        data = response.json().get("data", [])
        return [item["embedding"] for item in sorted(data, key=lambda item: item.get("index", 0))]


async def ensure_collection() -> bool:
    return await asyncio.to_thread(_ensure_collection)


def _ensure_collection() -> bool:
    client = _client()
    if client is None:
        return False
    collections = {item.name for item in client.get_collections().collections}
    if config.RAG_COLLECTION not in collections:
        client.create_collection(
            collection_name=config.RAG_COLLECTION,
            vectors_config=models.VectorParams(
                size=_embedding_dimension(),
                distance=models.Distance.COSINE,
            ),
        )
    return True


async def ingest_directory(directory: str | Path) -> dict[str, Any]:
    if not await ensure_collection():
        return {"enabled": False, "documents": 0, "chunks": 0}
    root = Path(directory)
    if not root.is_dir():
        return {"enabled": True, "documents": 0, "chunks": 0, "warning": "knowledge directory is missing"}
    files = [path for path in root.rglob("*") if path.suffix.lower() in {".md", ".txt", ".pdf"}]
    client = _client()
    total_chunks = 0
    indexed_documents = 0
    for path in files:
        try:
            chunks = _chunks(_read_file(path))
        except Exception as exc:
            print(f"[RAG] skipped {path.name}: {type(exc).__name__}: {exc}")
            continue
        if not chunks:
            continue
        source = str(path.resolve())
        points = []
        for start in range(0, len(chunks), 64):
            batch = chunks[start:start + 64]
            vectors = await _embeddings(batch)
            if len(vectors) != len(batch):
                raise RuntimeError("embedding response count did not match submitted chunks")
            for offset, (chunk, vector) in enumerate(zip(batch, vectors)):
                index = start + offset
                point_id = str(uuid.uuid5(uuid.NAMESPACE_URL, f"{source}:{index}"))
                points.append(models.PointStruct(
                    id=point_id, vector=vector,
                    payload={"source": source, "chunk": index, "text": chunk},
                ))
        client.delete(
            collection_name=config.RAG_COLLECTION,
            points_selector=models.FilterSelector(
                filter=models.Filter(must=[
                    models.FieldCondition(
                        key="source",
                        match=models.MatchValue(value=source),
                    )
                ])
            ),
        )
        client.upsert(collection_name=config.RAG_COLLECTION, points=points)
        total_chunks += len(chunks)
        indexed_documents += 1
    return {"enabled": True, "documents": indexed_documents, "chunks": total_chunks}


async def retrieve(question: str) -> str:
    if not vector_enabled():
        return await asyncio.to_thread(retrieve_local, question)

    try:
        if not await ensure_collection():
            return await asyncio.to_thread(retrieve_local, question)
        vectors = await _embeddings([question])
        if not vectors:
            return await asyncio.to_thread(retrieve_local, question)
        hits = (await asyncio.to_thread(
            _client().query_points,
            collection_name=config.RAG_COLLECTION,
            query=vectors[0],
            limit=config.RAG_TOP_K,
            with_payload=True,
        )).points
        answer = "\n\n".join(
            f"[来源: {hit.payload.get('source', '')}]\n{hit.payload.get('text', '')}"
            for hit in hits if hit.payload
        )
        return answer or await asyncio.to_thread(retrieve_local, question)
    except Exception as exc:  # RAG must never break the primary QA path
        print(f"[RAG] retrieval unavailable: {type(exc).__name__}: {exc}")
        return await asyncio.to_thread(retrieve_local, question)
