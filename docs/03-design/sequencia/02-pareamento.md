# 02 — Fechamento de janela: conciliação e estimativa

A janela só fecha depois da marca d'água ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)). Um evento atrasado reabre só as chaves afetadas.

```mermaid
sequenceDiagram
  participant W as Worker
  participant RL as Relógio
  participant CH as ClickHouse
  participant D as Domínio (Conciliador e Estimador)
  participant MG as MongoDB (ocorrências)

  W->>RL: Agora
  W->>CH: Janelas abertas com marca d'água vencida
  CH-->>W: Janela 21/11 14:00–15:00
  W->>CH: Pares da janela (agrupados por fapiInteractionId + papel)
  CH-->>W: Medições e itens de reporte por chave
  loop Cada par
    W->>D: Conciliar(par, tolerâncias)
    D-->>W: Coerente, faltando, sem medição, duplicado ou campo diferente
    W->>D: Estimar contraparte(medição)
    D-->>W: Reporte esperado e previsão de pareamento
  end
  W->>CH: Grava resultados (versão da janela)
  W->>MG: Agrupa falhas e abre ocorrências
  W->>CH: Marca a janela como FECHADA

  Note over W,CH: Mais tarde chega um item de reporte da mesma janela
  W->>CH: Eventos com hora de evento em janela fechada
  CH-->>W: 1 chave afetada
  W->>CH: Recalcula só essa chave (versão + 1)
  W->>MG: Encerra a ocorrência antiga como RESOLVIDA_POR_DADO_ATRASADO
```

<!-- svg: 03-design--sequencia--02-pareamento--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--sequencia--02-pareamento--1.svg)</sub>
