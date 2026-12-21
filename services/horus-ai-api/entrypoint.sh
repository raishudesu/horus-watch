#!/bin/sh
# Starts Ollama and pulls the configured model once (cached in the volume afterwards).
set -e
: "${HORUS_AI_MODEL:?HORUS_AI_MODEL is required, e.g. qwen3:4b}"

ollama serve &
server=$!
until ollama list >/dev/null 2>&1; do sleep 1; done

if ! ollama list | awk 'NR>1 {print $1}' | grep -qx "$HORUS_AI_MODEL"; then
  echo "Pulling model $HORUS_AI_MODEL ..."
  ollama pull "$HORUS_AI_MODEL"
fi

wait "$server"
