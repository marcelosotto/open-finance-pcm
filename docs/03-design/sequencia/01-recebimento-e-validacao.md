# 01 — Recebimento e validação de evento

O produtor nunca espera a validação: ele recebe `202` assim que o lote está no log ([PR04](../../00-visao-geral/premissas.md#pr04)).

```mermaid
sequenceDiagram
  participant P as Produtor (Coletor)
  participant I as Ingestão
  participant L as Log
  participant C as Consumidor
  participant R as Regras (cache)
  participant CH as ClickHouse

  P->>I: POST /ingestao/v1/medicao.client (lote gzip)
  I->>I: Autentica produtor e confere cota
  alt Cota excedida
    I-->>P: 429 + Retry-After
  else Dentro da cota
    I->>I: Valida contrato e procura documento em claro
    I->>L: Publica eventos válidos (chave fapiInteractionId)
    alt Log indisponível
      I-->>P: 503 (produtor guarda e reenvia)
    else Gravado
      I-->>P: 202, ou 400 com as posições recusadas
    end
  end

  loop Lotes grandes
    L->>C: Eventos
    C->>C: Desduplica por chaveDoEvento
    C->>R: Versão vigente das regras
    R-->>C: Lista de endpoints, matriz, validações
    C->>C: Normaliza e aplica VAL-01 a VAL-23
    C->>CH: INSERT síncrono (eventos e resultados por item)
    CH-->>C: Confirmado
    C->>L: Confirma offset
  end
  Note over C,CH: Se o insert falha, o offset não avança e o lote é relido
```
