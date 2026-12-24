import json
import logging
import re
from typing import TypedDict

from agent.features import parse_amount_cents, parse_last4, parse_pix_key
from agent.intent_model import IntentModel
from agent.mcp_client import CoreTools
from agent.rag import KnowledgeBase

try:
    from langgraph.graph import END, StateGraph
except ImportError:  # pragma: no cover
    StateGraph = None
    END = None

logger = logging.getLogger(__name__)


class TurnState(TypedDict, total=False):
    message: str
    customer: dict
    intent: str
    confidence: float
    citations: list
    proposal: dict | None
    reply: str


class AssistantGraph:
    def __init__(
        self,
        model: IntentModel,
        knowledge: KnowledgeBase,
        tools: CoreTools,
        rag_min_score: float = 0.2,
    ):
        self.model = model
        self.knowledge = knowledge
        self.tools = tools
        self.rag_min_score = rag_min_score
        self._compiled = self._compile()

    async def run(self, message: str, customer: dict) -> dict:
        state = {"message": message, "customer": customer, "citations": [], "proposal": None}
        if self._compiled is not None:
            try:
                return await self._compiled.ainvoke(state)
            except Exception:
                logger.exception("Falha no LangGraph; executando fallback direto")
        intent, confidence = self.model.predict(message)
        state.update({"intent": intent, "confidence": confidence})
        return await self._dispatch(state)

    def _compile(self):
        if StateGraph is None:
            return None
        try:
            graph = StateGraph(TurnState)
            graph.add_node("classify", self._classify)
            graph.add_node("act", self._dispatch)
            graph.set_entry_point("classify")
            graph.add_edge("classify", "act")
            graph.add_edge("act", END)
            return graph.compile()
        except Exception:
            logger.exception("Falha ao compilar LangGraph; fallback direto habilitado")
            return None

    def _classify(self, state: dict) -> dict:
        intent, confidence = self.model.predict(state["message"])
        return {"intent": intent, "confidence": confidence}

    async def _dispatch(self, state: dict) -> dict:
        intent = state["intent"]
        handlers = {
            "faq_rag": self._faq,
            "pix_transfer": self._pix,
            "boleto_batch": self._boletos,
            "open_finance": self._open_finance,
            "card_block": self._card,
            "account_cancel": self._cancel,
            "statement": self._statement,
            "human_handoff": self._human,
        }
        handler = handlers.get(intent, self._unknown)
        result = await handler(state)
        result["intent"] = intent
        result["confidence"] = state["confidence"]
        return result

    async def _faq(self, state: dict) -> dict:
        hits = self.knowledge.search(state["message"])
        if not hits or hits[0].score < self.rag_min_score:
            return {
                "reply": (
                    "Não encontrei essa política na base do canal. "
                    "Posso ajudar com PIX, boleto, Open Finance, cartão ou extrato."
                ),
                "citations": [],
                "proposal": None,
            }
        citations = [{"id": hit.id, "title": hit.title, "score": round(hit.score, 3)} for hit in hits[:2]]
        return {
            "reply": f"{hits[0].content}\n\nFonte: {hits[0].title}.",
            "citations": citations,
            "proposal": None,
        }

    async def _pix(self, state: dict) -> dict:
        amount = parse_amount_cents(state["message"])
        key = parse_pix_key(state["message"])
        fees = json.loads(await self.tools.call("consultar_tarifas"))
        if amount is None or key is None:
            return {
                "reply": "Para montar o PIX preciso do valor e da chave. Exemplo: pix de 150 para maria@email.com.",
                "citations": [],
                "proposal": None,
            }
        return {
            "reply": (
                "Proposta de PIX pronta. Confira os dados no cartão e autorize "
                "com a senha transacional. Eu não debito a conta."
            ),
            "citations": [],
            "proposal": {
                "kind": "pix",
                "amountCents": amount,
                "pixKey": key,
                "recipientName": "Recebedor a confirmar no core",
                "feeCents": fees["pixCents"],
                "summary": f"PIX de {amount / 100:.2f} para {key}",
            },
        }

    async def _boletos(self, state: dict) -> dict:
        boletos = json.loads(await self.tools.call("listar_boletos"))
        source = "nfe_xml" if re.search(r"xml|nf-?e", state["message"], re.IGNORECASE) else "planilha"
        total = sum(item["amountCents"] for item in boletos)
        return {
            "reply": "Proposta de lote pronta. A emissão só acontece no core depois da sua autorização.",
            "citations": [],
            "proposal": {
                "kind": "boleto_batch",
                "amountCents": total,
                "count": len(boletos),
                "source": source,
                "feeCents": 0,
                "summary": f"{len(boletos)} boletos via {source}",
            },
        }

    async def _open_finance(self, state: dict) -> dict:
        links = json.loads(await self.tools.call("consultar_saldos"))
        amount = parse_amount_cents(state["message"]) or 0
        link = links[0]
        if link["consent"] != "active":
            return {
                "reply": (
                    f"O vínculo com {link['institution']} ainda não tem consentimento. "
                    "Autorize o Open Finance na tela antes de transferir."
                ),
                "citations": [],
                "proposal": {
                    "kind": "open_finance",
                    "amountCents": amount,
                    "institution": link["institution"],
                    "consent": link["consent"],
                    "summary": "Consentimento necessário",
                },
            }
        return {
            "reply": (
                f"Proposta de transferência Open Finance a partir de {link['institution']}. "
                "A liquidação fica no core."
            ),
            "citations": [],
            "proposal": {
                "kind": "open_finance",
                "amountCents": amount,
                "institution": link["institution"],
                "consent": link["consent"],
                "feeCents": 0,
                "summary": f"Open Finance {link['institution']}",
            },
        }

    async def _card(self, state: dict) -> dict:
        last4 = parse_last4(state["message"]) or "4321"
        return {
            "reply": f"Proposta para bloquear o cartão final {last4}. O bloqueio só vale depois da senha transacional.",
            "citations": [],
            "proposal": {
                "kind": "card_block",
                "amountCents": 0,
                "last4": last4,
                "summary": f"Bloquear cartão {last4}",
            },
        }

    async def _cancel(self, state: dict) -> dict:
        return {
            "reply": (
                "Posso abrir o pedido de encerramento. A conta não é cancelada por esta mensagem: "
                "um gestor precisa autorizar na tela."
            ),
            "citations": [],
            "proposal": {
                "kind": "account_cancel",
                "amountCents": 0,
                "checklist": ["saldo zerado", "cartões bloqueados", "chaves PIX removidas"],
                "summary": "Pedido de encerramento",
            },
        }

    async def _statement(self, state: dict) -> dict:
        rows = json.loads(await self.tools.call("consultar_extrato", {"limit": 3}))
        lines = [f"- {row['description']}: {row['amountCents'] / 100:.2f}" for row in rows]
        return {"reply": "Últimos lançamentos:\n" + "\n".join(lines), "citations": [], "proposal": None}

    async def _human(self, state: dict) -> dict:
        return {
            "reply": (
                "Vou encaminhar você para um especialista. "
                "O assistente não segue com operação enquanto a fila humana não assume."
            ),
            "citations": [],
            "proposal": None,
        }

    async def _unknown(self, state: dict) -> dict:
        return {
            "reply": (
                "Posso consultar uma política, montar um PIX, um lote de boletos, "
                "uma transferência Open Finance, bloquear cartão ou pedir encerramento."
            ),
            "citations": [],
            "proposal": None,
        }
