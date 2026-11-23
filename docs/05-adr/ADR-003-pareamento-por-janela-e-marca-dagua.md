# ADR-003: Pareamento por janela com marca d'água

**Status:** Proposto
**Data:** 2026-11-22

Relacionados: [ADR-002](ADR-002-ingestao-por-endpoint-e-log-duravel.md) · [sequência 02](../03-design/sequencia/02-pareamento.md) · [regras de pareamento](../01-requisitos/regras-de-negocio.md#pareamento)

## Contexto
O Validador PCM cruza fluxos diferentes da mesma chamada: o medido e o reportado, e o lado da instituição com o que se espera da contraparte. Os fluxos chegam fora de ordem e em momentos diferentes. O lote de reporte, em particular, pode chegar horas depois da chamada, dentro do prazo oficial ([RN20](../01-requisitos/regras-de-negocio.md#rn20)). Se o Validador PCM decidir cedo demais, aponta "evento faltando" que só estava atrasado; se decidir tarde demais, o aviso perde o valor.

## Decisão
1. **Chave de pareamento:** o `fapiInteractionId` da chamada, junto com o papel e a contraparte ([RN40](../01-requisitos/regras-de-negocio.md#rn40)).
2. **Janela pela hora do evento:** a chamada pertence à janela da hora em que aconteceu, e não à hora em que o evento chegou ao Validador PCM.
3. **Marca d'água:** uma janela só **fecha** quando o relógio passa do fim dela, mais o prazo oficial de reporte, mais uma margem configurável. Antes disso, o resultado é **provisório**: o Validador PCM mostra "ainda dentro do prazo" e "vai estourar o prazo em X", mas não "faltando".
4. **Dado atrasado:** um evento que chega depois do fechamento **reabre** a janela, recalcula só as chaves afetadas e grava uma nova versão do resultado. A ocorrência antiga é encerrada como "resolvida por dado atrasado", com histórico.
5. **Onde roda:** em consultas periódicas no ClickHouse sobre a tabela bruta, e não no broker. O broker garante entrega; o pareamento é uma consulta repetível ([PR07](../00-visao-geral/premissas.md#pr07)).
6. **Pré-pareamento opcional:** como o log é particionado pela chave ([ADR-002](ADR-002-ingestao-por-endpoint-e-log-duravel.md)), o consumidor pode casar em memória os pares que chegam juntos, para avisar em segundos. O resultado definitivo é sempre o da consulta.

## Alternativas consideradas
- **Janela pela hora de chegada:** simples, mas um atraso de transporte vira divergência falsa.
- **Pareamento só no stream, com estado em memória:** rápido, mas perde estado numa queda, não reprocessa regra nova e exige janelas de horas em memória.
- **Fechar só no fim do dia:** elimina o falso "faltando", mas o aviso chega tarde demais para agir dentro do prazo.

## Consequências
Resultados têm versão e situação (provisório ou fechado), e telas e alertas precisam mostrar a diferença. A margem da marca d'água é um parâmetro de produto, revisto com dados reais.
