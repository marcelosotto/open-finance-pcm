# ADRs

Modelo: [template](template.md).

| ID | Título | Status |
|---|---|---|
| [001](ADR-001-stack-dotnet-clickhouse-mongodb.md) | .NET 10, ClickHouse e MongoDB | Aceito |
| [002](ADR-002-ingestao-por-endpoint-e-log-duravel.md) | Ingestão por endpoint próprio e log durável | Proposto |
| [003](ADR-003-pareamento-por-janela-e-marca-dagua.md) | Pareamento por janela com marca d'água | Proposto |
| [004](ADR-004-pseudonimizacao-do-documento.md) | Pseudonimização do documento e eventos sem corpo | Proposto |
| [005](ADR-005-regras-versionadas-e-reprocessamento.md) | Regras versionadas e reprocessamento | Proposto |
| [006](ADR-006-monolito-modular.md) | Monólito modular com ingestão separada | Proposto |
| [007](ADR-007-gherkin-reqnroll.md) | Cenários Gherkin executados com Reqnroll | Proposto |

O ADR-002 precisa da mesma decisão nos módulos MQD e Coletor, para a plataforma operar um broker só.
