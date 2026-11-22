# ADR-004: Pseudonimização do documento e eventos sem corpo

**Status:** Proposto
**Data:** 2026-11-22

## Contexto
O PCM roda em produção sobre tráfego real ([PA06](../07-gerenciamento/perguntas.md#pa06)). Os eventos podem trazer o documento do cliente e o `consentId`. O PCM não precisa saber quem é o cliente: precisa agrupar e parear chamadas.

## Decisão
- O documento (CPF ou CNPJ, inclusive o alfanumérico) chega e é guardado só como **HMAC-SHA256** com chave em cofre, normalizado antes (sem pontuação, em maiúsculas), como na telemetria da POC. Quem produz é responsável por já enviar o hash; o PCM recusa o evento que traz um documento em claro ([RN33](../01-requisitos/regras-de-negocio.md#rn33)).
- **Corpos de requisição e resposta não entram no PCM.** Quem precisar do conteúdo usa o MQD.
- `consentId` e `fapiInteractionId` são guardados como chegam: são identificadores técnicos necessários ao pareamento e não identificam a pessoa sem outra base.
- Tela e exportação nunca mostram o hash inteiro; mostram um prefixo.

## Alternativas consideradas
- **Guardar o documento cifrado:** reversível, aumenta o risco sem ganho para o PCM.
- **Não guardar nada do cliente:** impede ver concentração de problemas por cliente, útil na investigação.

## Consequências
A chave do HMAC é compartilhada entre os módulos que cruzam por cliente, e a rotação dela quebra o agrupamento histórico; a rotação precisa de plano.
