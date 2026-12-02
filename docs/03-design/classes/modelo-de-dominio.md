# Modelo de domínio

Relacionados: [glossário](../../01-requisitos/glossario.md) · [modelo de dados](../../04-dados/modelo-de-dados.md) · [C4 — Código](../../02-arquitetura/c4/C4-codigo.md)

```mermaid
classDiagram
  class Participante {
    organisationId
    nome
    papeisNoEcossistema
  }
  class Chamada {
    fapiInteractionId
    role
    contraparte
  }
  class Medicao {
    producer
    source
    timestamp
    processTimespan
    statusCode
    outcome
    statusOrigin
    attempt
    additionalInfo
  }
  class ItemDeReporte {
    endpoint
    httpMethod
    statusCode
    timestamp
    processTimespan
    additionalInfo
    previsaoDeAceite
  }
  class LoteDeReporte {
    batchId
    scheduledSendAt
    sentAt
    situacao
  }
  class RespostaOficial {
    statusHttp
    statusPorItem
    reportId
    mensagem
  }
  class ReporteEsperado {
    statusCodeProvavel
    confianca
  }
  class PrevisaoDePareamento {
    status
    validacao
  }
  class Janela {
    inicio
    fim
    marcaDagua
    situacao
    versao
  }
  class Validacao {
    codigo
    versao
    efeitoOficial
    ativa
  }
  class Ocorrencia {
    severidade
    estado
    dia
    contagem
    evidencias
  }
  class Indicador {
    nome
    dia
    valor
    metaInterna
    metaOficial
    situacao
  }
  class VersaoDeRegras {
    listaDeEndpoints
    matrizAdditionalInfo
    tolerancias
    vigenteDesde
  }

  Participante "1" --> "*" Chamada : contraparte
  Chamada "1" --> "0..*" Medicao
  Chamada "1" --> "0..*" ItemDeReporte
  LoteDeReporte "1" --> "1..5000" ItemDeReporte
  LoteDeReporte "1" --> "0..1" RespostaOficial
  Chamada "1" --> "0..1" ReporteEsperado
  Chamada "1" --> "0..1" PrevisaoDePareamento
  Janela "1" --> "*" Chamada
  Validacao "1" --> "*" Ocorrencia
  VersaoDeRegras "1" --> "*" Validacao
  Ocorrencia "*" --> "0..1" Participante
  Indicador "*" --> "0..1" Participante
```

<!-- svg: 03-design--classes--modelo-de-dominio--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--classes--modelo-de-dominio--1.svg)</sub>

**Chamada** é identificada por `fapiInteractionId` + papel. Ela existe a partir do primeiro evento que chega: uma medição sem reporte, ou um reporte sem medição, já é uma chamada. Uma chamada com mais de uma medição ou mais de um item de reporte é um sinal de identificador repetido ou de duplicidade ([VAL-42](../../01-requisitos/catalogo-de-validacoes.md#val42), [VAL-53](../../01-requisitos/catalogo-de-validacoes.md#val53)).

## Máquinas de estados

### Janela
```mermaid
stateDiagram-v2
  [*] --> ABERTA : primeiro evento da hora
  ABERTA --> FECHADA : relógio passa da marca d'água
  FECHADA --> REABERTA : evento atrasado
  REABERTA --> FECHADA : recalculadas as chaves afetadas (versão + 1)
```

<!-- svg: 03-design--classes--modelo-de-dominio--2.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--classes--modelo-de-dominio--2.svg)</sub>

### Lote de reporte
```mermaid
stateDiagram-v2
  [*] --> RECEBIDO : reporte.lote
  RECEBIDO --> VALIDADO : todos os itens validados
  VALIDADO --> RESPONDIDO : reporte.resposta
  RESPONDIDO --> [*]
```

<!-- svg: 03-design--classes--modelo-de-dominio--3.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--classes--modelo-de-dominio--3.svg)</sub>

### <a id="ocorrencia"></a>Ocorrência
```mermaid
stateDiagram-v2
  [*] --> ABERTA
  ABERTA --> EM_TRATAMENTO : analista assume
  EM_TRATAMENTO --> RESOLVIDA
  EM_TRATAMENTO --> ACEITA : com motivo
  EM_TRATAMENTO --> FALSO_POSITIVO : com motivo
  ABERTA --> RESOLVIDA_POR_DADO_ATRASADO : sistema
  ABERTA --> SUPERADA_POR_NOVA_VERSAO : sistema
  EM_TRATAMENTO --> RESOLVIDA_POR_DADO_ATRASADO : sistema
  EM_TRATAMENTO --> SUPERADA_POR_NOVA_VERSAO : sistema
  RESOLVIDA --> ABERTA : a falha volta
```

<!-- svg: 03-design--classes--modelo-de-dominio--4.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--classes--modelo-de-dominio--4.svg)</sub>

### Status oficial de um reporte (referência)
Como a PCM oficial trata cada item ([F05](../../00-visao-geral/referencias.md#f05)). O Validador PCM prevê o estado final; não o controla.

```mermaid
stateDiagram-v2
  [*] --> ACCEPTED
  [*] --> DISCARDED : formato
  ACCEPTED --> PAIRED
  ACCEPTED --> PAIRED_INCONSISTENT
  ACCEPTED --> UNPAIRED
  ACCEPTED --> DISCARDED : erro semântico
  UNPAIRED --> PAIRED
  UNPAIRED --> PAIRED_INCONSISTENT
  UNPAIRED --> SINGLE
  PAIRED_INCONSISTENT --> PAIRED : resolução (processo a definir)
  PAIRED --> [*]
  SINGLE --> [*]
  DISCARDED --> [*]
```

<!-- svg: 03-design--classes--modelo-de-dominio--5.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/03-design--classes--modelo-de-dominio--5.svg)</sub>
