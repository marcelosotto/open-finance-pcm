# C2 — Contêineres

Níveis: [C1 — Contexto](C1-contexto.md) · [C3 — Componentes](C3-componentes.md) · [C4 — Código](C4-codigo.md)

```mermaid
flowchart TB
  prod["<b>Produtores</b><br/><small>Coletor, gateway, sistema de reporte</small>"]
  user(["<b>Analista, engenheiro, SRE, administrador</b>"])
  bo["<b>Back-office da plataforma</b><br/><small>Menu PCM</small>"]

  subgraph pcm["PCM"]
    ing["<b>Ingestão</b><br/><small>.NET 10 · N instâncias, sem estado<br/>contrato, cota por produtor, 202 depois do log</small>"]
    log[("<b>Log durável</b><br/><small>Kafka/Redpanda ou RabbitMQ Streams<br/>partição por fapiInteractionId</small>")]
    cons["<b>Consumidor</b><br/><small>.NET 10 · lotes grandes<br/>validação de campo e prazo</small>"]
    wk["<b>Worker</b><br/><small>.NET 10 · fechamento de janela,<br/>conciliação, estimativa, indicadores,<br/>reprocessamento, alertas</small>"]
    api["<b>API do PCM</b><br/><small>.NET 10 · consultas, tratamento,<br/>administração</small>"]
    ch[("<b>ClickHouse</b><br/><small>Eventos brutos, resultados por item,<br/>pareamento, indicadores</small>")]
    mg[("<b>MongoDB</b><br/><small>Regras versionadas, metas,<br/>participantes, ocorrências e histórico</small>")]
  end
  canal["<b>Canais de alerta</b>"]

  prod -->|"HTTPS, lotes JSON gzip"| ing
  ing -->|"Publica"| log
  log -->|"Consome em lote"| cons
  cons -->|"INSERT síncrono"| ch
  cons -.->|"Lê regras (cache)"| mg
  wk -->|"Consultas por janela"| ch
  wk -->|"Abre e encerra ocorrências"| mg
  wk --> canal
  user --> bo --> api
  api --> ch
  api --> mg
```

| Contêiner | Por quê |
|---|---|
| Ingestão | Caminho quente, escala sozinho, e esconde o broker dos produtores ([ADR-002](../../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)) |
| Log durável | Absorve o pico, guarda para replay e desacopla produtor de ClickHouse |
| Consumidor | Grava em lotes grandes e aplica as validações que só olham um evento, para avisar em minutos |
| Worker | Tudo o que depende de janela, de mais de um fluxo ou de agregado ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)) |
| API do PCM | Telas do menu PCM e administração; nunca escreve em evento bruto |
| ClickHouse | Volume e agregados ([ADR-001](../../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md)) |
| MongoDB | Estado que muda e precisa de histórico ([ADR-001](../../05-adr/ADR-001-stack-dotnet-clickhouse-mongodb.md)) |

Consumidor, worker e API podem ser um processo só no começo, com módulos separados ([ADR-006](../../05-adr/ADR-006-monolito-modular.md)); a ingestão é sempre separada.
