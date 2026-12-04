# Modelo de dados (MER)

Relacionados: [modelo de domínio](../03-design/classes/modelo-de-dominio.md) · [ADR-001](../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md) · [ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md) · [ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)

ClickHouse para volume e MongoDB para estado ([PA13](../07-gerenciamento/perguntas.md#pa13)). Em produção, o ClickHouse é gerenciado no modelo BYOC, com um banco por módulo; as tabelas do Validador PCM ficam no banco dele, com partição mensal e TTL pela retenção ([PA18](../07-gerenciamento/perguntas.md#pa18)). As tabelas, coleções e chaves abaixo são proposta. A retenção segue [PA08](../07-gerenciamento/perguntas.md#pa08), pendente do jurídico: log de ingestão (Kafka) 30 dias, eventos e resultados por item 90 dias, divergências, ocorrências e indicadores 13 meses.

## Diagrama entidade-relacionamento

```mermaid
erDiagram
  PARTICIPANTE ||--o{ EVENTO_MEDICAO : "contraparte"
  PARTICIPANTE ||--o{ ITEM_REPORTE : "contraparte"
  LOTE_REPORTE ||--|{ ITEM_REPORTE : "contém"
  LOTE_REPORTE ||--o| RESPOSTA_OFICIAL : "recebe"
  RESPOSTA_OFICIAL ||--|{ RESPOSTA_ITEM : "por item"
  ITEM_REPORTE ||--o{ RESULTADO_ITEM : "validado em"
  JANELA ||--o{ RESULTADO_PAR : "fecha"
  EVENTO_MEDICAO }o--o| RESULTADO_PAR : "chave"
  ITEM_REPORTE }o--o| RESULTADO_PAR : "chave"
  VERSAO_REGRAS ||--|{ VALIDACAO : "define"
  VALIDACAO ||--o{ RESULTADO_ITEM : "gera"
  VALIDACAO ||--o{ RESULTADO_PAR : "gera"
  VALIDACAO ||--o{ OCORRENCIA : "agrupa"
  OCORRENCIA ||--|{ HISTORICO_OCORRENCIA : "registra"
  PARTICIPANTE ||--o{ INDICADOR_DIA : "medido"

  EVENTO_MEDICAO {
    uuid event_id PK
    uuid fapi_interaction_id
    uuid received_fapi_interaction_id
    string role "CLIENT ou SERVER"
    string producer "instancia e versao da biblioteca"
    string source "trafego, coleta ou carga"
    datetime64 timestamp
    float64 process_timespan
    float64 time_to_first_byte
    string http_method
    string endpoint
    bool unknown_endpoint
    string family
    string api_version
    string frequency_class
    string endpoint_uri_prefix
    uint16 status_code "vazio sem resposta"
    string outcome
    string status_origin
    uint8 attempt
    uuid client_org_id
    uuid client_ss_id
    uuid server_org_id
    string additional_info_json "objeto como chegou"
    string consent_id "materializada de additionalInfo"
    string error_codes "materializada de additionalInfo"
    string document_hash
    string account_hash "vazio ate o Coletor 0.5.0"
    string hmac_key_version
    datetime64 received_at
  }
  ITEM_REPORTE {
    uuid batch_id FK
    uint16 posicao
    uuid fapi_interaction_id
    string role
    string endpoint
    string http_method
    uint16 status_code
    datetime64 timestamp
    float64 process_timespan
    uuid client_org_id
    uuid server_org_id
    uuid client_ss_id
    string endpoint_uri_prefix
    string correlation_id
    string additional_info_json
  }
  LOTE_REPORTE {
    uuid batch_id PK
    datetime64 scheduled_send_at
    datetime64 sent_at
    uint16 itens
  }
  RESPOSTA_OFICIAL {
    uuid batch_id PK
    uint16 status_http
    datetime64 recebida_em
  }
  RESPOSTA_ITEM {
    uuid batch_id FK
    uint16 posicao
    string status "ACCEPTED ou DISCARDED"
    uuid report_id
    string mensagem
  }
  RESULTADO_ITEM {
    uuid batch_id FK
    uint16 posicao
    string validacao
    uint16 versao
    string previsao
    string mensagem
  }
  JANELA {
    datetime inicio PK
    datetime marca_dagua
    string situacao
    uint32 versao
  }
  RESULTADO_PAR {
    uuid fapi_interaction_id
    string role
    datetime janela FK
    uint32 versao_janela
    string conciliacao
    string previsao_pareamento
    string validacao
    uint16 versao_regra
  }
  VERSAO_REGRAS {
    uint32 versao PK
    datetime vigente_desde
    string autor
    string motivo
  }
  VALIDACAO {
    string codigo PK
    uint16 versao PK
    string efeito_oficial
    bool ativa
  }
  OCORRENCIA {
    uuid id PK
    string validacao
    uint16 versao
    string severidade
    string estado
    uuid organizacao
    string endpoint
    string http_method
    date dia
    uint64 contagem
    string evidencias
  }
  HISTORICO_OCORRENCIA {
    uuid ocorrencia_id FK
    datetime quando
    string autor
    string de
    string para
    string motivo
  }
  PARTICIPANTE {
    uuid organisation_id PK
    string nome
  }
  INDICADOR_DIA {
    date dia
    uuid organizacao
    string endpoint
    string http_method
    string indicador
    float64 valor
    string situacao "provisório ou fechado"
  }
```

<!-- svg: 04-dados--modelo-de-dados--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../diagramas/04-dados--modelo-de-dados--1.svg)</sub>

## ClickHouse
| Tabela | Conteúdo | Motor e chave | Retenção |
|---|---|---|---|
| `eventos_medicao` | Medições CLIENT e SERVER (`chamada.capturada`), com os nomes oficiais em `snake_case` e os próprios em inglês | `ReplacingMergeTree(received_at)`, `ORDER BY (role, server_org_id, toStartOfHour(timestamp), fapi_interaction_id, event_id)`, partição mensal, TTL pela retenção | 90 dias ([PA08](../07-gerenciamento/perguntas.md#pa08), pendente do jurídico) |
| `desempenho_minuto` | Contagens por minuto, transmissora, endpoint, método e versão *major*: chamadas válidas, sucesso, erro (408, 5XX, 422, falha de conexão), recusas (outros 4XX), 429, 423, 529, 202, e o estado do quantil dos tempos para o P95 | `AggregatingMergeTree` alimentado por MV sobre `eventos_medicao` (só `role` = `CLIENT` e `source` diferente de `carga`), `ORDER BY (server_org_id, endpoint, http_method, api_version, minuto)` | 90 dias |
| `desempenho_dia` | Por dia, transmissora, endpoint e método: chamadas, disponibilidade diária, P95, SLA da classe, situação do dia e limites ([RN52](../01-requisitos/regras-de-negocio.md#rn52) a [RN55](../01-requisitos/regras-de-negocio.md#rn55)) | `ReplacingMergeTree(calculado_em)`, recalculada pelo worker a partir de `desempenho_minuto` e, para o P95 exato, de `eventos_medicao` | 13 meses |
| `itens_reporte` | Itens de cada lote, como vão sair | `ReplacingMergeTree`, `ORDER BY (role, toStartOfHour(timestamp), fapi_interaction_id, batch_id, posicao)` | Igual |
| `lotes_reporte` e `respostas_oficiais` | Cabeçalho do lote e resposta por item | `MergeTree`, por `batch_id` | 13 meses |
| `resultados_item` | Validação de cada item | `MergeTree`, por dia e validação | 90 dias |
| `resultados_par` | Conciliação e previsão por chave, com versão | `ReplacingMergeTree(versao_janela)` | 13 meses |
| `janelas` | Situação e versão de cada hora | `ReplacingMergeTree(versao)` | 13 meses |
| `indicadores_dia` | Agregados diários por organização, endpoint e método | `AggregatingMergeTree` alimentado por MV | 13 meses |

`additional_info_json` guarda o objeto `additionalInfo` como chegou, igual ao contrato de entrada e ao reporte oficial. `consent_id` e `error_codes` são **colunas materializadas** dele, calculadas na gravação (`consent_id String MATERIALIZED JSONExtractString(additional_info_json, 'consentId')`, e o mesmo para `errorCodes`), para pareamento, agrupamento, [VAL-22](../01-requisitos/catalogo-de-validacoes.md#val22) e a busca da [API](../02-arquitetura/api.md). Promover uma propriedade a coluna é decisão interna do Validador PCM e não muda o [contrato de entrada](../01-requisitos/contrato-de-entrada.md#additional-info).

`source`, `family`, `api_version`, `frequency_class`, `unknown_endpoint` e `account_hash` vêm do evento ([contrato de entrada](../01-requisitos/contrato-de-entrada.md#chamada-capturada)). `account_hash` fica vazio até o Coletor mandar o campo. Eventos com `source` = `carga` ficam gravados, mas as consultas de conciliação, indicadores e ocorrências os excluem ([RN09](../01-requisitos/regras-de-negocio.md#rn09)).

**Índices para a busca da API** ([ADR-008](../05-adr/ADR-008-api-atras-do-bff.md)): bloom filter em `document_hash`, `account_hash` e `consent_id` em `eventos_medicao`, ao lado do de `fapi_interaction_id`. A meta é 1 s no p95 numa janela de 90 dias ([RNF13](../01-requisitos/requisitos.md#rnf13)); se o teste de carga não chegar lá, o passo seguinte é uma projeção ordenada pelo pseudônimo ([R17](../07-gerenciamento/riscos.md)).

Índice bloom filter em `fapi_interaction_id` nas tabelas de evento, como na POC, para a investigação ([UC12](../01-requisitos/casos-de-uso/README.md#uc12)).

## MongoDB
| Coleção | Conteúdo | Observação |
|---|---|---|
| `versoes_regras` | Lista de endpoints aceitos, matriz de `additionalInfo`, tolerâncias, margem da marca d'água | Uma versão por documento; a vigente é a de maior `vigenteDesde` no passado |
| `validacoes` | Código, versão, efeito oficial, ativa | Índice único em código + versão |
| `metas` | Meta interna, margem amarela e meta oficial por indicador | Recusa interna mais frouxa ([PR01](../00-visao-geral/premissas.md#pr01)); `ETag` pela versão do documento |
| `configuracao` | Antecedências dos alertas de prazo (`antesDoCorteD1`, `antesDoSetimoDia`) | `ETag` pela versão do documento ([RN23](../01-requisitos/regras-de-negocio.md#rn23)) |
| `participantes` | `organisationId`, nome, software statements | Alimentado pelo Diretório |
| `ocorrencias` | Estado, severidade, contagem, evidências | Índice único em validação + organização + endpoint + método + dia; mudança de estado atômica, com `ETag` pela versão |
| `historico` | Toda mudança de ocorrência e de cadastro: `quando`, `cadastro`, `chave`, `usuario`, `perfil`, `aprovador`, `propostaId`, `correlationId`, `motivo`, `antes` e `depois` | Na mesma transação da mudança; os valores vêm dos cabeçalhos do BFF ([ADR-008](../05-adr/ADR-008-api-atras-do-bff.md)) |
| `reprocessamentos` | Período, versão, motivo, progresso | |
| `canais_alerta` | Destinos dos níveis amarelo e vermelho ([RN73](../01-requisitos/regras-de-negocio.md#rn73)) | Sem segredo em claro; só referência ao cofre; `ETag` pela versão |

## O que não é gravado
- Corpo de requisição ou resposta, query string e credenciais ([RN33](../01-requisitos/regras-de-negocio.md#rn33)).
- Documento do cliente em claro: só o hash ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).
- Reporte esperado da contraparte por chave, fora o que já está em `resultados_par`: ele é recalculado a partir da medição.
