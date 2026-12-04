# Referências

## <a id="ordem-das-fontes"></a>Ordem das fontes
Quando duas fontes divergem, vale esta ordem. Uma divergência que afete comportamento vira pergunta em aberto, nunca uma escolha silenciosa.

1. Regulação: Resolução Conjunta nº 1 e instruções normativas do Banco Central, em especial o Manual de Monitoramento ([F20](#f20))
2. Manuais incorporados por essas normas (APIs, Monitoramento)
3. Especificação OpenAPI oficial da PCM ([F01](#f01))
4. Páginas funcionais da PCM no portal do Open Finance (campos, descarte, processamento, SLA)
5. FAQ e páginas de orientação
6. Decisões deste projeto (premissas, regras de produto e ADRs)

Uma decisão deste projeto **acrescenta** à regra oficial (uma validação a mais, um aviso antes do prazo), mas não a contraria. Afastar-se da regra oficial só com um ADR que diga o motivo; sem ADR, vale a oficial. Hoje não há nenhum desvio registrado.

A telemetria da POC é só estudo e não entra nessa ordem.

## Fontes usadas

Lidas em 22/11/2026, na versão vigente nessa data. Toda regra marcada `Oficial` em [regras de negócio](../01-requisitos/regras-de-negocio.md) cita uma fonte desta tabela. A versão de cada página do portal é a da leitura; o portal muda a cada release da PCM (ciclos A a D por ano, [F28](#f28)). Página publicada não prova vigência para uma instituição específica.

| ID | Fonte | Usada para |
|---|---|---|
| <a id="f01"></a>F01 | [OpenAPI "PCM-Openapi" — `PCM-current.openapi.yaml`, branch `feature/correct-paths`](https://github.com/OpenBanking-Brasil/pcm-specs/blob/feature/correct-paths/PCM-current.openapi.yaml), publicado na página "Telemetria v3.9.3" ([F03](#f03)). No `main` do mesmo repositório: `PCM-v390.openapi.yaml` | Endpoints de reporte, schemas, enums, respostas 200/207, status do reporte |
| <a id="f02"></a>F02 | [Visão Geral dos Campos da PCM (v18)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1845428237) | Matriz de campos por domínio e papel |
| <a id="f03"></a>F03 | [Documentação da API — PCM (v14)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1062109185) | O que é a PCM, envio assíncrono e "póstumo" |
| <a id="f04"></a>F04 | [Reporte (v56)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/37879861) | Modelos CLIENT e SERVER, `fapiInteractionId`, lote misto, janela de 7 dias |
| <a id="f05"></a>F05 | [Processamento (v12)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/37912631) | Conciliação, campos comparados, ciclo de status |
| <a id="f06"></a>F06 | [Reporte, Processamento e Divergências (v6)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/37945368) | Inconsistência absoluta e lógica |
| <a id="f07"></a>F07 | [FAQ — PCM (v8)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/45711395) | Escopo de APIs, nível de organização, versões depreciadas |
| <a id="f08"></a>F08 | [Reportes Não Pareados (v2)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212252161) | Faltante, percentual de pareamento, evidências |
| <a id="f09"></a>F09 | [Campos Obrigatórios e Opcionais — DC (v16)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1211760641) | Campos e obrigatoriedade do reporte privado |
| <a id="f10"></a>F10 | [Endpoints aceitos pela PCM (v16)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1069350926) | Lista de endpoints aceitos |
| <a id="f11"></a>F11 | [Manual de Integração (v14)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/37945515) | Autenticação, endereços, SINGLE em timeout |
| <a id="f12"></a>F12 | [Especificação Técnica (v8)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/37945356) | Definição de CLIENT e SERVER |
| <a id="f13"></a>F13 | [Regras de Descarte — DC (v4)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212383245) | Motivos de descarte |
| <a id="f14"></a>F14 | [Troubleshooting — PCM (v7)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/46170119) | Tipos de erro e formato das mensagens |
| <a id="f17"></a>F17 | [Reportes CIBA na PCM — Guia de Implementação (v3)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/2216984595) | Escopo futuro |
| <a id="f19"></a>F19 | [Release Notes (v31)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1118306305) | Mudanças de 2025 e 2026, nova definição de `processTimespan` (2026D) |
| <a id="f20"></a>F20 | [IN BCB nº 706, de 29/01/2026 (DOU de 02/02/2026) — Manual de Monitoramento v3.0](https://www.bcb.gov.br/estabilidadefinanceira/exibenormativo?tipo=Instru%C3%A7%C3%A3o%20Normativa%20BCB&numero=706) | Obrigação de reportar, SLA de envio, conformidade do `additionalInfo`, medidas, divulgação |
| <a id="f21"></a>F21 | [IN BCB nº 575, de 20/12/2024 — Manual de Monitoramento v2.0](https://www.bcb.gov.br/estabilidadefinanceira/exibenormativo?tipo=Instru%C3%A7%C3%A3o%20Normativa%20BCB&numero=575) (revogada pela 706) | Comparação com a versão anterior |
| <a id="f22"></a>F22 | [SLA de Envio de Reportes — 95% até 08:00 de D+1 (v6)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212186625) e [SLA — 99% até 7 dias (v6)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1506934785) | Fórmulas dos SLAs e tratamento do timeout |
| <a id="f23"></a>F23 | [Reportes Descartados (v4)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212088347) e [Qualidade de Dados (v3)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212219393) | Tickets e evidências |
| <a id="f25"></a>F25 | [Regras de Validação — SG (v6)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1212285004) | Regras condicionais de qualidade em `/token` |
| <a id="f28"></a>F28 | [Calendário de releases (v2)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/1157595137) | Ciclos de release da PCM |
| <a id="f31"></a>F31 | [Tempo de Resposta das APIs (v3, 24/03/2025, arquivada)](https://openfinancebrasil.atlassian.net/wiki/spaces/OF/pages/801996803), lida em 04/12/2026. **Vigência a confirmar** ([PA23](../07-gerenciamento/perguntas.md#pa23)) | P95 diário por endpoint, exclusão de 423, 429 e 529, valor da receptora nas APIs de Dados, conforme, tolerância de 20% e apuração mensal, painel com até 5 evidências |
| <a id="f32"></a>F32 | [Desempenho e Disponibilidade das APIs (rascunho, 27/05/2024)](https://openfinancebrasil.atlassian.net/wiki/spaces/DraftOF/pages/420446229), lida em 04/12/2026. **Rascunho; a confirmar** ([PA23](../07-gerenciamento/perguntas.md#pa23)) | Disponibilidade pontual por minuto, diária de 95%, longa de 99,5% em 90 dias, status 2XX, 408, 5XX e 422 |
| <a id="f33"></a>F33 | [Dashboard do Cidadão](https://dashboard.openfinancebrasil.org.br/), visto em 04/12/2026 | Referência de tela: sucesso e falha por transmissora, API, endpoint e status; ranking; tempo no ar de 90 dias por dia |
| <a id="f30"></a>F30 | [IN BCB nº 615/2025 — Manual de APIs 7.0](https://www.bcb.gov.br/content/estabilidadefinanceira/especialnor/IN615.pdf) (a mesma fonte F01 do Simulador). **Vigência a confirmar** ([PA23](../07-gerenciamento/perguntas.md#pa23)) | Timeout de 15 s e SLA de tempo de resposta por classe |

## <a id="contradicoes"></a>Contradições conhecidas entre fontes
Cada uma virou pergunta em [perguntas](../07-gerenciamento/perguntas.md). Até a confirmação com o Open Finance, vale a leitura conservadora abaixo, marcada como **a confirmar**.

| Tema | Fonte A | Fonte B | Vale até resposta |
|---|---|---|---|
| Tolerância da meta diária | 3 dias por mês ([F20](#f20)) | 4 em 30 dias e 10 em 90 dias ([F07](#f07)) | F20, a confirmar ([PA20](../07-gerenciamento/perguntas.md#pa20)) |
| Fuso do corte das 08:00 | Horário de Brasília ([F07](#f07)) | GMT ([F22](#f22)) | GMT, o mais restritivo, a confirmar ([PA21](../07-gerenciamento/perguntas.md#pa21)) |
| HTTP de item descartado | 207 ([F01](#f01)) | 400 nos exemplos ([F11](#f11)) | Tratar os dois como descarte, a confirmar ([PA22](../07-gerenciamento/perguntas.md#pa22)) |
| `fapiInteractionId` no CLIENT | Fora de `required` ([F01](#f01)) | Obrigatório ([F09](#f09)) | Obrigatório |
| Status no P95 do tempo de resposta | Só 2XX (Manual de APIs, [F30](#f30)) | Todos, exceto 423, 429 e 529 ([F31](#f31)) | F30, pela ordem das fontes, a confirmar ([PA23](../07-gerenciamento/perguntas.md#pa23)) |
| `timestamp` do SERVER | "Chamada disparada" ([F04](#f04)) | "Chamada recebida" ([F01](#f01)) | Recebida |

## Material interno
- Telemetria da POC: `src/OpenFinance.Telemetry.Ingestion`, `docs/arquitetura.md` e `docs/coletor.md` no repositório OpenToken (commit `d3fe839`)
- Padrão de documentação: repositório `open-finance-simulator`
