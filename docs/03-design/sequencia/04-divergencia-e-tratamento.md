# 04 — Resposta oficial, ocorrência e tratamento

O fornecedor de Open Finance envia os reportes à PCM oficial. O importador do Validador PCM traz o lote e a resposta oficial, na forma que o fornecedor oferecer ([PA25](../../07-gerenciamento/perguntas.md#pa25)). O Validador PCM compara a resposta com a própria previsão, mede o próprio acerto ([RN34](../../01-requisitos/regras-de-negocio.md#rn34)) e confere o lote contra a medição, como auditoria independente do fornecedor ([PR09](../../00-visao-geral/premissas.md#pr09)).

```mermaid
sequenceDiagram
  participant F as Fornecedor de Open Finance
  participant PO as PCM oficial
  participant IM as Importador do fornecedor
  participant I as Ingestor do Validador PCM
  participant W as Worker
  participant MG as MongoDB
  participant A as Alertas
  participant H as Helena (analista)
  participant G as Igor (engenheiro)

  alt Acesso antes do envio
    F-->>IM: Lote (API, export ou webhook)
    IM->>I: reporte.lote (scheduledSendAt)
  end
  F->>PO: POST /report-api/v1/private/report/
  PO-->>F: 207 (por item: ACCEPTED ou DISCARDED)
  F-->>IM: Resposta oficial (e o lote, se não veio antes)
  Note over F,IM: Sem acesso antes do envio, a carga é em D+1
  IM->>I: reporte.resposta (batchId, sentAt, status por item)
  I-->>IM: 202

  W->>W: Compara previsão × status oficial por item
  alt Previsto ACCEPTED e oficial DISCARDED
    W->>MG: Ocorrência VAL-46 (defeito de regra do Validador PCM)
    W->>A: Alerta amarelo à equipe do Validador PCM
  end
  W->>MG: Itens DISCARDED entram no acompanhamento de reenvio (VAL-34)
  W->>W: Concilia o lote com a medição da biblioteca
  alt Medido e não reportado pelo fornecedor
    W->>MG: Ocorrência VAL-40 com evidência
    W->>A: Alerta pelo nível (vermelho se o prazo oficial está em risco)
    A-->>G: Aciona o fornecedor com os fapiInteractionId de exemplo
  end

  H->>MG: Abre a ocorrência VAL-46
  H->>MG: Assume (EM_TRATAMENTO)
  Note over H: Vê a mensagem oficial e descobre release nova da matriz
  H->>MG: Resolve, com motivo "matriz atualizada para a release nova"
  MG->>MG: Histórico com autor, data, de, para e motivo
```

<!-- svg: 03-design--sequencia--04-divergencia-e-tratamento--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--sequencia--04-divergencia-e-tratamento--1.svg)</sub>
