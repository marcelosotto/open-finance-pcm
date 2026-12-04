# C1 — Contexto

Níveis: [C2 — Contêineres](C2-conteineres.md) · [C3 — Componentes](C3-componentes.md) · [C4 — Código](C4-codigo.md)

Mostra quem usa o Validador PCM e com o que ele fala.

```mermaid
flowchart TB
  ana(["<b>Analista de conformidade</b><br/><small>Trata ocorrências</small>"])
  eng(["<b>Engenheiro de Open Finance</b><br/><small>Aciona o fornecedor</small>"])
  sre(["<b>SRE</b><br/><small>Recebe alertas</small>"])
  adm(["<b>Administrador</b><br/><small>Mantém regras e metas</small>"])

  pcm["<b>Validador PCM</b><br/><small>Mede o desempenho das transmissoras,<br/>valida antes o que vai ser reportado,<br/>audita o fornecedor e prevê<br/>o que a PCM oficial vai apontar</small>"]

  libc["<b>Coletor: biblioteca de medição CLIENT</b><br/><small>No gateway da instituição<br/>e na coleta ativa</small>"]
  libs["<b>Biblioteca de medição SERVER</b><br/><small>Adiada: APIs que respondem</small>"]
  tx["<b>Transmissoras</b><br/><small>Bancos chamados pela instituição</small>"]
  forn["<b>Fornecedor de Open Finance</b><br/><small>Envia os reportes à PCM oficial</small>"]
  pcmo["<b>PCM oficial</b><br/><small>Plataforma de Coleta de Métricas<br/>do Open Finance Brasil</small>"]
  mqd["<b>Validador MQD</b><br/><small>Recebe metadados e corpo<br/>pelo próprio ingestor</small>"]
  dir["<b>Diretório</b><br/><small>Organizações e software statements</small>"]
  bo["<b>Back-office da plataforma</b><br/><small>Portal interno e BFF único<br/>perfis atendimento e engenharia</small>"]
  canal["<b>Canais de alerta</b><br/><small>Chat do time, incidentes,<br/>conformidade</small>"]
  obs["<b>Observabilidade</b><br/><small>OTLP</small>"]

  libc -->|"Medição (só metadados)"| pcm
  libs -.->|"Medição (adiada)"| pcm
  libc -->|"Chamadas Open Finance"| tx
  libc -.->|"Metadados e corpo"| mqd
  forn -->|"Lote e resposta oficial<br/>(API, export ou webhook, a definir)"| pcm
  forn -->|"Reportes (caminho oficial)"| pcmo
  dir -.->|"Cadastro de participantes"| pcm
  ana & eng & sre & adm --> bo
  bo -->|"API do Validador PCM<br/>(OpenAPI 3.1, só o BFF)"| pcm
  pcm --> canal
  pcm --> obs
```

<!-- svg: 02-arquitetura--c4--C1-contexto--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C1-contexto--1.svg)</sub>

O Validador PCM **não fala** com a PCM oficial: o caminho oficial é o do fornecedor de Open Finance ([PR03](../../00-visao-geral/premissas.md#pr03)). Ele confere o que o fornecedor reporta contra a medição da própria instituição, como auditoria independente ([PR09](../../00-visao-geral/premissas.md#pr09)). A leitura do status oficial fica para uma versão futura ([RN47](../../01-requisitos/regras-de-negocio.md#rn47)).

A biblioteca de medição é um jeito só de medir nos dois papéis, fora do caminho da chamada ([PA19](../../07-gerenciamento/perguntas.md#pa19)). O Validador MQD aparece só para mostrar que ele tem um ingestor separado ([ADR-002](../../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)).
