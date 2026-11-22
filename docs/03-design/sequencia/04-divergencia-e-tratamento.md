# 04 — Resposta oficial, ocorrência e tratamento

O sistema de reporte informa a resposta da PCM oficial a cada lote. O PCM compara com a própria previsão e mede o próprio acerto ([RN34](../../01-requisitos/regras-de-negocio.md#rn34)).

```mermaid
sequenceDiagram
  participant SR as Sistema de reporte
  participant PO as PCM oficial
  participant I as Ingestão do PCM
  participant W as Worker
  participant MG as MongoDB
  participant A as Alertas
  participant H as Helena (analista)

  SR->>I: reporte.lote (antes do envio)
  SR->>PO: POST /report-api/v1/private/report/
  PO-->>SR: 207 (por item: ACCEPTED ou DISCARDED)
  SR->>I: reporte.resposta (loteId, status por item)
  I-->>SR: 202

  W->>W: Compara previsão × status oficial por item
  alt Previsto ACCEPTED e oficial DISCARDED
    W->>MG: Ocorrência VAL-46 (defeito de regra do PCM)
    W->>A: Alerta à equipe do PCM
  end
  W->>MG: Itens DISCARDED entram no acompanhamento de reenvio (VAL-34)

  H->>MG: Abre a ocorrência VAL-46
  H->>MG: Assume (EM_TRATAMENTO)
  Note over H: Vê a mensagem oficial e descobre release nova da matriz
  H->>MG: Resolve, com motivo "matriz atualizada para a release nova"
  MG->>MG: Histórico com autor, data, de, para e motivo
```
