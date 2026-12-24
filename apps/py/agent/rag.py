import json
import re
from dataclasses import dataclass
from pathlib import Path

from agent.features import cosine, featurize


@dataclass
class Hit:
    id: str
    title: str
    content: str
    score: float


class KnowledgeBase:
    def __init__(self, documents: list[dict]):
        self._documents = [
            {**document, "vector": featurize(f"{document['title']} {document['content']}")}
            for document in documents
        ]

    @classmethod
    def from_corpus(cls, path: Path) -> "KnowledgeBase":
        return cls(json.loads(path.read_text(encoding="utf-8")))

    def search(self, query: str, k: int = 3) -> list[Hit]:
        query_vector = featurize(query)
        tokens = [token for token in re.findall(r"\w+", query.lower()) if len(token) > 2]
        ranked = []
        for document in self._documents:
            haystack = f"{document['title']} {document['content']}".lower()
            overlap = 0.0
            if tokens:
                overlap = sum(token[:5] in haystack for token in tokens) / len(tokens)
            score = 0.4 * cosine(query_vector, document["vector"]) + 0.6 * overlap
            ranked.append(Hit(document["id"], document["title"], document["content"], score))
        ranked.sort(key=lambda hit: hit.score, reverse=True)
        return ranked[:k]
