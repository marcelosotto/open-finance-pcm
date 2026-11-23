# ADRs

Modelo: [template](template.md).

| ID | Título | Status |
|---|---|---|
| [001](ADR-001-stack-dotnet-clickhouse-mongodb.md) | .NET 10, ClickHouse e MongoDB | Aceito |
| [002](ADR-002-ingestao-por-endpoint-e-log-duravel.md) | Ingestor próprio do Validador PCM e log durável | Aceito (Kafka confirmado pelo time de infra) |
| [003](ADR-003-pareamento-por-janela-e-marca-dagua.md) | Pareamento por janela com marca d'água | Proposto |
| [004](ADR-004-pseudonimizacao-do-documento.md) | Pseudonimização do documento e eventos sem corpo | Aceito |
| [005](ADR-005-regras-versionadas-e-reprocessamento.md) | Regras versionadas e reprocessamento | Proposto |
| [006](ADR-006-monolito-modular.md) | Monólito modular com ingestão separada | Proposto |
| [007](ADR-007-gherkin-reqnroll.md) | Cenários Gherkin executados com Reqnroll | Proposto |
| [008](ADR-008-api-atras-do-bff.md) | API de consulta e configuração atrás do BFF do back-office | Proposto |

Cada módulo tem o próprio ingestor ([ADR-002](ADR-002-ingestao-por-endpoint-e-log-duravel.md)). O staff de engenharia aprova as ADRs ([PA16](../07-gerenciamento/perguntas.md#pa16)).
