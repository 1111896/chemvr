#!/usr/bin/env bash
set -Eeuo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
curl --fail --silent --show-error -X POST \
  http://127.0.0.1:8090/api/rag/ingest
printf '\n'
