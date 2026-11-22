# C1 — Contexto

Níveis: [C2 — Contêineres](C2-conteineres.md) · [C3 — Componentes](C3-componentes.md) · [C4 — Código](C4-codigo.md)

Mostra quem usa o PCM e com o que ele fala.

```mermaid
flowchart TB
  ana(["<b>Analista de conformidade</b><br/><small>Trata ocorrências</small>"])
  eng(["<b>Engenheiro do reporte</b><br/><small>Corrige o lote</small>"])
  sre(["<b>SRE</b><br/><small>Recebe alertas</small>"])
  adm(["<b>Administrador</b><br/><small>Mantém regras e metas</small>"])

  pcm["<b>PCM</b><br/><small>Valida antes o que vai ser reportado<br/>e prevê o que a PCM oficial vai apontar</small>"]

  col["<b>Coletor</b><br/><small>Medição CLIENT</small>"]
  gw["<b>Gateway da transmissora</b><br/><small>Medição SERVER (a confirmar)</small>"]
  rep["<b>Sistema de reporte</b><br/><small>Lote e resposta oficial</small>"]
  pcmo["<b>PCM oficial</b><br/><small>Plataforma de Coleta de Métricas<br/>do Open Finance Brasil</small>"]
  dir["<b>Diretório</b><br/><small>Organizações e software statements</small>"]
  bo["<b>Back-office da plataforma</b><br/><small>Menu PCM</small>"]
  canal["<b>Canais de alerta</b><br/><small>Chat e incidentes</small>"]
  obs["<b>Observabilidade</b><br/><small>OTLP</small>"]

  col -->|"Eventos de medição"| pcm
  gw -->|"Eventos de medição"| pcm
  rep -->|"Lote antes do envio<br/>e resposta depois"| pcm
  rep -->|"Reportes (caminho oficial)"| pcmo
  dir -.->|"Cadastro de participantes"| pcm
  pcmo -.->|"Status por fapiInteractionId<br/>(segunda versão)"| pcm
  ana & eng & sre & adm --> bo --> pcm
  pcm --> canal
  pcm --> obs
```

O PCM **não envia** nada à PCM oficial: o caminho oficial continua sendo o do sistema de reporte ([PR03](../../00-visao-geral/premissas.md#pr03)). A leitura do status oficial é da segunda versão ([RN47](../../01-requisitos/regras-de-negocio.md#rn47)).
