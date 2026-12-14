#!/usr/bin/env bash
set -Eeuo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

if [[ ! -f .env.docker ]]; then
  cp .env.docker.example .env.docker
  echo "Created .env.docker. Add LLM_API_KEY and EMBEDDING_API_KEY for cloud RAG."
fi

mkdir -p deploy/knowledge backend/data backend/models chemvr-springboot/data
docker compose config --quiet
docker compose up -d --build --wait --wait-timeout 300

echo "ChemVR WSL stack is starting."
echo "Teacher dashboard: http://localhost:8080/"
echo "Python health:     http://localhost:8090/health"
