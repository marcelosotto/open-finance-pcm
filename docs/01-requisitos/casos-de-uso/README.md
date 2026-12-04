# Casos de Uso

Relacionados: [regras de negócio](../regras-de-negocio.md) · [requisitos](../requisitos.md) · [personas](../../00-visao-geral/personas.md) · [glossário](../glossario.md) · [cenários Gherkin](../gherkin/)

## Atores
| Ator | Descrição |
|---|---|
| **Analista de conformidade** | Acompanha prazos e divergências e trata ocorrências (Helena). |
| **Engenheiro de Open Finance** | Leva ao fornecedor de Open Finance o que o Validador PCM aponta no lote (Igor). |
| **SRE** | Recebe alertas de indicador (Júlia). |
| **Administrador** | Mantém regras, metas e tolerâncias. |
| **Produtor** | Quem entrega eventos: a biblioteca de medição do Coletor (CLIENT; SERVER adiado) e o importador do fornecedor de Open Finance (lote e resposta). |
| **Sistema** | Processos automáticos: fechamento de janela, projeções e alertas. |

## Diagrama

```mermaid
flowchart LR
  P([Produtor])
  A([Analista])
  E([Engenheiro de Open Finance])
  S([SRE])
  ADM([Administrador])
  SYS([Sistema])

  subgraph Entrada["Entrada"]
    UC01[UC01 Entregar eventos]
  end
  subgraph Validacao["Validação"]
    UC02[UC02 Validar o lote de reporte]
    UC03[UC03 Vigiar o prazo de envio]
    UC04[UC04 Conciliar medido e reportado]
    UC05[UC05 Estimar a contraparte]
    UC06[UC06 Comparar com a resposta oficial]
  end
  subgraph Acomp["Acompanhamento"]
    UC07[UC07 Calcular indicadores]
    UC08[UC08 Tratar ocorrência]
    UC09[UC09 Alertar]
    UC12[UC12 Investigar chamada]
    UC13[UC13 Analisar o desempenho das transmissoras]
  end
  subgraph Admin["Administração"]
    UC10[UC10 Manter regras e metas]
    UC11[UC11 Reprocessar período]
  end

  P --> UC01
  SYS --> UC02 & UC03 & UC04 & UC05 & UC06 & UC07 & UC09
  A --> UC08 & UC12
  E --> UC02 & UC12
  S --> UC09 & UC13
  E --> UC13
  ADM --> UC10 & UC11
```

<!-- svg: 01-requisitos--casos-de-uso--README--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/01-requisitos--casos-de-uso--README--1.svg)</sub>

## Status dos casos de uso
| Status | Significado |
|---|---|
| **Rascunho** | Escrito, ainda não revisado pela equipe. |
| **Em revisão** | Sendo validado; pode ter pontos em aberto. |
| **Aprovado** | Revisado ponto a ponto, sem perguntas em aberto. Pronto para virar spec. |
| **Adiado** | Fora desta versão. |

Todos começam como **Rascunho**.

## Entrada

