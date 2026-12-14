"""RAG administration endpoints."""
from fastapi import APIRouter

from .. import config
from ..services import rag

router = APIRouter(prefix="/api/rag", tags=["rag"])


@router.get("/status")
async def status():
    return {
        "enabled": rag.enabled(),
        "mode": "vector-configured" if rag.vector_enabled() else ("local-documents" if rag.local_documents() else "off"),
        "embeddingConfigured": config.EMBEDDING_CONFIGURED,
        "embeddingProvider": config.EMBEDDING_PROVIDER,
        "embeddingModel": (
            config.LOCAL_EMBEDDING_MODEL
            if config.EMBEDDING_PROVIDER == "local"
            else config.EMBEDDING_MODEL
        ),
        "qdrantConfigured": bool(config.QDRANT_URL),
        "collection": config.RAG_COLLECTION,
        "documentsDir": str(config.RAG_DOCUMENTS_DIR),
    }


@router.post("/ingest")
async def ingest():
    return await rag.ingest_directory(config.RAG_DOCUMENTS_DIR)
