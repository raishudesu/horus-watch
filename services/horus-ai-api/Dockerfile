ARG OLLAMA_VERSION=latest
FROM ollama/ollama:${OLLAMA_VERSION}
COPY entrypoint.sh /usr/local/bin/horus-ai-entrypoint.sh
# Model weights live in the /root/.ollama volume, never in the image.
ENTRYPOINT ["/bin/sh", "/usr/local/bin/horus-ai-entrypoint.sh"]
