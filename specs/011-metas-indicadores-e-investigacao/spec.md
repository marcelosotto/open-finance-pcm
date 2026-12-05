# Feature Specification: Metas, indicadores e investigação do desempenho

**Feature Branch**: `main` · **Created**: 2026-12-04 · **Status**: Implementada

**Input**: pedido do usuário em 04/12/2026: fazer as telas T23 (investigar chamada), T25 (regras e metas) e T20 (visão geral) com o que não depende do lote do fornecedor (PA25).

**Fontes**: RN60, RN61, RN64 · VAL-69 · UC12 · [API](../../docs/02-arquitetura/api.md) P-03, P-04 e P-09.

## Clarifications
### Session 2026-12-04
- Q: Esta spec não está na sequência; o que ela antecipa? → A: A parte de desempenho das specs 004 (metas e VAL-69), 008 (indicadores) e 009 (investigação da chamada). A parte do reporte dessas specs continua esperando o lote (PA25).
- Q: Quais indicadores têm meta agora? → A: Disponibilidade do dia (oficial 95%, interna padrão 98%), disponibilidade de 90 dias (oficial 99,5%, interna 99,7%), chamadas com sucesso (sem oficial, interna 95%) e limites recebidos no dia (429 + 423 + 529, sem oficial, interna 50).
- Q: Cor? → A: Verde dentro da meta interna; amarelo entre a interna e a oficial (ou fora da interna, quando não há oficial); vermelho além da oficial (RN61).
- Q: VAL-69? → A: Limites da transmissora no dia acima da meta interna; severidade alta; agregada, sem evidência.

## Requirements
- **FR-001**: `GET /api/v1/metas` devolve as metas com a oficial, a interna, o nome e o sentido, com `ETag`; `PUT /api/v1/metas` muda as internas com `If-Match` e `X-Motivo`, recusa (422) a interna mais frouxa que a oficial (RN61, PR01) e guarda o antes e o depois no histórico.
- **FR-002**: `GET /api/v1/indicadores?dia=` devolve, por transmissora, os quatro indicadores do dia com a meta interna, a oficial, a cor, a situação (provisório no dia corrente, RN64) e a etiqueta da medição da instituição; filtra por `organizacao` e `indicador`.
- **FR-003**: A avaliação das ocorrências aponta a VAL-69 com a meta interna vigente; mudar a meta reavalia na rodada seguinte.
- **FR-004**: `GET /api/v1/chamadas/{fapiInteractionId}` traz também as ocorrências que têm a chamada entre as evidências.

## Success Criteria
- **SC-001**: Mudar a meta interna muda a cor dos indicadores e a VAL-69 em até 1 minuto.
- **SC-002**: Uma chamada de exemplo de uma ocorrência leva de volta à ocorrência na investigação.
