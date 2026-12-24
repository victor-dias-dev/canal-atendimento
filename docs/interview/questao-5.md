# Questão 5 — Como o classificador diferenciava a pergunta de transação?

Eu treinei o classificador de intenção por fine-tuning e acompanhei o treinamento com Recall@k, avaliando os resultados em top 3 e top 5. Esse classificador identificava se a mensagem do cliente era uma pergunta ou uma solicitação transacional e, a partir dessa classificação, direcionava a mensagem para o fluxo adequado.
