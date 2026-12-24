CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE IF NOT EXISTS faq_chunks (
    id text PRIMARY KEY,
    title text NOT NULL,
    content text NOT NULL,
    category text,
    source text,
    embedding vector(256) NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS faq_chunks_embedding_hnsw_idx
    ON faq_chunks
    USING hnsw (embedding vector_cosine_ops);
