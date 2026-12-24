import json
import os

import httpx
from mcp.server.fastmcp import FastMCP

mcp = FastMCP("core-empresas")


def snapshot() -> dict:
    response = httpx.get(
        f"{os.environ.get('BFF_URL', 'http://localhost:5080')}/internal/snapshot",
        headers={"X-Internal-Key": os.environ.get("INTERNAL_KEY", "dev-internal-change-me")},
        timeout=10,
    )
    response.raise_for_status()
    return response.json()


@mcp.tool()
def consultar_extrato(limit: int = 5) -> str:
    """Lançamentos recentes da conta empresa. Somente leitura."""
    return json.dumps(snapshot()["statement"][:limit], ensure_ascii=False)


@mcp.tool()
def listar_boletos() -> str:
    """Boletos em aberto que podem entrar num lote. Somente leitura."""
    return json.dumps(snapshot()["boletos"], ensure_ascii=False)


@mcp.tool()
def listar_chaves_pix() -> str:
    """Chaves PIX cadastradas da empresa. Somente leitura."""
    return json.dumps(snapshot()["pixKeys"], ensure_ascii=False)


@mcp.tool()
def consultar_tarifas() -> str:
    """Tarifas de PIX, boleto e TED. Somente leitura."""
    return json.dumps(snapshot()["fees"], ensure_ascii=False)


@mcp.tool()
def consultar_saldos() -> str:
    """Saldos e consentimentos Open Finance. Somente leitura."""
    return json.dumps(snapshot()["openFinanceLinks"], ensure_ascii=False)


if __name__ == "__main__":
    mcp.run()
