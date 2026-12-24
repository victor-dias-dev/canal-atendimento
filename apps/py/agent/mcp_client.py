import os
import sys
from pathlib import Path

from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client


class CoreTools:
    """Consultas do core passam pelo servidor MCP. O agente não grava saldo."""

    def __init__(self) -> None:
        apps = Path(__file__).resolve().parents[1]
        env = os.environ.copy()
        env["PYTHONPATH"] = str(apps)
        env.setdefault("BFF_URL", "http://localhost:5080")
        env.setdefault("INTERNAL_KEY", "dev-internal-change-me")
        self._params = StdioServerParameters(
            command=sys.executable,
            args=["-m", "mcp_core"],
            cwd=str(apps),
            env=env,
        )

    async def call(self, name: str, arguments: dict | None = None) -> str:
        async with stdio_client(self._params) as (read, write):
            async with ClientSession(read, write) as session:
                await session.initialize()
                result = await session.call_tool(name, arguments or {})
                parts = []
                for block in result.content:
                    text = getattr(block, "text", None)
                    if text:
                        parts.append(text)
                return "\n".join(parts)
