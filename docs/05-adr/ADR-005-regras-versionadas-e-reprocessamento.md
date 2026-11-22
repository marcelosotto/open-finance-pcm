# ADR-005: Regras versionadas e reprocessamento

**Status:** Proposto
**Data:** 2026-11-22

## Contexto
As regras oficiais da PCM mudam de versão, e a interpretação delas pode ser corrigida depois de revisão. Uma regra nova precisa valer para o passado recente, para mostrar se o problema já existia. Ao mesmo tempo, uma ocorrência já tratada não pode mudar sem rastro.

## Decisão
- Cada validação é uma **regra com identificador e versão** (`VAL-xx@n`), descrita no [catálogo de validações](../01-requisitos/catalogo-de-validacoes.md). Toda ocorrência guarda a regra e a versão que a geraram.
- Mudar uma regra cria uma versão nova; a antiga fica no histórico.
- **Reprocessar** é rodar a versão nova sobre um período da tabela bruta. O resultado novo convive com o antigo: ocorrências que deixam de existir são encerradas como "superadas por nova versão", e as novas nascem abertas.
- O reprocessamento é pedido pela administração, com período e motivo, e fica no histórico.

## Alternativas consideradas
- **Regra só para frente:** simples, mas esconde se o problema já existia.
- **Reescrever o passado:** perde a rastreabilidade do que foi visto e tratado.

## Consequências
A tabela bruta precisa reter pelo menos o período que se quer reprocessar ([PA08](../07-gerenciamento/perguntas.md#pa08)).
