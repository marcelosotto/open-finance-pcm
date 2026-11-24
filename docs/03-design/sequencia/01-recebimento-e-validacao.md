# 01 — Recebimento e validação de evento

A biblioteca de medição envia em segundo plano e nunca espera a validação: recebe `202` assim que o lote está no log ([PR04](../../00-visao-geral/premissas.md#pr04)). O mesmo caminho vale para os lotes do importador do fornecedor.

```mermaid
sequenceDiagram
  participant P as Biblioteca de medição
  participant I as Ingestor do Validador PCM
  participant L as Log
  participant C as Consumidor
  participant R as Regras (cache)
  participant CH as ClickHouse

  P->>I: POST /ingestao/v1/chamada.capturada (lote gzip, role CLIENT ou SERVER, só metadados)
  I->>I: Autentica produtor e confere cota
  alt Cota excedida
    I-->>P: 429 + Retry-After
  else Dentro da cota
    I->>I: Valida contrato, recusa corpo e documento em claro
    I->>L: Publica eventos válidos (chave fapiInteractionId)
    alt Log indisponível
      I-->>P: 503 (a biblioteca guarda no buffer e reenvia)
    else Gravado
      I-->>P: 202, ou 400 com as posições recusadas
    end
  end

  loop Lotes grandes
    L->>C: Eventos
    C->>C: Desduplica por eventId
    C->>R: Versão vigente das regras
    R-->>C: Lista de endpoints, matriz, validações
    C->>C: Normaliza e aplica VAL-01 a VAL-23
    C->>CH: INSERT síncrono (eventos e resultados por item)
    CH-->>C: Confirmado
    C->>L: Confirma offset
  end
  Note over C,CH: Se o insert falha, o offset não avança e o lote é relido
```

<!-- svg: 03-design--sequencia--01-recebimento-e-validacao--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--sequencia--01-recebimento-e-validacao--1.svg)</sub>
