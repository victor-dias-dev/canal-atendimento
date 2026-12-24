# Canal Atendimento

Referência open source de um canal financeiro orientado a segurança, com React, BFF em .NET 8, agente Python/LangGraph e ferramentas MCP somente leitura.

> **Aviso:** este projeto usa dados fictícios e não movimenta dinheiro real. A versão atual é uma referência executável, não um produto certificado para ambiente bancário.

## Princípio de segurança

O agente interpreta, consulta e cria propostas. Ele não valida senha, não decide alçada e não altera saldo. Autenticação, autorização, validação da proposta e execução ficam no BFF.

## Capacidades

- classificação de intenção treinada com exemplos rotulados;
- RAG local para FAQ, com citações e recusa por baixa similaridade;
- orquestração e fallback com LangGraph;
- servidor MCP próprio e somente leitura;
- propostas tipadas para PIX, lote de boletos, Open Finance, cartão e encerramento;
- JWT, senha transacional, alçada e proteção contra reexecução da mesma proposta;
- publicação opcional de operações autorizadas no RabbitMQ;
- testes em Python e xUnit;
- execução local ou com Docker Compose.

## Arquitetura

```mermaid
flowchart LR
  app[React] --> bff[BFF .NET]
  bff --> agent[Agente Python / LangGraph]
  agent --> rag[RAG local]
  agent --> mcp[MCP somente leitura]
  mcp --> bff
  bff --> core[Core fictício em memória]
  bff --> queue[RabbitMQ]
```

| Componente | Responsabilidade |
|---|---|
| `apps/web` | Interface React; renderiza respostas e propostas |
| `apps/bff` | Identidade, autorização, alçada, idempotência e execução fictícia |
| `apps/py/agent` | Classificação, RAG, orquestração e criação de propostas |
| `apps/py/mcp_core` | Consultas de extrato, boletos, chaves, tarifas e saldos |
| `data` | Corpus e datasets fictícios |
| `docs` | Material complementar e decisões do projeto |

## Início rápido com Docker

Requisitos: Docker Engine com Compose.

```bash
cp .env.example .env
docker compose up --build
```

No PowerShell:

```powershell
Copy-Item .env.example .env
docker compose up --build
```

Acesse:

- aplicação: http://localhost:8080;
- BFF: http://localhost:5080/health;
- agente: http://localhost:8000/health;
- RabbitMQ: http://localhost:15672.

Antes de expor qualquer porta, troque `JWT_KEY`, `INTERNAL_KEY` e as senhas no `.env`.

## Execução local

Requisitos: .NET SDK 8, Python 3.12 e Node.js 20 ou superior.

```bash
dotnet run --project apps/bff/Banco.Canal
```

```bash
cd apps/py
python -m venv .venv
# Windows: .venv\Scripts\activate
# Linux/macOS: source .venv/bin/activate
pip install -r requirements.txt
python -m training.train_intent
python -m agent
```

```bash
npm ci --prefix apps/web
npm run dev:web
```

A interface local abre em http://localhost:5173.

### Identidades exclusivamente demonstrativas

- `maria` / `demo`: gestora;
- `joao` / `demo`: operador;
- senha transacional: `2580`.

Não reutilize essas credenciais ou o armazenamento em memória fora da demonstração.

## Qualidade

```bash
dotnet test apps/bff/Banco.Canal.sln
cd apps/py
pip install -r requirements-dev.txt
ruff check .
python -m pytest --cov=agent
cd ../web
npm ci
npm run build
```

O CI executa build e testes das três stacks em cada pull request.

## Estado do RAG

O runtime atual lê `data/corpus.json`, gera vetores determinísticos de 256 dimensões e os mantém em memória. O PostgreSQL com pgvector está provisionado no Compose para a evolução da persistência, mas ainda não participa da busca. Consulte `SECURITY.md` antes de adaptar o projeto para dados reais.

## Caminho para produção

- provedor real de identidade e cofre de segredos;
- PostgreSQL para propostas, ledger, outbox e auditoria;
- pgvector ou outro índice vetorial persistente;
- idempotência persistente e controle de concorrência no banco;
- telemetria OpenTelemetry e alertas;
- criptografia, retenção e classificação de dados;
- revisão de ameaça, privacidade e conformidade;
- core financeiro real isolado do modelo.

## Contribuindo

Leia `CONTRIBUTING.md` e `SECURITY.md`. Mudanças de arquitetura devem incluir testes e documentação da decisão.

## Licença

Apache License 2.0. Consulte `LICENSE` e `NOTICE`.
