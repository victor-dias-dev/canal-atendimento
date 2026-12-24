# Contribuindo

Obrigado por considerar uma contribuição ao Canal Atendimento.

## Preparação

Requisitos:

- .NET SDK 8;
- Python 3.12;
- Node.js 20 ou superior;
- Docker, para PostgreSQL/pgvector e RabbitMQ.

Copie `.env.example` para `.env`, use apenas credenciais locais e nunca envie segredos ao repositório.

## Fluxo de desenvolvimento

1. Abra uma issue descrevendo problema, motivação e proposta.
2. Crie uma branch a partir de `main`.
3. Faça mudanças pequenas e focadas.
4. Adicione ou atualize testes.
5. Execute todas as verificações locais.
6. Abra um pull request explicando riscos, decisões e evidências de teste.

```bash
dotnet test apps/bff/Banco.Canal.sln
cd apps/py && python -m pytest
npm ci --prefix apps/web && npm run build --prefix apps/web
```

## Regras de segurança

- O agente pode consultar e propor; não pode autorizar uma operação financeira.
- Senhas, tokens, dados pessoais e segredos não podem aparecer em prompts, logs ou fixtures.
- Novas ferramentas MCP devem ser somente leitura por padrão e seguir o princípio do menor privilégio.
- Toda operação mutável deve ter autorização determinística, auditoria e idempotência.
- Não use dados reais de clientes nos exemplos ou testes.

## Padrão das mudanças

- C#: nullable habilitado, endpoints finos e regras testáveis fora da camada HTTP.
- Python: type hints, validação com Pydantic e funções pequenas.
- TypeScript: modo estrito e contratos explícitos.
- Documente decisões arquiteturais relevantes em `docs/adr`.

Ao contribuir, você concorda que sua contribuição será licenciada sob a Apache License 2.0.
