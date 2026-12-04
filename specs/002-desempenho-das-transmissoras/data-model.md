# Data Model: Desempenho das transmissoras

## ClickHouse: `desempenho_dia`

- **Motor:** `ReplacingMergeTree(calculado_em)`, com partição `toYYYYMM(dia)`.
- **Ordem:** `ORDER BY (nivel, server_org_id, dia, endpoint, http_method, versao)`.
- **TTL:** 13 meses.

| Coluna | Tipo | Regra |
|---|---|---|
| `nivel` | LowCardinality(String) | `endpoint` ou `transmissora` ([R5](research.md#r5-nível-transmissora)) |
| `dia` | Date | Dia UTC do `timestamp` |
| `server_org_id` | UUID | Transmissora |
| `endpoint` | String | Template; `''` para endpoint desconhecido e no nível transmissora |
| `http_method` | LowCardinality(String) | `''` no nível transmissora |
| `versao` | LowCardinality(String) | Versão *major* (`v2`); `''` no nível transmissora |
| `frequency_class` | LowCardinality(String) | A classe mais frequente no dia (`''` se nenhuma) |
| `chamadas` | UInt64 | Todas as do recorte RN48 |
| `sucessos`, `erros`, `recusas`, `excluidas` | UInt64 | Pela classificação (R7) |
| `limite_429`, `limite_423`, `limite_529`, `status_202` | UInt64 | RN55 |
| `minutos_com_valor` | UInt32 | Minutos com chamada válida |
| `disponibilidade` | Nullable(Float64) | Média dos minutos com valor (RN52) |
| `p95` | Nullable(UInt32) | Dos 2XX válidos (RN53), com a posição da research R3 |
| `chamadas_p95` | UInt64 | n do P95 |
| `calculado_em` | DateTime64(3, 'UTC') | Versão da linha |

A situação, o SLA e as VAL não são gravados: saem do domínio na leitura, a partir de `p95`, `frequency_class` e `disponibilidade`. Assim, mudar a regra não exige recalcular a tabela.

## Agregado intermediário (consulta, não gravado)
`ContagemDoMinuto`: (dia, transmissora, endpoint, método, versão, minuto, `statusCode`, `outcome`, `tempoValido`, quantidade). Sai de `eventos_medicao FINAL` com o recorte RN48, e o domínio o classifica.
