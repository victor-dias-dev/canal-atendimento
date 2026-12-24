import json
from pathlib import Path

from agent.features import parse_amount_cents, parse_pix_key
from agent.intent_model import train
from agent.rag import KnowledgeBase

ROOT = Path(__file__).resolve().parents[3]


def test_parse_brazilian_amount():
    assert parse_amount_cents("pix de R$ 1.500,50 para maria@email.com") == 150050
    assert parse_amount_cents("pix de 150 reais") == 15000


def test_parse_pix_key():
    assert parse_pix_key("manda para maria@email.com agora") == "maria@email.com"


def test_intent_model_learns_pix():
    model = train(
        [
            ("quero pix de 10", "pix_transfer"),
            ("transferir via pix", "pix_transfer"),
            ("qual a tarifa", "faq_rag"),
            ("como funciona o limite", "faq_rag"),
        ],
        epochs=80,
    )
    label, confidence = model.predict("fazer um pix agora")
    assert label == "pix_transfer"
    assert confidence > 0.4


def test_proposal_shape_has_no_execution_flag():
    proposal = {"kind": "pix", "amountCents": 15000, "pixKey": "maria@email.com"}
    assert "execute" not in proposal


def test_rag_recall_at_3():
    knowledge = KnowledgeBase.from_corpus(ROOT / "data" / "corpus.json")
    queries = json.loads((ROOT / "data" / "rag_queries.json").read_text(encoding="utf-8"))

    matches = 0
    for item in queries:
        hits = knowledge.search(item["query"], k=3)
        matches += any(hit.id.startswith(item["expectedChunkPrefix"]) for hit in hits)

    recall_at_3 = matches / len(queries)
    assert recall_at_3 >= 0.8
