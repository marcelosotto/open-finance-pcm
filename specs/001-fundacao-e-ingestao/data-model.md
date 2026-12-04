# Data Model: Fundação e ingestão

Recorte do [modelo de dados](../../docs/04-dados/modelo-de-dados.md) que esta spec cria.

## Evento `chamada.capturada` (entrada)
Os campos e as regras estão no [contrato de entrada](../../docs/01-requisitos/contrato-de-entrada.md#chamada-capturada), versão 0.5.0.

Esta spec aplica as regras de recusa por posição da [research R3](research.md#r3-validação-na-porta-esquema-fechado).

## ClickHouse: `eventos_medicao`
Banco `pcm`.
- **Motor:** `ReplacingMergeTree(received_at)`.
- **Partição:** `toYYYYMM(timestamp)`.
- **Ordenação:** `ORDER BY (role, server_org_id, toStartOfHour(timestamp), fapi_interaction_id, event_id)`.
- **TTL:** `timestamp + INTERVAL 90 DAY`, configurável (RNF08).

| Coluna | Tipo | Origem |
|---|---|---|
| `event_id` | UUID | `eventId` |
| `role` | LowCardinality(String) | `role` |
| `source` | LowCardinality(String) | `source` |
| `environment` | LowCardinality(String) | `environment` |
| `schema_version` | String | `schemaVersion` |
| `producer` | String | `producer` |
| `produced_at` | DateTime64(3, 'UTC') | `producedAt` |
| `received_at` | DateTime64(3, 'UTC') | hora do aceite no ingestor |
| `fapi_interaction_id` | UUID | `fapiInteractionId` |
| `received_fapi_interaction_id` | Nullable(UUID) | `receivedFapiInteractionId` |
| `attempt` | UInt16 | `attempt` |
| `timestamp` | DateTime64(3, 'UTC') | `timestamp` |
| `process_timespan` | UInt32 | `processTimespan` |
| `time_to_first_byte` | Nullable(UInt32) | `timeToFirstByte` |
| `http_method` | LowCardinality(String) | `httpMethod` |
| `endpoint_uri_prefix` | Nullable(String) | `endpointUriPrefix` |
| `endpoint` | Nullable(String) | `endpoint` |
| `unknown_endpoint` | Bool | `unknownEndpoint` |
| `path` | String | `path` |
| `api_version` | LowCardinality(Nullable(String)) | `apiVersion` |
| `family` | LowCardinality(Nullable(String)) | `family` |
| `frequency_class` | LowCardinality(Nullable(String)) | `frequencyClass` |
| `response_bytes` | UInt64 | `responseBytes` |
| `status_code` | Nullable(UInt16) | `statusCode` |
| `outcome` | LowCardinality(String) | `outcome` |
| `status_origin` | LowCardinality(String) | `statusOrigin` |
| `client_org_id` | UUID | `clientOrgId` |
| `client_ss_id` | UUID | `clientSSId` |
| `server_org_id` | UUID | `serverOrgId` |
| `correlation_id` | Nullable(String) | `correlationId` |
| `additional_info` | String (JSON como chegou) | `additionalInfo` |
| `consent_id` | Nullable(String) MATERIALIZED de `additional_info` | `additionalInfo.consentId` |
| `error_codes` | Nullable(String) MATERIALIZED de `additional_info` | `additionalInfo.errorCodes` |
| `document_hash` | Nullable(FixedString(64)) | `documentHash` |
| `account_hash` | Nullable(FixedString(64)) | `accountHash` |
| `hmac_key_version` | Nullable(String) | `hmacKeyVersion` |
| `atrasado` | Bool | `received_at - timestamp > 7 dias` |

**Índices:** `bloom_filter` em `fapi_interaction_id`, `consent_id`, `document_hash` e `account_hash`.

**Unicidade:** o `event_id`. A duplicata é eliminada na fusão, e as leituras usam `FINAL`.

**Migrações:** são idempotentes (`CREATE ... IF NOT EXISTS`) e rodam na partida do papel `worker`. É o mesmo padrão das `Migracoes` do MQD.

## Redpanda: tópico `pcm.chamada.capturada`
- **Valor:** o evento aceito, em JSON, com `receivedAt` acrescentado pelo ingestor.
- **Chave:** o `serverOrgId`.
- **Partições:** 3 no ambiente local.
- **Retenção:** 30 dias.

## MongoDB: `participantes`
Banco `pcm`.

| Campo | Tipo | Regra |
|---|---|---|
| `_id` | UUID (texto) | `organisationId` |
| `nome` | Texto | Do Coletor ou da configuração |
| `papeis` | Lista de textos | `transmissora` ou `receptora` |
| `origem` | `coletor` ou `configuracao` | De onde veio |
| `atualizadoEm` | Data | Última sincronização |

**Upsert por `_id`:**
- Uma transmissora que sumiu da lista do Coletor fica no cadastro, porque os eventos antigos ainda citam o `organisationId` dela.
- A transmissora com `ativa = false` no Coletor continua no cadastro. O PCM não usa esse campo.

## Lote (só em memória)
O lote não é gravado. Dele ficam só as métricas de aceitos e recusados, por motivo.
