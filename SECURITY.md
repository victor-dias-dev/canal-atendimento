# Política de segurança

## Escopo

Este repositório é uma referência educacional. Ele não deve ser conectado a contas, credenciais, dados ou sistemas bancários reais sem uma revisão completa de segurança e conformidade.

## Reportando uma vulnerabilidade

Não publique vulnerabilidades exploráveis em issues. Envie um relato privado ao mantenedor do projeto contendo:

- versão ou commit afetado;
- impacto esperado;
- passos mínimos para reprodução;
- sugestão de correção, quando disponível.

Defina um canal privado de segurança na página do repositório antes da primeira publicação.

## Modelo de confiança

- Saídas do modelo e documentos recuperados são dados não confiáveis.
- O BFF é a fronteira de autorização e execução.
- O servidor MCP é somente leitura.
- Senha transacional, alçada e idempotência não dependem do LLM.
- Segredos devem vir de variáveis de ambiente ou de um cofre de segredos.

## Limitações conhecidas

A versão de demonstração usa usuários, senhas e estado em memória. Ela não oferece persistência transacional, cofre de segredos, gestão real de identidades, trilha de auditoria imutável nem integração com um core financeiro. Essas limitações impedem uso em produção.

## Versões suportadas

Enquanto o projeto estiver abaixo da versão 1.0, apenas a versão mais recente da branch `main` receberá correções de segurança.
