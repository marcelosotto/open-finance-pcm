# Feature Specification: Ocorrências e alertas

**Feature Branch**: `main` · **Created**: 2026-12-04 · **Status**: Draft

**Input**: "Ocorrências e alertas: agrupamento, estados, histórico e três níveis de alerta, começando pelas validações de desempenho VAL-65 a VAL-69. Usar docs/ e alertas-e-tratamento.feature. Nome curto: ocorrencias-e-alertas"

**Fontes**: [UC08](../../docs/01-requisitos/casos-de-uso/README.md#uc08), [UC09](../../docs/01-requisitos/casos-de-uso/README.md#uc09) · RN70 a RN73 · VAL-65 a VAL-68 · [API P-06](../../docs/02-arquitetura/api.md) · [alertas-e-tratamento.feature](../../docs/01-requisitos/gherkin/alertas-e-tratamento.feature)

## Clarifications

### Session 2026-12-04
- Q: Como conciliar "uma ocorrência por validação, organização, endpoint, método e dia" (RN70) com "a falha que volta no dia seguinte reabre a ocorrência" (RN72 e o cenário)? → A: A chave é validação + organização + endpoint + método + versão da API. A ocorrência guarda os dias com falha, a contagem por dia e o último dia. A falha num dia novo entra na mesma ocorrência; se ela estava resolvida, reabre. Assim o "agrupar na mesma janela" e o "reabrir" valem juntos.
- Q: Qual a severidade das validações de desempenho (RN71)? → A: VAL-65, VAL-67 e VAL-68 são **críticas**: o dia (ou os 90 dias) já descumpre a meta oficial. VAL-66 (mês em risco) é **alta**: passa do aviso interno antes da meta oficial.
- Q: E a VAL-69 (limites acima da meta interna)? → A: Fica para a spec 004, que traz as metas internas versionadas.
- Q: Para onde vai o alerta no ambiente local? → A: Os destinos são webhooks configurados (chat do time, ferramenta de incidentes, conformidade), só como referências. Sem webhook configurado, o alerta fica só no painel (na ocorrência); nada é enviado para fora.
- Q: Quando o sistema encerra sozinho? → A: `RESOLVIDA_POR_DADO_ATRASADO` quando, depois do recálculo, nenhum dia da ocorrência continua com a falha (o dado atrasado consertou o número). `SUPERADA_POR_NOVA_VERSAO` é da spec 009 (reprocessamento).

## User Scenarios & Testing

### User Story 1 - Cada falha vira uma ocorrência com dono e destino (P1)
Júlia e Helena veem uma lista de ocorrências: validação, banco, endpoint, severidade, nível, estado, dias com falha, contagem e até 5 chamadas de exemplo.

**Acceptance Scenarios**:
1. **Given** 300 itens do dia com a mesma falha no mesmo endpoint e método, **When** as ocorrências são avaliadas, **Then** há uma ocorrência com contagem 300 e até 5 `fapiInteractionId` (RN70).
2. **Given** um dia não conforme (VAL-65) ou com disponibilidade abaixo de 95% (VAL-67), um mês em risco (VAL-66) ou os 90 dias abaixo de 99,5% (VAL-68) no desempenho, **When** o worker avalia, **Then** a ocorrência da validação abre com a severidade da clarificação.
3. **Given** uma ocorrência aberta cujos dias deixam de falhar depois do recálculo, **When** o worker avalia, **Then** ela fecha como `RESOLVIDA_POR_DADO_ATRASADO`.

### User Story 2 - Tratar a ocorrência (P1)
Helena assume, resolve, aceita o risco ou marca falso positivo, sempre com motivo; o histórico guarda autor, data, motivo, antes e depois.

**Acceptance Scenarios**:
1. **Given** uma ocorrência aberta, **When** Helena tenta marcá-la como `ACEITA` sem motivo, **Then** a mudança é recusada (RN72).
2. **Given** uma ocorrência `RESOLVIDA`, **When** a mesma falha aparece no dia seguinte, **Then** ela volta a `ABERTA` com a nova evidência (RN72).
3. **Given** uma transição fora da máquina de estados, **When** é pedida, **Then** a resposta é `409`; com versão antiga, `412`; sem `If-Match`, `428`.

### User Story 3 - Alertar sem ruído (P2)
**Acceptance Scenarios**:
1. **Given** uma ocorrência de severidade baixa, média, alta ou crítica, **When** o Validador PCM alerta, **Then** o alerta vai ao painel; ao chat do time nas médias e altas; ao chat, à ferramenta de incidentes e à conformidade nas críticas (RN73).
2. **Given** uma ocorrência crítica aberta que já alertou, **When** a falha aparece de novo, **Then** nenhum alerta novo sai e a contagem aumenta (RN73).

### Edge Cases
- Ocorrência fechada pelo usuário (`ACEITA`, `FALSO_POSITIVO`) não reabre com a falha de um dia já coberto; reabre só com um dia novo.
- Webhook fora do ar: a ocorrência registra a falha do envio e tenta de novo na próxima avaliação.
- Filtro de lista inválido: `422`.

## Requirements

- **FR-001**: O domínio MUST transformar falhas (validação, versão da regra, organização, endpoint, método, versão da API, dia, quantidade, evidências) em ocorrências pela chave da clarificação, com a contagem por dia e até 5 evidências (RN70).
- **FR-002**: A severidade MUST seguir RN71 e a clarificação; o nível do alerta: baixa → informativo; média e alta → amarelo; crítica → vermelho (RN73).
- **FR-003**: Os estados MUST seguir RN72: `ABERTA` → `EM_TRATAMENTO` → `RESOLVIDA`, `ACEITA` ou `FALSO_POSITIVO`; o sistema encerra como `RESOLVIDA_POR_DADO_ATRASADO`; reabre com a falha de um dia novo. Toda mudança MUST exigir motivo e ficar no histórico.
- **FR-004**: O worker MUST avaliar as ocorrências de desempenho a cada minuto, a partir de `desempenho_dia` (VAL-65 a VAL-68), buscando as evidências da spec 002.
- **FR-005**: O alerta MUST sair uma vez por abertura (ou reabertura), pelos destinos do nível, e ficar registrado na ocorrência; destino sem webhook configurado não é chamado.
- **FR-006**: A API MUST oferecer `GET /api/v1/ocorrencias` (filtros do contrato, cursor), `GET /api/v1/ocorrencias/{id}` (com `ETag` e histórico) e `POST /api/v1/ocorrencias/{id}/transicoes` (`If-Match`, `X-Motivo`; `409`, `412`, `428`, `422` sem motivo), como em P-06.
- **FR-007**: As ocorrências e o histórico MUST ficar no MongoDB (`ocorrencias`, `historico`).

## Success Criteria
- **SC-001**: Um dia não conforme vira ocorrência crítica em até 2 minutos depois do cálculo do desempenho.
- **SC-002**: Uma ocorrência aberta não gera mais de um alerta, por mais que a falha se repita.
- **SC-003**: Toda mudança de estado aparece no histórico com autor, motivo, antes e depois.

## Assumptions
- Os cenários de `alertas-e-tratamento.feature` de outras specs (RN74 da 007; metas e lista de endpoints da 004; reprocessamento da 009) ficam marcados e pulados com o motivo.
- O papel é sempre `CLIENT` nesta spec.