### <a id="uc01"></a>UC01 — Entregar eventos
- **Status:** Rascunho
- **Ator:** Produtor
- **Objetivo:** entregar medições e lotes de reporte sem depender do Validador PCM.
- **Fluxo principal:** 1. O produtor junta eventos num lote de até 5.000. 2. Envia ao ingestor do Validador PCM, no fluxo do evento. 3. O Validador PCM confere o contrato, grava o lote no log e responde `202`. 4. O consumidor valida e grava no ClickHouse.
- **Fluxo alternativo — evento recusado:** evento fora do contrato ou com documento em claro volta na lista `rejected` do `202`, por posição; os demais do lote entram ([RN33](../regras-de-negocio.md#rn33)). Lote inteiro inválido (não é array, gzip corrompido) → `400`.
- **Fluxo alternativo — reenvio:** o produtor reenvia um lote já aceito; os eventos repetidos são ignorados pelo `eventId`.
- **Exceções:** cota do produtor excedida → `429` com `Retry-After`; log indisponível → `503`, e o produtor guarda e tenta de novo.
- **Pós-condição:** o evento está durável e vai ser processado, mesmo que o Validador PCM caia ([RNF04](../requisitos.md#rnf04)).
- **Regras:** [contrato de entrada](../contrato-de-entrada.md), [ADR-002](../../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md).

## Validação

### <a id="uc02"></a>UC02 — Validar o lote de reporte
- **Status:** Rascunho
- **Ator:** Sistema; Engenheiro de Open Finance consulta o resultado
- **Objetivo:** achar antes do envio o que a PCM oficial vai descartar ou notificar.
- **Fluxo principal:** 1. Chega um `reporte.lote`. 2. O Validador PCM aplica as validações de campo e de qualidade vigentes a cada item. 3. Grava o resultado por item, com a validação e a versão. 4. Agrupa as falhas em ocorrências ([RN70](../regras-de-negocio.md#rn70)).
- **Fluxo alternativo — lote grande demais:** acima de 5.000 itens, ocorrência crítica do lote inteiro ([VAL-19](../catalogo-de-validacoes.md#val19)).
- **Fluxo alternativo — já enviado:** se o lote chega depois do envio, a validação vale igual e serve para corrigir o reenvio dentro de 7 dias.
- **Pós-condição:** cada item tem previsão `ACCEPTED` ou `DISCARDED` e as notificações previstas.
- **Regras:** [RN10](../regras-de-negocio.md#rn10) a [RN19](../regras-de-negocio.md#rn19), [RN30](../regras-de-negocio.md#rn30) a [RN32](../regras-de-negocio.md#rn32).
- **Exemplo:** Igor vê que 1.200 itens de `GET /accounts/v2/accounts/{accountId}/balances` estão com o caminho real no `endpoint` ([VAL-06](../catalogo-de-validacoes.md#val06)) e aciona o fornecedor de Open Finance para corrigir o mapeamento antes das 08:00.

### <a id="uc03"></a>UC03 — Vigiar o prazo de envio
- **Status:** Rascunho
- **Ator:** Sistema
- **Objetivo:** avisar antes de o SLA D+1 ou o de 7 dias estourar.
- **Fluxo principal:** 1. A cada ciclo, o Validador PCM conta, por endpoint e método, os eventos medidos do dia e os já enviados. 2. Projeta o SLA D+1. 3. Abre ocorrência para eventos sem envio a menos da antecedência configurada e para projeção abaixo da meta.
- **Fluxo alternativo — sétimo dia:** evento ainda sem envio perto de 7 dias gera ocorrência crítica, porque depois disso não pode mais ser enviado ([RN22](../regras-de-negocio.md#rn22)).
- **Fluxo alternativo — tolerância do mês:** o Validador PCM avisa quando os dias perdidos do mês se aproximam do limite ([RN25](../regras-de-negocio.md#rn25)).
- **Regras:** [RN20](../regras-de-negocio.md#rn20) a [RN25](../regras-de-negocio.md#rn25).
- **Exemplo:** às 06:00, Helena recebe "Consentimentos `POST /consents`: 4% do dia ainda sem envio; projeção do SLA D+1 em 96%, abaixo da meta interna de 98%".

### <a id="uc04"></a>UC04 — Conciliar medido e reportado
- **Status:** Rascunho
- **Ator:** Sistema
- **Objetivo:** garantir que o reporte diz o que de fato aconteceu.
- **Fluxo principal:** 1. Ao fechar uma janela, o Validador PCM junta medição e reporte pela chave `fapiInteractionId` + `role`. 2. Classifica cada chave como coerente, faltando, sem medição, duplicada ou com campo diferente. 3. Abre ocorrências por classe. Cada ocorrência é evidência para acionar o fornecedor de Open Finance ([PR09](../../00-visao-geral/premissas.md#pr09)).
- **Fluxo alternativo — sem acesso antes do envio:** o lote e a resposta chegam pelo importador em D+1, e a conciliação roda depois do fato ([PA25](../../07-gerenciamento/perguntas.md#pa25)).
- **Fluxo alternativo — dado atrasado:** um evento que chega depois do fechamento reabre só as chaves afetadas ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)).
- **Regras:** [RN36](../regras-de-negocio.md#rn36) a [RN39](../regras-de-negocio.md#rn39).

### <a id="uc05"></a>UC05 — Estimar a contraparte
- **Status:** Rascunho
- **Ator:** Sistema
- **Objetivo:** prever o status de pareamento que a PCM oficial vai dar e apontar a causa provável.
- **Fluxo principal:** 1. Para cada chamada medida, o Validador PCM monta o reporte esperado da contraparte. 2. Compara com o reporte da instituição nos cinco campos oficiais. 3. Aplica os riscos de divergência conhecidos. 4. Grava a previsão (PAIRED, PAIRED_INCONSISTENT, UNPAIRED ou SINGLE) com a validação que a justificou.
- **Fluxo alternativo — papel SERVER:** a instituição prevê a própria condição de faltante: chamadas recebidas e fora do lote ([VAL-58](../catalogo-de-validacoes.md#val58)).
- **Pós-condição:** toda previsão é marcada como estimativa ([RN42](../regras-de-negocio.md#rn42)).
- **Regras:** [RN40](../regras-de-negocio.md#rn40) a [RN46](../regras-de-negocio.md#rn46).
- **Exemplo:** o Banco Beta demora mais de 15 s; a biblioteca mede 408 com 15.020 ms e o fornecedor reporta o mesmo. O Validador PCM prevê PAIRED_INCONSISTENT tolerado no SLA de 7 dias ([VAL-50](../catalogo-de-validacoes.md#val50)), e Lucas vê a concentração no Banco Beta.

### <a id="uc06"></a>UC06 — Comparar com a resposta oficial
- **Status:** Rascunho
- **Ator:** Sistema
- **Objetivo:** medir o acerto do Validador PCM e achar regra desatualizada.
- **Fluxo principal:** 1. Chega a `reporte.resposta` de um lote. 2. O Validador PCM compara, item a item, o status oficial com a previsão. 3. Item previsto `ACCEPTED` e descartado vira ocorrência de defeito do Validador PCM ([VAL-46](../catalogo-de-validacoes.md#val46)). 4. Itens descartados entram no acompanhamento de reenvio ([VAL-34](../catalogo-de-validacoes.md#val34)).
- **Regras:** [RN34](../regras-de-negocio.md#rn34), [RN35](../regras-de-negocio.md#rn35).

## Acompanhamento

### <a id="uc07"></a>UC07 — Calcular indicadores
- **Status:** Rascunho
- **Ator:** Sistema
- **Objetivo:** mostrar os números que o ecossistema vai publicar, antes dele.
- **Fluxo principal:** 1. A cada fechamento de janela e no fim do dia, o Validador PCM recalcula os indicadores de [RN60](../regras-de-negocio.md#rn60). 2. Compara com a meta interna e a oficial. 3. Abre ocorrência quando passa de um limite.
- **Regras:** [RN60](../regras-de-negocio.md#rn60) a [RN64](../regras-de-negocio.md#rn64).

### <a id="uc08"></a>UC08 — Tratar ocorrência
- **Status:** Rascunho
- **Ator:** Analista de conformidade
- **Objetivo:** dar dono e destino a cada problema.
- **Fluxo principal:** 1. Abre a ocorrência. 2. Vê regra, evidência e, se houver contraparte, os dois lados ([UI04](../interface.md#ui04)). 3. Assume e muda para `EM_TRATAMENTO`. 4. Resolve, aceita o risco ou marca falso positivo, com motivo.
- **Fluxo alternativo — reabertura:** a mesma falha volta depois de resolvida; a ocorrência reabre com a nova evidência.
- **Exceções:** aceitar ou marcar falso positivo sem motivo → recusado.
- **Regras:** [RN70](../regras-de-negocio.md#rn70) a [RN74](../regras-de-negocio.md#rn74).

### <a id="uc09"></a>UC09 — Alertar
- **Status:** Rascunho
- **Ator:** Sistema; SRE recebe
- **Objetivo:** levar o crítico a quem age, sem ruído.
- **Fluxo principal:** 1. Uma ocorrência abre ou muda de severidade. 2. O Validador PCM envia o alerta pelo nível: vermelho no painel, no chat do time e na ferramenta de incidentes, com cópia para conformidade quando houver impacto regulatório. 3. Enquanto ela estiver aberta, não repete.
- **Fluxo alternativo — amarelo:** painel e chat do time.
- **Fluxo alternativo — informativo:** só no painel.
- **Regras:** [RN73](../regras-de-negocio.md#rn73).

### <a id="uc13"></a>UC13 — Analisar o desempenho das transmissoras
- **Status:** Rascunho
- **Ator:** SRE ou Engenheiro de Open Finance (Júlia, Igor)
- **Objetivo:** saber, por transmissora e endpoint, se ela está conforme com a regra oficial de disponibilidade e tempo de resposta, e descer do número ruim até as chamadas que o causam.
- **Fluxo principal:**
  1. Abre o desempenho do mês corrente: uma linha por transmissora, com os endpoints conformes, dentro da tolerância e não conformes, a disponibilidade e o pior P95 ([UI10](../interface.md#ui10)).
  2. Abre uma transmissora: os endpoints dela, do pior para o melhor, cada um com a situação do mês e um quadrado por dia ([UI11](../interface.md#ui11)).
  3. Abre um endpoint: os dias, com chamadas, P95 contra o SLA, disponibilidade, erros por status e código, e a série por hora do dia escolhido ([UI12](../interface.md#ui12)).
  4. Abre um erro ou um dia lento: até 5 chamadas de exemplo ([RN58](../regras-de-negocio.md#rn58)).
  5. Abre uma chamada: vai para a investigação ([UC12](#uc12)).
- **Fluxo alternativo — limites:** a transmissora tem muitos 429, 423 ou 529; o quadro de limites mostra quando começou e em que endpoint, sem misturar com a taxa de erro ([RN55](../regras-de-negocio.md#rn55)).
- **Fluxo alternativo — dia aberto:** o dia corrente aparece como "provisório" ([RN64](../regras-de-negocio.md#rn64)).
- **Exceções:** sem chamadas no período → "nenhuma chamada medida a esta transmissora no período".
- **Pós-condição:** dia não conforme e disponibilidade abaixo do mínimo viram ocorrência ([VAL-65](../catalogo-de-validacoes.md#val65) a [VAL-69](../catalogo-de-validacoes.md#val69)).
- **Regras:** [RN48](../regras-de-negocio.md#rn48) a [RN59](../regras-de-negocio.md#rn59).
- **Exemplo:** Júlia vê o Banco Beta com 3 endpoints não conformes no mês. Abre o banco: `GET /accounts/v2/accounts/{accountId}/balances` teve P95 de 2.100 ms ontem, acima de 1.800 ms (1.500 ms × 1,2). Abre o dia: 4% das chamadas acabaram em 408 depois de 15 s, todas entre 10:00 e 10:40. Abre uma chamada de exemplo e leva o `fapiInteractionId` ao Banco Beta.

### <a id="uc12"></a>UC12 — Investigar chamada
- **Status:** Rascunho
- **Ator:** Analista ou Engenheiro de Open Finance
- **Objetivo:** ver tudo sobre uma chamada num só lugar.
- **Fluxo principal:** 1. Informa o `fapiInteractionId`. 2. Vê medição, item do lote, resposta oficial, previsão e ocorrências ([UI05](../interface.md#ui05)).
- **Exceções:** identificador desconhecido → "nenhum evento com este identificador nos últimos N dias".

## Administração

### <a id="uc10"></a>UC10 — Manter regras e metas
- **Status:** Rascunho
- **Ator:** Administrador
- **Objetivo:** acompanhar as releases da PCM oficial sem deploy.
- **Fluxo principal:** 1. Abre o cadastro (lista de endpoints, matriz de `additionalInfo`, validação, meta ou tolerância). 2. Altera e vê o que muda. 3. Salva uma nova versão, com motivo.
- **Exceções:** meta interna mais frouxa que a oficial → recusada ([PR01](../../00-visao-geral/premissas.md#pr01)).
- **Regras:** [RN80](../regras-de-negocio.md#rn80), [RN81](../regras-de-negocio.md#rn81).

### <a id="uc11"></a>UC11 — Reprocessar período
- **Status:** Rascunho
- **Ator:** Administrador
- **Objetivo:** aplicar uma regra nova ao passado recente.
- **Fluxo principal:** 1. Escolhe período, versão e motivo. 2. O Validador PCM roda a versão sobre a tabela bruta. 3. Encerra ocorrências superadas e abre as novas, com histórico.
- **Exceções:** período fora da retenção da tabela bruta → recusado.
- **Regras:** [RN82](../regras-de-negocio.md#rn82), [ADR-005](../../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md).
