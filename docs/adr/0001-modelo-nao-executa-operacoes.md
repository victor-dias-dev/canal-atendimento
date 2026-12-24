# ADR 0001 — O modelo não executa operações financeiras

- Status: aceito
- Data: 2026-12-24

## Contexto

Modelos de linguagem produzem saídas probabilísticas e processam conteúdo potencialmente malicioso. Operações financeiras exigem autorização determinística, idempotência e auditoria.

## Decisão

O agente pode:

- classificar intenções;
- recuperar conteúdo;
- chamar ferramentas MCP de leitura;
- construir uma proposta tipada.

O BFF deve:

- autenticar e autorizar;
- validar a proposta e a senha transacional;
- aplicar saldo e alçada;
- impedir a reexecução da mesma proposta;
- chamar o core e registrar o resultado.

O catálogo MCP não oferece ferramentas de débito ou alteração cadastral.

## Consequências

- prompt injection não possui caminho direto para movimentar saldo;
- a interface precisa de uma etapa explícita de confirmação;
- propostas e resultados devem ser persistidos antes de uma implantação real;
- indisponibilidade do agente não pode contornar as regras do BFF.
