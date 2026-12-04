# Tasks: Desempenho das transmissoras

**Input**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/api.md](contracts/api.md)

**Tests**: obrigatórios (constituição VIII).

## Phase 1: Foundational (domínio)

- [x] T001 [P] Testes, em `tests/Pcm.Testes.Unidade/Desempenho/DominioTests.cs`, da classificação (R7, RN50, RN51), da posição do P95 (R3: 10.555 → 10.027; n = 30 → 29; n = 1 → 1), do SLA por classe (`alta` e `media-alta` = 1.500, `media` = 2.000, `baixa` = 4.000, outra = sem SLA), da disponibilidade (minuto, dia e longa) e da situação do dia e do mês (R6)
- [x] T002 [P] `src/Pcm.Dominio/Desempenho/Classificacao.cs`, `Percentil.cs` e `Sla.cs`
- [x] T003 `src/Pcm.Dominio/Desempenho/Disponibilidade.cs`, `Situacao.cs` e `Agregacao.cs` (ContagemDoMinuto → DiaDeDesempenho; dias → EndpointDoMes e TransmissoraDoMes; validações VAL-65 a VAL-68)
- [x] T004 Passos Reqnroll em `tests/Pcm.Testes.Aceitacao/Passos/DesempenhoPassos.cs` para `desempenho-das-transmissoras.feature`, no domínio (UC12 com a API em memória)

## Phase 2: US1 e US2 — cálculo e visões do mês, do endpoint e do dia (P1)

- [x] T005 Migração de `desempenho_dia` em `src/Pcm.Servico/Armazenamento/Migracoes.cs`, como no data-model
- [x] T006 `src/Pcm.Servico/Desempenho/CalculoDoDesempenho.cs`: a cada 30 s, recalcula os dias tocados (R4) com o SQL de contagem por minuto e o P95 (R2), nos dois níveis (R5), e grava em `desempenho_dia`
- [x] T007 `src/Pcm.Servico/Desempenho/LeituraDoDesempenho.cs`: dias do mês (mais 90 dias para a longa), horas, erros, evidências e chamada, com a interface `ILeituraDoDesempenho` e a versão em memória para os testes
- [x] T008 `src/Pcm.Servico/Desempenho/RotasDoDesempenho.cs`: `transmissoras`, `endpoints` e `dias`, com 422 por parâmetro e testes em `tests/Pcm.Testes.Unidade/Desempenho/RotasTests.cs`

## Phase 3: US3 — erros, evidências e chamada (P2)

- [x] T009 `horas`, `erros` (com `aindaAcontecendo` pelo `TimeProvider`), `evidencias` e `GET /chamadas/{fapiInteractionId}` nas rotas, com testes
- [x] T010 OpenAPI: as rotas P-11 e `GET /chamadas/{fapiInteractionId}` no `openapi/validador-pcm.yaml` (versão 0.3.0), com `x-classe`; e a cópia no back-office

## Phase 4: Integração e fechamento

- [x] T011 `tests/Pcm.Testes.Integracao/DesempenhoTests.cs`: eventos no ClickHouse, cálculo, conferência do P95 do SQL contra `Percentil` do domínio, reenvio sem mudar número e evento atrasado recalculando o dia
- [x] T012 Atualizar `docs/04-dados/modelo-de-dados.md` (sem `desempenho_minuto`, com `desempenho_dia` como no data-model) e `docs/07-gerenciamento/sequencia-de-specs.md` (002 feita)
- [x] T013 Portões verdes, conferência no ambiente local (quickstart) e commit no `main` local do PCM e do back-office, sem push

## Dependencies

T001 → T002 e T003 → T004 → T005 a T008 → T009 → T010 → T011 a T013.
