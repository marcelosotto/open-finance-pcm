# Modelo de dados (MER)

Relacionados: [modelo de domínio](../03-design/classes/modelo-de-dominio.md) · [ADR-001](../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md) · [ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md) · [ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)

ClickHouse para volume e MongoDB para estado ([PA13](../07-gerenciamento/perguntas.md#pa13)). As tabelas, coleções e chaves abaixo são proposta.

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
    uuid chave_do_evento PK
    uuid fapi_interaction_id
    string role "CLIENT ou SERVER"
    string fonte "coletor ou gateway"
    datetime64 timestamp
    float64 process_timespan
    string http_method
    string endpoint
    string endpoint_uri_prefix
    uint16 status_code
    string desfecho
    string origem_do_status
    uint8 tentativa
    uuid client_org_id
    uuid client_ss_id
    uuid server_org_id
    string consent_id
    string documento_hash
    datetime64 recebido_em
  }
  ITEM_REPORTE {
    uuid lote_id FK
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
    uuid lote_id PK
    datetime64 envio_previsto_em
    datetime64 enviado_em
    uint16 itens
  }
  RESPOSTA_OFICIAL {
    uuid lote_id PK
    uint16 status_http
    datetime64 recebida_em
  }
  RESPOSTA_ITEM {
    uuid lote_id FK
    uint16 posicao
    string status "ACCEPTED ou DISCARDED"
    uuid report_id
    string mensagem
  }
  RESULTADO_ITEM {
    uuid lote_id FK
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

## ClickHouse
| Tabela | Conteúdo | Motor e chave | Retenção |
|---|---|---|---|
| `eventos_medicao` | Medições CLIENT e SERVER, com os nomes de coluna oficiais em `snake_case` | `ReplacingMergeTree(recebido_em)`, `ORDER BY (role, server_org_id, toStartOfHour(timestamp), fapi_interaction_id, chave_do_evento)`, partição por dia | [PA08](../07-gerenciamento/perguntas.md#pa08), mínimo de 30 dias |
| `itens_reporte` | Itens de cada lote, como vão sair | `ReplacingMergeTree`, `ORDER BY (role, toStartOfHour(timestamp), fapi_interaction_id, lote_id, posicao)` | Igual |
| `lotes_reporte` e `respostas_oficiais` | Cabeçalho do lote e resposta por item | `MergeTree`, por `lote_id` | 13 meses |
| `resultados_item` | Validação de cada item | `MergeTree`, por dia e validação | 13 meses |
| `resultados_par` | Conciliação e previsão por chave, com versão | `ReplacingMergeTree(versao_janela)` | 13 meses |
| `janelas` | Situação e versão de cada hora | `ReplacingMergeTree(versao)` | 13 meses |
| `indicadores_dia` | Agregados diários por organização, endpoint e método | `AggregatingMergeTree` alimentado por MV | 13 meses |

Índice bloom filter em `fapi_interaction_id` nas tabelas de evento, como na POC, para a investigação ([UC12](../01-requisitos/casos-de-uso/README.md#uc12)).

## MongoDB
| Coleção | Conteúdo | Observação |
|---|---|---|
| `versoes_regras` | Lista de endpoints aceitos, matriz de `additionalInfo`, tolerâncias, margem da marca d'água | Uma versão por documento; a vigente é a de maior `vigenteDesde` no passado |
| `validacoes` | Código, versão, efeito oficial, ativa | Índice único em código + versão |
| `metas` | Meta interna e oficial por indicador | Recusa interna mais frouxa ([PR01](../00-visao-geral/premissas.md#pr01)) |
| `participantes` | `organisationId`, nome, software statements | Alimentado pelo Diretório |
| `ocorrencias` | Estado, severidade, contagem, evidências | Índice único em validação + organização + endpoint + método + dia; mudança de estado atômica |
| `historico` | Toda mudança de ocorrência e de cadastro | Na mesma transação da mudança |
| `reprocessamentos` | Período, versão, motivo, progresso | |
| `canais_alerta` | Destino e severidade mínima | Sem segredo em claro; referência ao cofre |

## O que não é gravado
- Corpo de requisição ou resposta, query string e credenciais ([RN33](../01-requisitos/regras-de-negocio.md#rn33)).
- Documento do cliente em claro: só o hash ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).
- Reporte esperado da contraparte por chave, fora o que já está em `resultados_par`: ele é recalculado a partir da medição.
