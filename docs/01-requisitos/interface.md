# Comportamento de tela

Detalhes de interface que **não são regra de negócio**. O Validador PCM é um menu do back-office comum da plataforma ([PA10](../07-gerenciamento/perguntas.md#pa10)), no portal interno da instituição. As telas são do back-office; o Validador PCM entrega os dados pela [API](../02-arquitetura/api.md). Como construir as telas está no [guia de front-end](../08-front-end/README.md).

| ID | Tela | Comportamento | Regra |
|---|---|---|---|
| <a id="ui01"></a>UI01 | Visão geral | Um cartão por indicador, com valor, meta interna, meta oficial e cor (verde, amarelo, vermelho). Cartão provisório traz a etiqueta "provisório" e a hora da marca d'água. | [RN61](regras-de-negocio.md#rn61), [RN64](regras-de-negocio.md#rn64) |
| <a id="ui02"></a>UI02 | Prazo de hoje | Contagem regressiva até as 08:00 de D+1, eventos ainda sem envio por endpoint e método, e a projeção do SLA D+1. | [RN23](regras-de-negocio.md#rn23), [RN24](regras-de-negocio.md#rn24) |
| <a id="ui03"></a>UI03 | Ocorrências | Lista filtrável por severidade, estado, validação, papel, contraparte, endpoint e dia. Abrir uma ocorrência mostra a regra, a evidência e o histórico. | [RN70](regras-de-negocio.md#rn70) a [RN72](regras-de-negocio.md#rn72) |
| <a id="ui04"></a>UI04 | Ocorrência com contraparte | Duas colunas: "Instituição A mediu e reportou" e "a contraparte deve reportar (estimativa)", com o campo divergente destacado. | [RN74](regras-de-negocio.md#rn74) |
| <a id="ui05"></a>UI05 | Investigar chamada | Busca por `fapiInteractionId`: medição, item do lote, resposta da PCM oficial, previsão de pareamento e ocorrências ligadas. O documento aparece só como prefixo do hash. | [ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md) |
| <a id="ui06"></a>UI06 | Contrapartes | Uma linha por participante, com volume, pareamento estimado e divergências abertas, para levar ao fórum do ecossistema. | [RN45](regras-de-negocio.md#rn45) |
| <a id="ui07"></a>UI07 | Regras | Lista de endpoints aceitos, matriz de `additionalInfo`, validações, metas e tolerâncias, cada um com versão e histórico. Mudar pede confirmação e mostra o que muda. | [RN80](regras-de-negocio.md#rn80) |
| <a id="ui08"></a>UI08 | Reprocessar | Período, versão da regra e motivo; mostra o progresso e o resumo do que abriu e fechou. | [RN82](regras-de-negocio.md#rn82) |
| <a id="ui09"></a>UI09 | Todas | No topo, duas ou três linhas dizem para que a tela serve. Todo número estimado leva a etiqueta "estimativa". | [PR02](../00-visao-geral/premissas.md#pr02) |
