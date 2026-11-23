# ADR-001: .NET 10, ClickHouse e MongoDB

**Status:** Aceito
**Data:** 2026-11-22, revisado em 2026-11-23 com as decisões de infra ([PA18](../07-gerenciamento/perguntas.md#pa18))

## Contexto
O Validador PCM recebe um evento por chamada Open Finance da instituição, nos dois papéis, e cruza esses eventos por janelas de tempo. São muitas linhas, gravadas uma vez e lidas em agregados. Ao lado disso, há pouco estado transacional: cadastro de regras, metas, ocorrências e o tratamento delas. O Simulador usa .NET 10 e MongoDB, e a POC de telemetria provou o ClickHouse para o mesmo tipo de evento ([confronto](../01-requisitos/confronto-com-a-poc.md)).

## Decisão
- **.NET 10** no back-end, como no Simulador.
- **ClickHouse** para os eventos brutos, o pareamento, as ocorrências em volume e os indicadores agregados. Em produção, **ClickHouse gerenciado no modelo BYOC** (Bring Your Own Cloud): roda na conta de nuvem da instituição, com dados, discos e rede dela, e o fornecedor do ClickHouse opera só pelo plano de controle. **Um banco por módulo**; o Validador PCM tem o seu. Tabelas com **partição mensal** e **TTL pela retenção** ([PA08](../07-gerenciamento/perguntas.md#pa08)).
- **MongoDB** para o cadastro (regras, metas, participantes, janelas) e para o tratamento das ocorrências, que muda de estado e precisa de histórico.
- **Redis** só se uma necessidade demonstrada aparecer; nenhuma peça o exige hoje.

Decidido em [PA13](../07-gerenciamento/perguntas.md#pa13) e confirmado pelo time de infra em [PA18](../07-gerenciamento/perguntas.md#pa18). O Kafka, que a instituição já opera, está no [ADR-002](ADR-002-ingestao-por-endpoint-e-log-duravel.md). No ambiente local, tudo sobe com docker compose: contêineres de ClickHouse e MongoDB e Redpanda no lugar do Kafka ([RNF11](../01-requisitos/requisitos.md#rnf11)).

**Pendente com o time de infra:** onde roda em produção (Kubernetes, contêineres gerenciados ou VMs), o provedor de nuvem da conta BYOC e se o Kafka e o MongoDB ficam na mesma conta ([PA29](../07-gerenciamento/perguntas.md#pa29)); e os serviços de apoio que já existem ([PA30](../07-gerenciamento/perguntas.md#pa30)). **Pendente com o jurídico:** o acesso de operação do fornecedor do ClickHouse, junto da retenção ([PA08](../07-gerenciamento/perguntas.md#pa08)).

## Alternativas consideradas
- **Só MongoDB:** agregados de p95 sobre bilhões de linhas por mês pesariam demais.
- **Só ClickHouse:** estado de tratamento, com mudança atômica e histórico, fica desajeitado em tabelas de inserção.
- **PostgreSQL com extensão de séries temporais:** bom para estado, mas seria um banco novo, sem o histórico de uso da POC.

## Consequências
Duas bases para operar, as mesmas do restante da plataforma. O ClickHouse fica sob gestão do fornecedor, mas os dados não saem da conta da instituição. Indicadores e ocorrências em volume ficam no ClickHouse; o que a pessoa trata fica no MongoDB, com um identificador que liga os dois.
