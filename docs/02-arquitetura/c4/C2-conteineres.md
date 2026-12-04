# C2 — Contêineres

Níveis: [C1 — Contexto](C1-contexto.md) · [C3 — Componentes](C3-componentes.md) · [C4 — Código](C4-codigo.md)

```mermaid
flowchart TB
  lib["<b>Biblioteca de medição do Coletor</b><br/><small>CLIENT: gateway e coleta ativa<br/>(SERVER adiado)</small>"]
  forn["<b>Fornecedor de Open Finance</b><br/><small>Lote e resposta oficial</small>"]
  user(["<b>Analista, engenheiro, SRE, administrador</b>"])
  bo["<b>BFF do back-office</b><br/><small>Portal interno, perfis e aprovação</small>"]

  subgraph pcm["Validador PCM"]
    imp["<b>Importador do fornecedor</b><br/><small>.NET 10 · API, export ou webhook<br/>para reporte.lote e reporte.resposta</small>"]
    ing["<b>Ingestor</b><br/><small>.NET 10 · N instâncias, sem estado<br/>HTTP, lotes JSON gzip, cota por produtor,<br/>202 depois do log</small>"]
    log[("<b>Kafka</b><br/><small>Cluster compartilhado da plataforma<br/>tópicos do Validador PCM com ACL própria<br/>partição por fapiInteractionId<br/>releitura de 30 dias · Redpanda local</small>")]
    cons["<b>Consumidor</b><br/><small>.NET 10 · lotes grandes<br/>validação de campo e prazo</small>"]
    wk["<b>Worker</b><br/><small>.NET 10 · fechamento de janela,<br/>desempenho das transmissoras, conciliação,<br/>estimativa, indicadores, reprocessamento, alertas</small>"]
    api["<b>API do Validador PCM</b><br/><small>.NET 10 · OpenAPI 3.1 · só o BFF<br/>consultas, painéis, configuração, operação</small>"]
    ch[("<b>ClickHouse</b><br/><small>Gerenciado BYOC, banco do Validador PCM<br/>eventos brutos, resultados por item,<br/>pareamento, indicadores</small>")]
    mg[("<b>MongoDB</b><br/><small>Regras versionadas, metas,<br/>participantes, ocorrências e histórico</small>")]
  end
  canal["<b>Canais de alerta</b>"]

  lib -->|"HTTPS, lotes JSON gzip,<br/>só metadados"| ing
  forn -.->|"A definir com o fornecedor"| imp
  imp -->|"HTTPS, lotes JSON gzip"| ing
  ing -->|"Publica"| log
  log -->|"Consome em lote"| cons
  cons -->|"INSERT síncrono"| ch
  cons -.->|"Lê regras (cache)"| mg
  wk -->|"Consultas por janela"| ch
  wk -->|"Abre e encerra ocorrências"| mg
  wk --> canal
  user --> bo
  bo -->|"HTTPS, mTLS ou token de serviço"| api
  api --> ch
  api --> mg
```

<!-- svg: 02-arquitetura--c4--C2-conteineres--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C2-conteineres--1.svg)</sub>

| Contêiner | Por quê |
|---|---|
| Importador do fornecedor | Isola a forma de acesso que o fornecedor oferecer ([PA25](../../07-gerenciamento/perguntas.md#pa25)); o resto do Validador PCM só vê os fluxos `reporte.*` |
| Ingestor | Caminho quente, escala sozinho, e esconde o broker dos produtores. É só do Validador PCM ([ADR-002](../../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)) |
| Kafka | Absorve o pico, guarda 30 dias para replay e desacopla produtor de ClickHouse. Cluster compartilhado que a instituição já opera, com tópicos do Validador PCM, ACL e retenção próprias ([PA18](../../07-gerenciamento/perguntas.md#pa18)) |
| Consumidor | Grava em lotes grandes e aplica as validações que só olham um evento, para avisar em minutos |
| Worker | Tudo o que depende de janela, de mais de um fluxo ou de agregado ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)) |
| API do Validador PCM | Atende só o BFF do back-office, que tem as telas, os perfis e a aprovação; nunca escreve em evento bruto ([API](../api.md), [ADR-008](../../05-adr/ADR-008-api-atras-do-bff.md)) |
| ClickHouse | Volume e agregados. Gerenciado no modelo BYOC, na conta de nuvem da instituição; um banco por módulo, partição mensal e TTL pela retenção ([ADR-001](../../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md)) |
| MongoDB | Estado que muda e precisa de histórico ([ADR-001](../../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md)) |

Consumidor, worker e API podem ser um processo só no começo, com módulos separados ([ADR-006](../../05-adr/ADR-006-monolito-modular.md)); o ingestor é sempre separado.

Todos os contêineres sobem localmente com docker compose, com Redpanda no lugar do Kafka, contêineres de ClickHouse e MongoDB e arquivos de exemplo no lugar do fornecedor ([RNF11](../../01-requisitos/requisitos.md#rnf11)). Onde rodam em produção (Kubernetes, contêineres gerenciados ou VMs) ainda depende do time de infra ([PA29](../../07-gerenciamento/perguntas.md#pa29)).
