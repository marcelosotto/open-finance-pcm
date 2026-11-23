# Sequência de specs (Spec Kit)

Relacionados: [casos de uso](../01-requisitos/casos-de-uso/README.md) · [cenários Gherkin](../01-requisitos/gherkin/) · [insumo da constituição](insumo-da-constituicao.md)

**Antes de rodar:** aprovar os casos de uso da spec e resolver as pendências da coluna "Bloqueada por". As perguntas foram respondidas em 22/11/2026; o que sobra são confirmações de outras áreas ([pendências](perguntas.md#pendencias-por-responsavel)).

| # | Spec | Casos de uso | Cenários Gherkin | Depende de | Bloqueada por | Comando |
|---|---|---|---|---|---|---|
| 001 | `fundacao-e-ingestao` | [UC01](../01-requisitos/casos-de-uso/README.md#uc01) | recebimento-de-eventos | — | Nenhum para o ambiente local; o deploy em produção depende de [PA29](perguntas.md#pa29) e [PA30](perguntas.md#pa30) | `/speckit-specify Fundação e ingestão: monólito modular, CI com cobertura, docker compose local, ingestor próprio (HTTP, JSON gzip), Kafka (Redpanda local), consumidor em lote e tabelas brutas no ClickHouse. Usar docs/ e recebimento-de-eventos.feature. Nome curto: fundacao-e-ingestao` |
| 002 | `regras-e-validacao-de-item` | [UC02](../01-requisitos/casos-de-uso/README.md#uc02), [UC10](../01-requisitos/casos-de-uso/README.md#uc10) | validacao-de-campos | 001 | Forma de acesso do fornecedor ([PA25](perguntas.md#pa25)); a validação de item funciona com arquivos de exemplo | `/speckit-specify Regras versionadas e validação de item: lista de endpoints, matriz de additionalInfo, VAL-01 a VAL-23. Usar docs/ e validacao-de-campos.feature. Nome curto: regras-e-validacao-de-item` |
| 003 | `ocorrencias-e-alertas` | [UC08](../01-requisitos/casos-de-uso/README.md#uc08), [UC09](../01-requisitos/casos-de-uso/README.md#uc09) | alertas-e-tratamento | 002 | — | `/speckit-specify Ocorrências e alertas: agrupamento, estados, histórico e três níveis de alerta. Usar docs/ e alertas-e-tratamento.feature. Nome curto: ocorrencias-e-alertas` |
| 004 | `prazos-de-envio` | [UC03](../01-requisitos/casos-de-uso/README.md#uc03) | prazos-de-reporte | 003 | Confirmação de [PA20](perguntas.md#pa20) e [PA21](perguntas.md#pa21) (a spec usa a leitura conservadora) | `/speckit-specify Prazos de envio: corte de D+1, sétimo dia, projeção do SLA e tolerância do mês. Usar docs/ e prazos-de-reporte.feature. Nome curto: prazos-de-envio` |
| 005 | `janelas-e-conciliacao` | [UC04](../01-requisitos/casos-de-uso/README.md#uc04), [UC06](../01-requisitos/casos-de-uso/README.md#uc06) | pareamento-e-divergencias (conciliação) | 003 | — | `/speckit-specify Janelas com marca d'água, importador do fornecedor e conciliação entre medido e reportado (auditoria do fornecedor), e comparação com a resposta oficial. Usar docs/ e pareamento-e-divergencias.feature. Nome curto: janelas-e-conciliacao` |
| 006 | `estimativa-da-contraparte` | [UC05](../01-requisitos/casos-de-uso/README.md#uc05) | pareamento-e-divergencias (estimativa) | 005 | — | `/speckit-specify Estimativa da contraparte e previsão de pareamento: VAL-50 a VAL-58. Usar docs/ e pareamento-e-divergencias.feature. Nome curto: estimativa-da-contraparte` |
| 007 | `indicadores` | [UC07](../01-requisitos/casos-de-uso/README.md#uc07) | metricas-e-indicadores | 006 | [PA23](perguntas.md#pa23) | `/speckit-specify Indicadores com meta interna e oficial. Usar docs/ e metricas-e-indicadores.feature. Nome curto: indicadores` |
| 008 | `papel-server` | UC03 a UC07 no papel SERVER | os mesmos, cenários SERVER | 007 | Biblioteca SERVER instalada nas APIs que respondem; resposta do fornecedor sobre o lado SERVER ([PA25](perguntas.md#pa25)) | `/speckit-specify Papel SERVER: medição da biblioteca SERVER, faltante da instituição e p95 por classe. Usar docs/. Nome curto: papel-server` |
| 009 | `investigacao-e-reprocessamento` | [UC11](../01-requisitos/casos-de-uso/README.md#uc11), [UC12](../01-requisitos/casos-de-uso/README.md#uc12) | alertas-e-tratamento (reprocessar), api-de-consulta-e-configuracao | 005 | Autenticação do BFF ([PA31](perguntas.md#pa31)); no local, token de teste | `/speckit-specify Investigação por fapiInteractionId e reprocessamento por versão, com a API para o BFF do back-office (OpenAPI 3.1, ETag e If-Match, busca por pseudônimo). Usar docs/, docs/02-arquitetura/api.md e openapi/validador-pcm.yaml. Nome curto: investigacao-e-reprocessamento` |
| 010 | `menu-pcm` | Telas [UI01](../01-requisitos/interface.md#ui01) a [UI09](../01-requisitos/interface.md#ui09) | — | 009 | Guia de front-end da plataforma | `/speckit-specify Menu PCM no back-office comum. Usar docs/, interface.md e docs/08-front-end/README.md. Nome curto: menu-pcm` |

A leitura do status oficial ([RN47](../01-requisitos/regras-de-negocio.md#rn47)) e as famílias [adiadas](../01-requisitos/regras-de-negocio.md#adiados) ficam fora da sequência.

## Ciclo de cada spec
1. `/speckit-specify` da linha.
2. `/speckit-clarify`: resolver ambiguidades.
3. `/speckit-plan`: plano com o Constitution Check.
4. `/speckit-tasks`: tarefas, com testes antes da implementação.
5. `/speckit-analyze`: consistência entre spec, plano e tarefas.
6. `/speckit-implement`: implementação.
