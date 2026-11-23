# ADR-008: API de consulta e configuração atrás do BFF do back-office

**Status:** Proposto
**Data:** 2026-11-23

Relacionados: [API](../02-arquitetura/api.md) · [contrato OpenAPI](../../openapi/validador-pcm.yaml) · [ADR-004](ADR-004-pseudonimizacao-do-documento.md) · [ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)

## Contexto
As telas do Validador PCM ficam no portal interno da instituição, no back-office da plataforma ([PA10](../07-gerenciamento/perguntas.md#pa10)). O back-office tem um BFF único na frente da API de cada módulo e três perfis: atendimento, configuração e engenharia. Ele pediu a cada módulo uma API com regras comuns e, ao Validador PCM, rotas de consulta, painéis, configuração e operação ([API](../02-arquitetura/api.md)).

As mudanças de configuração passam por aprovação no BFF. O Validador PCM precisa garantir que a mudança aprovada vale sobre o valor que foi aprovado, e guardar quem pediu, quem aprovou e por quê.

## Decisão
1. **Uma API só para o BFF**, em OpenAPI 3.1, com Swagger UI, versionada em `openapi/validador-pcm.yaml`. Ela aceita só a identidade do BFF, por mTLS interno ou token de serviço ([PA31](../07-gerenciamento/perguntas.md#pa31)). Pessoas nunca chamam a API direto.
2. **O BFF autoriza; o Validador PCM registra.** O perfil (`X-Perfil`) é informativo. O Validador PCM grava `X-Usuario`, `X-Perfil`, `X-Motivo`, `X-Aprovador`, `X-Proposta-Id` e `X-Correlation-Id` no `historico`, com o antes e o depois, na mesma transação da mudança.
3. **Concorrência otimista** com `ETag` e `If-Match` em configuração e em ocorrências: `412` se mudou, `428` sem o cabeçalho.
4. **Pseudônimo só no corpo de `POST`**, nunca na URL nem em log. O Validador PCM continua sem ler a chave HMAC: o hash chega pronto ([ADR-004](ADR-004-pseudonimizacao-do-documento.md)).
5. **A API não escreve em evento bruto.** Ela lê o ClickHouse e o MongoDB, muda o estado das ocorrências e os cadastros, e pede reprocessamentos, que rodam no worker ([ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)).
6. **Busca por pseudônimo e `consentId`** com colunas próprias e índices bloom filter em `eventos_medicao`. `consent_id` vira coluna materializada de `additionalInfo`; o contrato de entrada não muda ([modelo de dados](../04-dados/modelo-de-dados.md#clickhouse)).

## Alternativas consideradas
- **Tela própria do Validador PCM:** duplicaria login, perfis e aprovação, que já são do back-office.
- **Autorização por perfil também no Validador PCM:** duas fontes da mesma regra, que podem divergir. O BFF é o ponto único; o Validador PCM só aceita o BFF.
- **Pseudônimo na URL (`GET /chamadas?documentHash=`):** a URL vai para logs de proxy e de acesso, e o hash vira dado rastreável fora do Validador PCM.
- **Busca por hash só pela ordenação da tabela:** exigiria uma segunda tabela ordenada por hash. Começa com bloom filter; a projeção ordenada por hash fica como passo seguinte, se o teste de carga mostrar p95 acima de 1 s ([R17](../07-gerenciamento/riscos.md)).

## Consequências
- O contrato OpenAPI é a fonte de verdade da API; os testes de contrato com o BFF usam o arquivo.
- O histórico fica completo nas duas pontas: no BFF, a proposta e a aprovação; no Validador PCM, a mudança aplicada.
- Uma escrita sem `X-Motivo` ou sem `If-Match` é recusada, mesmo vinda do BFF.
- `account_hash` só é preenchido quando o Coletor mandar o campo (contrato 0.5.0); até lá, a busca por conta volta vazia.
