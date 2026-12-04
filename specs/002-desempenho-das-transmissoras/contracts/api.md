# Contrato: API P-11 e investigação da chamada

Base `/api/v1`. A portaria, os erros e a paginação são os da spec 001. Toda resposta de desempenho traz `"base": "medicao-da-instituicao"` (RN49).

## Parâmetros e erros comuns
- **Formatos:** `mes` é `AAAA-MM`, `dia` é `AAAA-MM-DD`, `de` e `ate` são ISO 8601 com a janela até 90 dias, e `transmissora` é UUID.
- **Obrigatórios:** os parâmetros obrigatórios de cada rota estão na tabela abaixo.
- **Erro:** parâmetro ausente ou inválido dá `422`, com `errors[]`.
- **Situação de dia e de mês:**
  - `situacao`: `provisorio` (dia ou mês corrente, em UTC) ou `fechado`;
  - `situacaoDoTempo`: `conforme`, `dentro-da-tolerancia`, `nao-conforme` ou `sem-sla`;
  - `situacaoDaDisponibilidade`: `conforme` ou `nao-conforme`.
- **Limites:** `limites` é `{ "429": n, "423": n, "529": n, "202": n }`.

## Rotas
| Rota | Obrigatórios | Resposta |
|---|---|---|
| `GET /desempenho/transmissoras` | — (`mes` padrão: o corrente) | `{ base, mes, situacao, itens: [{ organisationId, chamadas, conformes, dentroDaTolerancia, naoConformes, disponibilidadeDoMes, disponibilidadeLonga, situacaoDaDisponibilidadeLonga, piorP95: { p95, sla, endpoint, httpMethod, versao } \| null, limites }] }`, com mais `naoConformes` primeiro |
| `GET /desempenho/endpoints` | `transmissora` | `{ base, mes, situacao, organisationId, itens: [{ endpoint, httpMethod, versao, frequencyClass, sla, chamadas, disponibilidade, p95DoPiorDia, situacaoDoMes, emRisco, validacoes, dias: [{ dia, situacaoDoTempo }], limites }] }`, com o pior primeiro |
| `GET /desempenho/dias` | `transmissora`, `endpoint`, `metodo`, `versao` | `{ base, mes, itens: [{ dia, situacao, chamadas, chamadasDoP95, p95, sla, situacaoDoTempo, disponibilidade, situacaoDaDisponibilidade, sucessos, erros, recusas, limites, validacoes }] }` |
| `GET /desempenho/horas` | `dia`, `transmissora`, `endpoint`, `metodo`, `versao` | `{ base, dia, itens: [24 × { hora, chamadas, erros, disponibilidade, p95, limites }] }` |
| `GET /desempenho/erros` | `de`, `ate`, `transmissora` (`endpoint` e `metodo` opcionais) | `{ base, itens: [{ tipo, statusCode, errorCode, outcome, ocorrencias, primeiraEm, ultimaEm, aindaAcontecendo }] }`, com mais ocorrências primeiro |
| `GET /desempenho/evidencias` | `dia`, `transmissora`, `endpoint`, `metodo` e um de `statusCode`, `errorCode`, `outcome` ou `lentas=true` | `{ base, itens: [≤ 5 × { fapiInteractionId, timestamp, statusCode, outcome, processTimespan, attempt, correlationId }] }` |
| `GET /chamadas/{fapiInteractionId}` | — | `{ fapiInteractionId, medicoes: [Medicao] }` dos últimos 90 dias, ou `404` |

`endpoint` vazio (`endpoint=`) pede o "endpoint desconhecido". O `versao` é o *major*, como `v2`.
