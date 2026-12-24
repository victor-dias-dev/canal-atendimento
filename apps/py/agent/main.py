import json
import os
from pathlib import Path

from fastapi import FastAPI
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field

from agent.graph import AssistantGraph
from agent.intent_model import IntentModel
from agent.mcp_client import CoreTools
from agent.rag import KnowledgeBase

ROOT = Path(__file__).resolve().parents[3]
MODEL_PATH = ROOT / "models" / "intent.json"
app = FastAPI(
    title="Agente do canal",
    version="0.2.0",
    description="Orquestrador de referência: classifica, consulta e cria propostas sem executar operações.",
)
graph = AssistantGraph(
    IntentModel.load(MODEL_PATH),
    KnowledgeBase.from_corpus(ROOT / "data" / "corpus.json"),
    CoreTools(),
    rag_min_score=float(os.getenv("RAG_MIN_SCORE", "0.20")),
)


class TurnIn(BaseModel):
    message: str = Field(min_length=1, max_length=4_000)
    customer: dict = Field(default_factory=dict)


@app.get("/health")
def health():
    return {"ok": True, "service": "agent"}


@app.post("/turn")
async def turn(body: TurnIn):
    return await graph.run(body.message, body.customer)


@app.post("/turn/stream")
async def turn_stream(body: TurnIn):
    result = await graph.run(body.message, body.customer)

    async def events():
        meta = {
            "reply": result["reply"],
            "intent": result["intent"],
            "confidence": result["confidence"],
            "citations": result["citations"],
            "proposal": result["proposal"],
        }
        yield f"event: meta\ndata: {json.dumps(meta, ensure_ascii=False)}\n\n"
        for word in result["reply"].split(" "):
            yield f"event: token\ndata: {json.dumps({'text': word + ' '}, ensure_ascii=False)}\n\n"
        yield "event: done\ndata: {\"ok\": true}\n\n"

    return StreamingResponse(events(), media_type="text/event-stream")
