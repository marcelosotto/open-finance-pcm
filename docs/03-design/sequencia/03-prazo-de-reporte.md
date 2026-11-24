# 03 — Vigia de prazo de envio

Roda em ciclos curtos, sem esperar o fechamento da janela: o objetivo é avisar enquanto ainda dá para enviar ([RN23](../../01-requisitos/regras-de-negocio.md#rn23)). Quem envia é o fornecedor de Open Finance; o alerta serve para acioná-lo a tempo ([PA26](../../07-gerenciamento/perguntas.md#pa26)). As antecedências (padrão: 2 h antes das 08:00 GMT de D+1 e 24 h antes do 7º dia) são configuráveis no back-office.

```mermaid
sequenceDiagram
  participant W as Worker
  participant RL as Relógio
  participant CH as ClickHouse
  participant MG as MongoDB
  participant A as Alertas
  participant H as Helena (analista)
  participant G as Igor (engenheiro)

  loop A cada 5 minutos
    W->>RL: Agora (22/11 06:00 GMT, 2 h antes do corte)
    W->>CH: Por endpoint e método do dia 21/11: medidos, enviados, sem envio
    CH-->>W: GET /consents/{consentId}: 10.000 medidos, 9.600 enviados
    W->>W: Projeção do SLA D+1 = 96%
    alt Abaixo da meta oficial (95%)
      W->>MG: Ocorrência crítica VAL-32
      W->>A: Alerta vermelho
      A-->>H: Painel, chat, incidente e cópia para conformidade
    else Abaixo do limite amarelo (98%)
      W->>MG: Ocorrência alta VAL-32
      W->>A: Alerta amarelo
      A-->>G: Painel e chat do time: acionar o fornecedor
    end
    W->>CH: Eventos sem envio a menos de 24 h do 7º dia
    CH-->>W: 12 eventos
    W->>MG: Ocorrência crítica VAL-31
    W->>A: Alerta vermelho
  end
```

<!-- svg: 03-design--sequencia--03-prazo-de-reporte--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--sequencia--03-prazo-de-reporte--1.svg)</sub>

Sem acesso ao lote antes do envio ([PA25](../../07-gerenciamento/perguntas.md#pa25)), "enviados" só é conhecido em D+1, quando o importador traz o lote. Nesse caso a vigia do corte de D+1 não tem como ver o que falta antes das 08:00; ela mostra a projeção como "sem dado do fornecedor", e a vigia do 7º dia continua valendo.
