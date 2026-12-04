# API de consulta e configuração

Relacionados: [ADR-008](../05-adr/ADR-008-api-atras-do-bff.md) · [contrato OpenAPI](../../openapi/validador-pcm.yaml) · [C2](c4/C2-conteineres.md) · [modelo de dados](../04-dados/modelo-de-dados.md) · [interface](../01-requisitos/interface.md)

As telas do Validador PCM ficam no **portal interno da instituição**, no back-office da plataforma ([PA10](../07-gerenciamento/perguntas.md#pa10)). O portal fala só com um **BFF único**, que fica na frente da API de cada módulo. O Validador PCM não tem tela própria: expõe esta API ao BFF. Os perfis (atendimento e engenharia) e a aprovação de mudanças são do BFF; o Validador PCM grava quem pediu, quem aprovou e por quê ([ADR-008](../05-adr/ADR-008-api-atras-do-bff.md)).

O contrato está em [`openapi/validador-pcm.yaml`](../../openapi/validador-pcm.yaml), em **OpenAPI 3.1**, com Swagger UI em `/swagger`. As rotas abaixo partiram dos pedidos do back-office: `T-01` a `T-11` valem para todos os módulos, e `P-01` a `P-10` são do Validador PCM. `P-11` (desempenho das transmissoras) nasceu da revisão de 04/12/2026; as rotas dele entram no OpenAPI na spec que as implementa. O que mudou em relação ao pedido está em [Decisões sobre o pedido](#decisoes).

## <a id="regras-gerais"></a>Regras gerais
| Regra | Como funciona | Pedido |
|---|---|---|
| Quem chama | Só o BFF, por **mTLS interno ou token de serviço**. O mecanismo depende do time de infra ([PA31](../07-gerenciamento/perguntas.md#pa31)). No ambiente local, um token de teste fixo. Sem a identidade do BFF, `401`; com outra identidade, `403`. | T-02 |
| Cabeçalhos em todo pedido | `X-Correlation-Id` (devolvido na resposta e propagado nos logs), `X-Usuario` (quem age) e `X-Perfil` (informativo: o Validador PCM grava, não autoriza por ele). | T-03 |
| Cabeçalhos nas escritas | `X-Motivo` (obrigatório), `X-Aprovador` e `X-Proposta-Id` (quando a mudança passou pela aprovação do BFF). Tudo vai para o `historico`, com o antes e o depois, na mesma transação da mudança ([RN80](../01-requisitos/regras-de-negocio.md#rn80)). Sem `X-Motivo`, `422`. | T-03 |
| Concorrência otimista | Todo item de configuração e toda ocorrência saem com `ETag`. Toda escrita sobre eles exige `If-Match`: `412` se a versão mudou, `428` sem o cabeçalho. | T-04 |
| Erros | `application/problem+json` (RFC 9457), com `errors[]` por campo no `422`. | T-05 |
| Listas | Paginação por cursor: `limite` (padrão 100, até 500) e `cursor` opaco; resposta `{ "itens": [], "proximoCursor": "..." }`, sem `proximoCursor` na última página. | T-06 |
| Tempo | UTC, ISO 8601 com milissegundos. Período `de` (incluso) e `ate` (excluso). Dia (`dia`) em `AAAA-MM-DD`, pelo corte oficial em GMT ([PA21](../07-gerenciamento/perguntas.md#pa21)). | T-07 |
| Privacidade | Pseudônimos (`documentHash`, `accountHash`) só no **corpo de um `POST` de consulta**, nunca na URL. O Validador PCM não registra o corpo dessas consultas em log. Nenhuma resposta traz documento, conta ou hash inteiro: só o prefixo de 8 caracteres ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)). | T-08 |
| Desempenho | Consulta por pseudônimo, `consentId` ou `fapiInteractionId`, numa janela de até 90 dias, em até 1 s no p95 ([RNF13](../01-requisitos/requisitos.md#rnf13)). | T-09 |
| Saúde | `GET /saude/vivo` (o processo responde) e `GET /saude/pronto` (ClickHouse e MongoDB acessíveis), fora de `/api/v1` e sem os cabeçalhos de usuário. | T-10 |
| Nomes | Nomes oficiais no JSON, como no [contrato de entrada](../01-requisitos/contrato-de-entrada.md): `role`, `fapiInteractionId`, `processTimespan`, `timeToFirstByte`, `statusCode`, `httpMethod`, `endpoint`, `clientOrgId`, `serverOrgId`, `additionalInfo`. Os campos próprios seguem os nomes do contrato. | T-11 |
| Estimativa | Todo valor estimado (reporte da contraparte, pareamento previsto, projeção) vem com `estimativa: true` ([PR06](../00-visao-geral/premissas.md#pr06)). | — |

## <a id="rotas"></a>Rotas
Base: `/api/v1`.

| Rota | O que devolve ou faz | Fonte | Regra | Pedido |
|---|---|---|---|---|
| `POST /chamadas/consultas` | Eventos medidos de **um** critério: `documentHashes[]`, `accountHashes[]`, `consentId` ou `fapiInteractionId`, com `de`, `ate` (até 90 dias, dentro da retenção), `role`, `limite`, `cursor` | `eventos_medicao` | [RNF13](../01-requisitos/requisitos.md#rnf13) | P-02 |
| `GET /chamadas/{fapiInteractionId}` | Investigação: medições dos dois papéis, item do lote do fornecedor, resposta da PCM oficial, resultados por validação, previsão de pareamento com os campos divergentes, reporte estimado da contraparte e ocorrências ligadas. `404` se não houver nada | `eventos_medicao`, `itens_reporte`, `respostas_oficiais`, `resultados_item`, `resultados_par`, `ocorrencias` | [RN41](../01-requisitos/regras-de-negocio.md#rn41) a [RN43](../01-requisitos/regras-de-negocio.md#rn43), [RN74](../01-requisitos/regras-de-negocio.md#rn74), [UC12](../01-requisitos/casos-de-uso/README.md#uc12) | P-03 |
| `GET /desempenho/transmissoras` | Por `mes` (padrão: o corrente): uma linha por transmissora com `organisationId`, `chamadas`, endpoints `conformes`, `dentroDaTolerancia` e `naoConformes`, `disponibilidadeDoMes`, `disponibilidadeLonga`, o pior `p95` com o `sla` dele, `limites` (`429`, `423`, `529`) e `situacao` (`provisorio` enquanto o mês não fecha) | `desempenho_minuto`, `desempenho_dia` | [RN48](../01-requisitos/regras-de-negocio.md#rn48) a [RN55](../01-requisitos/regras-de-negocio.md#rn55) | P-11 |
| `GET /desempenho/endpoints` | Por `mes` e `transmissora`: uma linha por `endpoint` + `httpMethod` + `apiVersion` com `situacaoDoMes`, `dias[]` (`dia`, `situacao`), `chamadas`, `disponibilidade`, `p95DoPiorDia`, `sla`, `frequencyClass` e `limites` | `desempenho_dia` | [RN54](../01-requisitos/regras-de-negocio.md#rn54) | P-11 |
| `GET /desempenho/dias` | Por `mes`, `transmissora`, `endpoint` e `httpMethod`: um item por dia com `chamadas`, `p95`, `sla`, `disponibilidade`, `situacao`, `erros`, `recusas` e `limites` | `desempenho_dia` | [RN51](../01-requisitos/regras-de-negocio.md#rn51) a [RN54](../01-requisitos/regras-de-negocio.md#rn54) | P-11 |
| `GET /desempenho/horas` | Por `dia`, `transmissora`, `endpoint` e `httpMethod`: 24 itens com `chamadas`, `erros`, `disponibilidade`, `p95` e `limites` | `desempenho_minuto` | [RN57](../01-requisitos/regras-de-negocio.md#rn57) | P-11 |
| `GET /desempenho/erros` | Por `de`, `ate`, `transmissora` e, opcionais, `endpoint` e `httpMethod`: erros e limites agrupados por `statusCode`, `errorCode` e `outcome`, com `ocorrencias`, `primeiraEm`, `ultimaEm` e `aindaAcontecendo` | `eventos_medicao` | [RN55](../01-requisitos/regras-de-negocio.md#rn55), [RN57](../01-requisitos/regras-de-negocio.md#rn57) | P-11 |
| `GET /desempenho/evidencias` | Por `dia`, `transmissora`, `endpoint`, `httpMethod` e um de `statusCode`, `errorCode`, `outcome` ou `lentas=true`: até 5 chamadas (`fapiInteractionId`, `timestamp`, `statusCode`, `outcome`, `processTimespan`, `attempt`, `correlationId`) | `eventos_medicao` | [RN58](../01-requisitos/regras-de-negocio.md#rn58) | P-11 |
| `GET /indicadores` | Por `dia`, `role`, `organizacao`, `endpoint`, `httpMethod` e `indicador`: `valor`, `metaInterna`, `metaOficial`, `cor`, `situacao` (`provisorio` ou `fechado`) e `marcaDagua` | `indicadores_dia`, `metas` | [RN60](../01-requisitos/regras-de-negocio.md#rn60) a [RN64](../01-requisitos/regras-de-negocio.md#rn64) | P-04 |
| `GET /prazos/hoje` | Tempo até as 08:00 (GMT) de D+1, eventos sem envio por endpoint e método, projeção do SLA D+1 e dias de tolerância usados no mês | `eventos_medicao`, `itens_reporte` | [RN20](../01-requisitos/regras-de-negocio.md#rn20), [RN23](../01-requisitos/regras-de-negocio.md#rn23) a [RN25](../01-requisitos/regras-de-negocio.md#rn25) | P-05 |
| `GET /ocorrencias` | Lista por `severidade`, `nivel`, `estado`, `validacao`, `role`, `organizacao`, `endpoint`, `dia` | `ocorrencias` | [RN70](../01-requisitos/regras-de-negocio.md#rn70) a [RN73](../01-requisitos/regras-de-negocio.md#rn73) | P-06 |
| `GET /ocorrencias/{ocorrenciaId}` | A ocorrência, com evidência e histórico, e `ETag` | `ocorrencias`, `historico` | [RN72](../01-requisitos/regras-de-negocio.md#rn72) | P-06 |
| `POST /ocorrencias/{ocorrenciaId}/transicoes` | Muda o estado (`para`), com `If-Match` e `X-Motivo`. Transição fora da máquina de estados: `409` | `ocorrencias`, `historico` | [RN72](../01-requisitos/regras-de-negocio.md#rn72) | P-06 |
| `GET /contrapartes` | Por participante, no período: volume, pareamento estimado e divergências abertas | `resultados_par`, `ocorrencias` | [RN45](../01-requisitos/regras-de-negocio.md#rn45) | P-07 |
| `GET /participantes` e `GET /participantes/{organisationId}` | Nome e papéis do cadastro alimentado pelo Diretório | `participantes` | [RN81](../01-requisitos/regras-de-negocio.md#rn81) | P-08 |
| `GET` e `PUT /metas` | Meta oficial (só leitura), meta interna e margem amarela por indicador. Meta interna mais frouxa que a oficial: `422` | `metas` | [RN61](../01-requisitos/regras-de-negocio.md#rn61) | P-09 |
| `GET` e `PUT /configuracao/antecedencias-de-alerta` | `antesDoCorteD1` (padrão 2 h) e `antesDoSetimoDia` (padrão 24 h) | `configuracao` | [RN23](../01-requisitos/regras-de-negocio.md#rn23) | P-09 |
| `GET` e `PUT /canais-alerta` | Destinos dos níveis amarelo e vermelho, só como referências ao cofre; o informativo fica só no painel | `canais_alerta` | [RN73](../01-requisitos/regras-de-negocio.md#rn73) | P-09 |
| `GET /versoes-regras`, `GET /versoes-regras/{versao}` e `POST /versoes-regras` | Versões de lista de endpoints aceitos, matriz de `additionalInfo`, tolerâncias e margem da marca d'água. O `POST` cria uma versão nova, nunca edita; o `If-Match` é o `ETag` da versão vigente | `versoes_regras` | [RN80](../01-requisitos/regras-de-negocio.md#rn80), [ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md) | P-09 |
| `GET /historico` | Mudanças por `cadastro` (`metas`, `antecedencias-de-alerta`, `canais-alerta`, `versoes-regras`, `ocorrencias`, `reprocessamentos`) | `historico` | [RN80](../01-requisitos/regras-de-negocio.md#rn80) | P-09 |
| `POST /reprocessamentos`, `GET /reprocessamentos` e `GET /reprocessamentos/{id}` | Pede o reprocessamento de `de`, `ate` e `versaoRegras`, com `X-Motivo` (`202` com o `id`); acompanha o progresso e o resumo do que abriu e fechou | `reprocessamentos` | [RN82](../01-requisitos/regras-de-negocio.md#rn82) | P-10 |

## <a id="modelo"></a>O que muda no modelo de dados (P-01)
- `eventos_medicao` passa a gravar `source`, `family`, `api_version`, `frequency_class`, `unknown_endpoint` e `account_hash`, que vêm do evento `chamada.capturada` ([contrato de entrada](../01-requisitos/contrato-de-entrada.md#chamada-capturada)).
- `consent_id` e `error_codes` passam a ser **colunas materializadas** de `additional_info_json`, calculadas na gravação.
- Índices bloom filter em `document_hash`, `account_hash` e `consent_id`, além do que já existia em `fapi_interaction_id`.
- `historico` grava `usuario`, `perfil`, `aprovador`, `propostaId`, `correlationId` e `motivo` em cada mudança.

Detalhes no [modelo de dados](../04-dados/modelo-de-dados.md#clickhouse).

## <a id="decisoes"></a>Decisões sobre o pedido
| Pedido | Decisão | O que mudou e por quê |
|---|---|---|
| T-01 a T-11 | **Aceito** | Como pedido. O mecanismo de autenticação (T-02) depende do time de infra ([PA31](../07-gerenciamento/perguntas.md#pa31)). |
| P-01 | **Aceito, ampliado** | Além de `account_hash`, `family` e `source`, o Validador PCM grava `api_version`, `frequency_class` e `unknown_endpoint`, que o contrato de envio do Coletor já manda; a classe de frequência dá o SLA do P95 de cada endpoint ([RN53](../01-requisitos/regras-de-negocio.md#rn53)). `account_hash` vem do contrato 0.5.0 do Coletor (pedido C-01 do back-office). Eventos com `source` = `carga` são guardados, mas não entram em conciliação, indicadores nem ocorrências ([RN09](../01-requisitos/regras-de-negocio.md#rn09)). |
| P-02 | **Aceito, com limite** | Um critério por consulta e janela de até 90 dias, que é a retenção dos eventos ([RNF08](../01-requisitos/requisitos.md#rnf08)); fora disso, `422`. A resposta inclui também `apiVersion` e `frequencyClass`. Nenhum hash inteiro volta na resposta. |
| P-03 | **Aceito** | Também traz o resultado de cada validação e marca o reporte da contraparte e a previsão com `estimativa: true`. |
| P-04, P-05, P-07, P-08 | **Aceito** | `GET /indicadores` ganha o filtro `role`. |
| P-06 | **Aceito, alterado** | A transição exige `If-Match` com o `ETag` da ocorrência, para dois analistas não mudarem o mesmo estado ao mesmo tempo. O motivo vem em `X-Motivo`, e não no corpo, para ter uma fonte só em toda escrita. A lista ganha o filtro `nivel`. |
| P-09 | **Aceito, alterado** | O motivo vem em `X-Motivo`. `PUT /canais-alerta` só aceita os níveis amarelo e vermelho: o informativo fica só no painel ([RN73](../01-requisitos/regras-de-negocio.md#rn73)). `POST /versoes-regras` cria uma versão e nunca edita a vigente. Ganhou também `GET /versoes-regras/{versao}`. |
| P-10 | **Aceito, alterado** | O motivo vem em `X-Motivo`, e não no corpo. Ganhou `GET /reprocessamentos` (lista). O `POST` responde `202`: o reprocessamento roda no worker. |
| P-11 | **Novo, do Validador PCM** | Rotas de desempenho das transmissoras ([UC13](../01-requisitos/casos-de-uso/README.md#uc13)), para a tela T27 do back-office. A transmissora é o `organisationId`; o BFF põe o nome. São da classe `agregado`, exceto `evidencias`, que é `tecnico`. |
| — | **Nada recusado** | — |

## Fora desta API
- **Ingestão:** o ingestor é outro contêiner, com outro contrato ([contrato de entrada](../01-requisitos/contrato-de-entrada.md)); o BFF não fala com ele.
- **Calcular pseudônimo:** o Validador PCM nunca lê a chave HMAC; o BFF manda o hash pronto ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).
- **Autorizar por perfil:** é do BFF ([ADR-008](../05-adr/ADR-008-api-atras-do-bff.md)).
