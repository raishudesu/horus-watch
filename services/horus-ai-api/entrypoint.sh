#!/bin/sh
# Starts Ollama and pulls the default model on first start (cached in the volume afterwards).
# Later models are downloaded and removed from the HORUS model settings, so a model the operator
# removed is not pulled again here; only an empty model store gets the default.
set -e
: "${HORUS_AI_MODEL:?HORUS_AI_MODEL is required, e.g. qwen3:4b}"

ollama serve &
server=$!
until ollama list >/dev/null 2>&1; do sleep 1; done

if [ "$(ollama list | awk 'NR>1' | wc -l)" -eq 0 ]; then
  echo "No models yet. Pulling default model $HORUS_AI_MODEL ..."
  ollama pull "$HORUS_AI_MODEL"
fi

wait "$server"
