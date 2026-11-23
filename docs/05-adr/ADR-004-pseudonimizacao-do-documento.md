# ADR-004: Pseudonimização do documento e eventos sem corpo

**Status:** Aceito
**Data:** 2026-11-22

## Contexto
O Validador PCM roda em produção sobre tráfego real ([PA06](../07-gerenciamento/perguntas.md#pa06)). Os eventos podem trazer o documento do cliente e o `consentId`. O Validador PCM não precisa saber quem é o cliente: precisa agrupar e parear chamadas.

## Decisão
- O documento (CPF ou CNPJ, inclusive o alfanumérico) chega e é guardado só como **HMAC-SHA256**, normalizado antes (sem pontuação, em maiúsculas), como na telemetria da POC.
- A chave é **única da plataforma**: um valor aleatório gerado pelo time de segurança, guardado no cofre de segredos, com versão e rotação. **Só a biblioteca de medição lê a chave.** O Validador PCM e o Validador MQD recebem o apelido pronto (`documentHash`) com a versão da chave (`hmacKeyVersion`) e veem o mesmo apelido para o mesmo cliente. No ambiente local, a chave é falsa e fixa.
- O Validador PCM recusa o evento que traz um documento em claro ([RN33](../01-requisitos/regras-de-negocio.md#rn33)).
- **Corpos de requisição e resposta não entram no Validador PCM.** A biblioteca envia ao Validador PCM só metadados; o corpo vai só ao Validador MQD.
- `consentId` e `fapiInteractionId` são guardados como chegam: são identificadores técnicos necessários ao pareamento e não identificam a pessoa sem outra base.
- Tela e exportação nunca mostram o hash inteiro; mostram um prefixo. A API devolve só o prefixo de 8 caracteres.
- A busca por pseudônimo chega pela API, com o hash pronto no corpo de um `POST`, nunca na URL ([ADR-008](ADR-008-api-atras-do-bff.md)). Quem calcula o hash da busca é o BFF, com o componente de pseudônimo do Coletor; o pedido para o BFF também ler a chave é decisão do Coletor. O Validador PCM continua sem ler a chave.
- O apelido da conta (`accountHash`) segue a mesma regra e a mesma chave, quando o Coletor passar a mandá-lo.

## Alternativas consideradas
- **Guardar o documento cifrado:** reversível, aumenta o risco sem ganho para o Validador PCM.
- **Não guardar nada do cliente:** impede ver concentração de problemas por cliente, útil na investigação.

## Consequências
Como só a biblioteca conhece a chave, o Validador PCM não tem segredo de cliente para proteger. A rotação muda o apelido do mesmo cliente; a `hmacKeyVersion` em cada registro deixa claro de qual época é cada apelido, e o agrupamento histórico cruza versões só por janela de convivência definida na rotação.
