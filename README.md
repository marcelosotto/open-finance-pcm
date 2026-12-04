# Validador PCM — Validação antecipada da Plataforma de Coleta de Métricas

Toda participante do Open Finance Brasil reporta à **PCM oficial**, a Plataforma de Coleta de Métricas do ecossistema, as chamadas de API que faz e que recebe. Hoje uma não conformidade só aparece depois que a PCM oficial processa os dados. Este módulo valida **antes**: confere o lote de reporte com as regras oficiais, vigia os prazos de envio, concilia o que foi medido com o que vai ser reportado, estima o que as outras participantes vão reportar sobre as mesmas chamadas e calcula os indicadores antes do ecossistema.

É um dos quatro módulos da plataforma de consumo de Open Finance: Simulador, Coletor, Validador MQD e Validador PCM. A biblioteca de medição do Coletor mede as chamadas nos dois papéis; o Validador PCM confere essa medição contra o que o fornecedor de Open Finance reporta à PCM oficial, como auditoria independente. O que chega e de quem está no [contrato de entrada](docs/01-requisitos/contrato-de-entrada.md).

## Situação
**Spec 001 (fundação e ingestão) implementada em 04/12/2026**: o ingestor recebe a medição do Coletor, grava no ClickHouse e atende o BFF (participantes e consulta de chamadas); roda com `docker compose up -d --build` ou no ambiente local do back-office, e os portões rodam com `bash tools/portoes-no-docker.sh` ([spec 001](specs/001-fundacao-e-ingestao/spec.md), [quickstart](specs/001-fundacao-e-ingestao/quickstart.md)). A documentação foi revisada em 04/12/2026 contra o que o Coletor, o Validador MQD, o back-office, o portal e o Simulador viraram. A primeira entrega é o **desempenho das transmissoras** (disponibilidade, tempo de resposta, erros e limites por transmissora e endpoint, pela regra oficial), que só precisa da medição que o Coletor já envia. A conformidade do reporte do fornecedor vem depois e depende do acesso ao lote. O papel SERVER está adiado. As regras estão em rascunho, à espera de revisão. As [perguntas](docs/07-gerenciamento/perguntas.md) foram respondidas; algumas respostas aguardam confirmação de outras áreas. Não há POC de PCM; o que foi aproveitado da telemetria da POC está no [confronto](docs/01-requisitos/confronto-com-a-poc.md).

## Stack (proposta)
- Back-end: .NET 10, monólito modular com ingestão separada ([ADR-001](docs/05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md), [ADR-006](docs/05-adr/ADR-006-monolito-modular.md))
- Ingestão: ingestor próprio do Validador PCM (HTTP, lotes JSON gzip) e Kafka, sem expor o broker; tudo roda local com docker compose ([ADR-002](docs/05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md))
- Dados: ClickHouse para eventos e indicadores, MongoDB para regras e ocorrências
- Telas: menu PCM no portal interno, pelo BFF do back-office, que usa a API do Validador PCM ([API](docs/02-arquitetura/api.md), [OpenAPI](openapi/validador-pcm.yaml))

## Fluxo de trabalho
1. Discutir e aprovar a documentação em `docs/`, caso de uso por caso de uso.
2. Gerar a constituição pelo [insumo](docs/07-gerenciamento/insumo-da-constituicao.md) e rodar o Spec Kit na ordem da [sequência de specs](docs/07-gerenciamento/sequencia-de-specs.md).
3. Implementar em `src/`, com testes em `tests/`.

## Por onde começar
| Preciso… | Onde encontrar |
|---|---|
| Entender o objetivo e o escopo | [Termo de abertura](docs/00-visao-geral/termo-de-abertura.md) · [Premissas](docs/00-visao-geral/premissas.md) |
| Decidir os pontos em aberto | [Perguntas](docs/07-gerenciamento/perguntas.md) |
| Entender o desempenho das transmissoras | [Regras de desempenho](docs/01-requisitos/regras-de-negocio.md#desempenho) · [UC13](docs/01-requisitos/casos-de-uso/README.md#uc13) · [Telas](docs/01-requisitos/interface.md#ui10) |
| Ler as regras | [Regras de negócio](docs/01-requisitos/regras-de-negocio.md) · [Catálogo de validações](docs/01-requisitos/catalogo-de-validacoes.md) · [Campos](docs/01-requisitos/campos-obrigatorios.md) |
| Saber o que o Validador PCM recebe | [Contrato de entrada](docs/01-requisitos/contrato-de-entrada.md) |
| Saber o que o Validador PCM oferece ao back-office | [API](docs/02-arquitetura/api.md) · [OpenAPI](openapi/validador-pcm.yaml) |
| Discutir os casos de uso | [Casos de uso](docs/01-requisitos/casos-de-uso/README.md) · [Cenários Gherkin](docs/01-requisitos/gherkin/) |
| Entender a arquitetura | [C1](docs/02-arquitetura/c4/C1-contexto.md) · [C2](docs/02-arquitetura/c4/C2-conteineres.md) · [C3](docs/02-arquitetura/c4/C3-componentes.md) · [C4](docs/02-arquitetura/c4/C4-codigo.md) · [Domínio](docs/03-design/classes/modelo-de-dominio.md) · [Sequências](docs/03-design/sequencia/README.md) · [Dados](docs/04-dados/modelo-de-dados.md) |
| Ver as decisões técnicas | [ADRs](docs/05-adr/README.md) |
| Testar | [Estratégia de testes](docs/06-testes/estrategia-de-testes.md) |
| Ver riscos e specs | [Riscos](docs/07-gerenciamento/riscos.md) · [Sequência de specs](docs/07-gerenciamento/sequencia-de-specs.md) |

## Estrutura
```
docs/
  00-visao-geral/          Termo de abertura, premissas, personas, referências
  01-requisitos/           Regras, catálogo de validações, requisitos, contrato de entrada,
                           casos de uso, Gherkin, telas, glossário, confronto com a POC
  02-arquitetura/          API para o BFF do back-office
  02-arquitetura/c4/       C1 Contexto, C2 Contêineres, C3 Componentes, C4 Código
  03-design/               Modelo de domínio e diagramas de sequência
  04-dados/                Modelo de dados (MER)
  05-adr/                  Architecture Decision Records
  06-testes/               Estratégia de testes
  07-gerenciamento/        Perguntas, sequência de specs, insumo da constituição, riscos
  08-front-end/            Telas do menu PCM
openapi/                   Contrato OpenAPI 3.1 da API do Validador PCM
```

Para ler como site: `pip install mkdocs-material` e `mkdocs serve`.
