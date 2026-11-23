# ADR-001: .NET 10, ClickHouse e MongoDB

**Status:** Aceito
**Data:** 2026-11-22

## Contexto
O Validador PCM recebe um evento por chamada Open Finance da instituição, nos dois papéis, e cruza esses eventos por janelas de tempo. São muitas linhas, gravadas uma vez e lidas em agregados. Ao lado disso, há pouco estado transacional: cadastro de regras, metas, ocorrências e o tratamento delas. O Simulador usa .NET 10 e MongoDB, e a POC de telemetria provou o ClickHouse para o mesmo tipo de evento ([confronto](../01-requisitos/confronto-com-a-poc.md)).

## Decisão
- **.NET 10** no back-end, como no Simulador.
- **ClickHouse** para os eventos brutos, o pareamento, as ocorrências em volume e os indicadores agregados.
- **MongoDB** para o cadastro (regras, metas, participantes, janelas) e para o tratamento das ocorrências, que muda de estado e precisa de histórico.
- **Redis** só se uma necessidade demonstrada aparecer; nenhuma peça o exige hoje.

Decidido em [PA13](../07-gerenciamento/perguntas.md#pa13). Que ClickHouse, MongoDB e Kafka já são operados pela instituição está pendente de confirmação com o time de infra ([PA18](../07-gerenciamento/perguntas.md#pa18)). Em qualquer caso, os três sobem localmente com docker compose ([RNF11](../01-requisitos/requisitos.md#rnf11)).

## Alternativas consideradas
- **Só MongoDB:** agregados de p95 sobre bilhões de linhas por mês pesariam demais.
- **Só ClickHouse:** estado de tratamento, com mudança atômica e histórico, fica desajeitado em tabelas de inserção.
- **PostgreSQL com extensão de séries temporais:** bom para estado, mas seria um banco novo, sem o histórico de uso da POC.

## Consequências
Duas bases para operar, as mesmas do restante da plataforma. Indicadores e ocorrências em volume ficam no ClickHouse; o que a pessoa trata fica no MongoDB, com um identificador que liga os dois.
