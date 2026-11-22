# 03 — Vigia de prazo de envio

Roda em ciclos curtos, sem esperar o fechamento da janela: o objetivo é avisar enquanto ainda dá para enviar ([RN23](../../01-requisitos/regras-de-negocio.md#rn23)).

```mermaid
sequenceDiagram
  participant W as Worker
  participant RL as Relógio
  participant CH as ClickHouse
  participant MG as MongoDB
  participant A as Alertas
  participant H as Helena (analista)

  loop A cada 5 minutos
    W->>RL: Agora (22/11 06:00 GMT)
    W->>CH: Por endpoint e método do dia 21/11: medidos, enviados, sem envio
    CH-->>W: GET /consents/{consentId}: 10.000 medidos, 9.600 enviados
    W->>W: Projeção do SLA D+1 = 96%
    alt Abaixo da meta oficial (95%)
      W->>MG: Ocorrência crítica VAL-32
      W->>A: Alerta imediato
      A-->>H: "SLA D+1 projetado abaixo de 95%"
    else Abaixo da meta interna (98%)
      W->>MG: Ocorrência alta VAL-32
    end
    W->>CH: Eventos sem envio com mais de 6 dias
    CH-->>W: 12 eventos
    W->>MG: Ocorrência crítica VAL-31
    W->>A: Alerta imediato
  end
```
