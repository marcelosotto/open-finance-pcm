# Feature Specification: Fundação e ingestão

**Feature Branch**: `main` (commit direto na branch do checkout)

**Created**: 2026-12-04

**Status**: Draft

**Input**: User description: "Fundação e ingestão: monólito modular, portões no contêiner do SDK, docker compose local, ingestor próprio (HTTP, JSON gzip, 202 com rejected), Kafka (Redpanda local), consumidor em lote e tabela bruta no ClickHouse; a API mínima que o BFF já chama (participantes e chamadas/consultas) e a troca do dublê do PCM no compose do back-office. Usar docs/ e recebimento-de-eventos.feature. Nome curto: fundacao-e-ingestao"

**Fontes**: [UC01](../../docs/01-requisitos/casos-de-uso/README.md#uc01) · [recebimento-de-eventos.feature](../../docs/01-requisitos/gherkin/recebimento-de-eventos.feature) · [contrato de entrada](../../docs/01-requisitos/contrato-de-entrada.md) · [API](../../docs/02-arquitetura/api.md) (P-01, P-02, P-08, T-02 a T-11) · [ADR-002](../../docs/05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md) · [ADR-004](../../docs/05-adr/ADR-004-pseudonimizacao-do-documento.md) · [ADR-008](../../docs/05-adr/ADR-008-api-atras-do-bff.md) · RN09, RN13, RN19, RN33, RN81 · RNF01 a RNF05, RNF07, RNF09 a RNF11, RNF13

## User Scenarios & Testing *(mandatory)*

### User Story 1 - O Coletor entrega as medições sem esperar o Validador PCM (Priority: P1)

O Coletor mede cada chamada que a instituição faz às transmissoras (pelo gateway e pela coleta ativa) e
entrega essas medições ao Validador PCM em lotes. Ele precisa de uma resposta rápida que diga o que
entrou e o que foi recusado, sem esperar nenhuma validação, e sem perder nada que foi aceito.

**Why this priority**: sem a medição guardada, nenhuma tela e nenhum indicador do Validador PCM existe.
É a base de todas as specs seguintes (002 desempenho das transmissoras em diante).

**Independent Test**: enviar lotes de exemplo ao ingestor no ambiente local e conferir a resposta e os
eventos gravados na tabela bruta.

**Acceptance Scenarios**:

1. **Given** um lote com 500 eventos `chamada.capturada` válidos com `role` = `CLIENT`, **When** o Coletor envia o lote, **Then** a resposta é `202` com `rejected` vazio e os 500 eventos ficam no log e, depois, na tabela bruta.
2. **Given** um lote de 10 eventos em que o terceiro traz o documento "123.456.789-09" em claro, **When** o lote é enviado, **Then** a resposta é `202`, `rejected` aponta só a posição 3 e os outros 9 entram (RN33).
3. **Given** um lote de 5 eventos em que o segundo traz o corpo da resposta, **When** o lote é enviado, **Then** `rejected` aponta só a posição 2 (ADR-004).
4. **Given** um evento de timeout com `statusCode` 0, **When** o lote é enviado, **Then** o evento é recusado com o motivo de que o timeout de 15 s é 408 e a falha sem status deixa o campo vazio (RN13).
5. **Given** um evento com `consentId` e `personType` dentro de `additionalInfo`, **When** o lote é enviado, **Then** o evento é gravado com `additionalInfo` como chegou e o `consentId` fica disponível em coluna própria (RN19).
6. **Given** um lote de 3 eventos em que o segundo traz `consentId` no primeiro nível, **When** o lote é enviado, **Then** `rejected` aponta só a posição 2 e o motivo diz que `consentId` vai dentro de `additionalInfo`.
7. **Given** um lote de 3 eventos em que o primeiro traz `environment` de outro ambiente, **When** o lote é enviado, **Then** `rejected` aponta só a posição 1 (RN09).
8. **Given** 100 eventos com `source` = `carga`, **When** o lote é enviado, **Then** os 100 são gravados com `source` = `carga` e ficam marcados para não entrar em conciliação, indicadores nem ocorrências (RN09).
9. **Given** um lote de 100 eventos já aceito, **When** o Coletor reenvia o mesmo lote com os mesmos `eventId`, **Then** a resposta é `202` e continuam 100 eventos gravados.
10. **Given** um lote que, depois do gzip, é um objeto JSON e não um array, **When** o lote é enviado, **Then** a resposta é `400` e nada entra no log.
11. **Given** um produtor acima da cota de ingestão do minuto, **When** envia mais um lote, **Then** a resposta é `429` com `Retry-After`.
12. **Given** o consumidor parado, **When** o Coletor envia 10 lotes, **Then** todos recebem `202` e o atraso do consumidor aparece na observabilidade (PR04).
13. **Given** a medição de uma chamada que chega 3 horas depois da chamada, **When** ela é gravada, **Then** fica na hora da chamada (`timestamp`), não na hora da chegada.

---

### User Story 2 - O back-office consulta participantes e chamadas medidas (Priority: P2)

O BFF do back-office já chama o Validador PCM para mostrar o nome dos bancos e para a busca do
atendimento por cliente, conta, consentimento ou `fapiInteractionId`. Hoje quem responde é um dublê.
Com esta história, quem responde é o Validador PCM real, com as chamadas que o Coletor mediu de fato.

**Why this priority**: entrega valor visível no portal logo depois da ingestão e prova o caminho
completo Coletor → Validador PCM → BFF → portal.

**Independent Test**: com eventos gravados, chamar `GET /api/v1/participantes` e
`POST /api/v1/chamadas/consultas` com o token de serviço local e conferir a resposta; depois, abrir a
busca do atendimento no portal.

**Acceptance Scenarios**:

1. **Given** o cadastro de participantes carregado, **When** o BFF chama `GET /api/v1/participantes`, **Then** vêm o `organisationId`, o nome e os papéis de cada participante, em lista paginada por cursor (P-08, RN81).
2. **Given** um `organisationId` desconhecido, **When** o BFF chama `GET /api/v1/participantes/{organisationId}`, **Then** a resposta é `404` em `application/problem+json`.
3. **Given** chamadas medidas com o `consentId` "urn:bancoalfa:C1DD33123", **When** o BFF consulta por esse `consentId` em `POST /api/v1/chamadas/consultas` numa janela de 7 dias, **Then** vêm essas chamadas com os nomes oficiais dos campos e, no lugar de cada hash, só o prefixo de 8 caracteres (P-02, T-08).
4. **Given** uma consulta com dois critérios ao mesmo tempo, ou janela maior que 90 dias, **When** o BFF envia, **Then** a resposta é `422` com `errors[]` por campo.
5. **Given** um pedido sem o token de serviço, **When** chega à API, **Then** a resposta é `401`; com outra identidade, `403` (T-02).
6. **Given** qualquer pedido com `X-Correlation-Id`, **When** a API responde, **Then** devolve o mesmo `X-Correlation-Id` e o registra nos logs (T-03).
7. **Given** o ClickHouse ou o MongoDB fora do ar, **When** alguém chama `GET /saude/pronto`, **Then** a resposta indica que o serviço não está pronto; `GET /saude/vivo` continua respondendo (T-10).

---

### User Story 3 - O Validador PCM real sobe no ambiente local do back-office (Priority: P3)

Quem desenvolve sobe o ambiente local do back-office e passa a ter o Validador PCM de verdade no lugar
do dublê, recebendo a medição do Coletor real, que chama os bancos do Simulador.

**Why this priority**: fecha o "tudo roda local" (RNF11) e deixa o ambiente pronto para a spec 002 e
para a tela T27.

**Independent Test**: subir o perfil do PCM no compose do back-office, deixar o Coletor rodar a coleta
contra o Simulador e ver as chamadas na busca do atendimento do portal.

**Acceptance Scenarios**:

1. **Given** o compose do back-office com o perfil do Validador PCM, **When** o ambiente sobe, **Then** o Validador PCM real atende pelo mesmo nome e porta que o dublê usava, com o mesmo token de serviço local, e o BFF não muda nada.
2. **Given** o Coletor apontando para o ingestor real, **When** a coleta roda contra o Simulador, **Then** as chamadas medidas aparecem na consulta do BFF em até 1 minuto.
3. **Given** o repositório do Validador PCM, **When** alguém sobe o `docker compose` dele sozinho, **Then** ingestor, log, banco de eventos e banco de cadastro sobem sem nenhuma dependência externa.

---

### User Story 4 - Portões de qualidade rodam no contêiner (Priority: P3)

Quem desenvolve roda um script só que restaura, compila com avisos como erro, confere a formatação,
roda os testes com cobertura e procura termos proibidos nos arquivos alterados e na mensagem de commit.

**Why this priority**: a constituição (VIII, X) exige o portão antes de cada commit; sem ele, as specs
seguintes não têm como provar a cobertura.

**Independent Test**: rodar o script de portões numa árvore limpa (passa) e numa árvore com um termo
proibido, um aviso de compilação ou cobertura abaixo da meta (falha com a causa).

**Acceptance Scenarios**:

1. **Given** a árvore limpa, **When** o script de portões roda, **Then** todos os portões passam e a cobertura é mostrada.
2. **Given** um arquivo alterado com um termo proibido, **When** o script roda, **Then** ele falha e diz o arquivo e a linha.
3. **Given** cobertura do domínio abaixo de 100% ou total abaixo de 80%, **When** o script roda, **Then** ele falha.

---

### Edge Cases

- Lote acima de 5.000 eventos ou de 5 MB: `413`, nada entra.
- Gzip corrompido: `400`, nada entra.
- `schemaVersion` com MAJOR diferente do aceito: o evento é recusado por posição.
- `eventType` diferente de `chamada.capturada` no fluxo da biblioteca: recusado por posição.
- Produtor sem credencial: `401`; produtor escrevendo em fluxo que não é dele: `403`.
- Log indisponível: `503`, e o produtor reenvia o lote inteiro.
- `processTimespan` igual a zero ou negativo: recusado por posição (contrato: "maior que zero").
- `statusCode` vazio com `outcome` = `response`: recusado; `statusCode` vazio só vale com `connection-failure` ou `cancelled-before-send`.
- `documentHash` ou `accountHash` fora do formato de 64 hex: recusado; com hash e sem `hmacKeyVersion`: recusado.
- Evento com `role` = `SERVER`: aceito e gravado como chegou (o fluxo é o mesmo), mas nenhum produtor envia hoje; o papel SERVER segue adiado (RN03).
- Evento com `timestamp` mais de 7 dias no passado: gravado, marcado como atrasado.
- Mesmo `eventId` em dois lotes diferentes: gravado uma vez só.
- Consulta da API com `limite` acima de 500: `422`.

## Requirements *(mandatory)*

### Functional Requirements

**Ingestão**

- **FR-001**: O ingestor MUST receber `POST /ingestao/v1/chamada.capturada` com um array JSON comprimido em gzip, até 5.000 eventos ou 5 MB.
- **FR-002**: O ingestor MUST responder `202` só depois de o lote estar gravado no log durável, com o corpo `{"rejected":[{"index":N,"reason":"..."}]}` (lista vazia quando tudo entrou), sem esperar nenhuma validação além da do contrato.
- **FR-003**: O ingestor MUST validar cada evento contra o contrato de entrada 0.5.0 (envelope e `chamada.capturada`) e recusar por posição, com motivo legível, o evento que violar o contrato; os demais entram (aceite parcial).
- **FR-004**: O ingestor MUST recusar por posição o evento com documento em claro, corpo de requisição ou resposta, credencial, query string em `path`, propriedade de `additionalInfo` no primeiro nível, `statusCode` 0, `environment` diferente do dele ou MAJOR de `schemaVersion` diferente.
- **FR-005**: O ingestor MUST responder `400` para lote que não é array JSON ou gzip corrompido, `401` sem credencial, `403` para fluxo que não é do produtor, `413` acima do limite, `429` com `Retry-After` acima da cota do produtor e `503` com o log indisponível.
- **FR-006**: O ingestor MUST NOT expor o broker aos produtores; nenhum produtor fala com o log diretamente.
- **FR-007**: O consumidor MUST ler o log em lote e gravar cada evento aceito na tabela bruta de medições, de forma idempotente pelo `eventId`.
- **FR-008**: A tabela bruta MUST guardar todos os campos do contrato 0.5.0, mais `source`, `producer` e a hora de chegada, com `additionalInfo` como chegou e `consentId` e `errorCodes` também em colunas próprias, e organizar os eventos pela hora da chamada (`timestamp`), não pela chegada.
- **FR-009**: Eventos com `source` = `carga` MUST ser gravados com essa marca, para que nenhuma spec seguinte os conte em conciliação, indicadores ou ocorrências.
- **FR-010**: O sistema MUST expor em métricas o atraso do consumidor, os eventos aceitos e os recusados por motivo (RNF10).

**API para o BFF**

- **FR-011**: A API MUST aceitar pedidos só do BFF, com o token de serviço (no local, o token de teste fixo já usado pelo BFF): `401` sem ele, `403` com outra identidade.
- **FR-012**: A API MUST devolver o `X-Correlation-Id` recebido e registrá-lo nos logs, e aceitar `X-Usuario` e `X-Perfil` como informativos.
- **FR-013**: A API MUST oferecer `GET /api/v1/participantes` (lista paginada por cursor) e `GET /api/v1/participantes/{organisationId}` (`404` quando não existe), com nome e papéis do cadastro de participantes.
- **FR-014**: A API MUST oferecer `POST /api/v1/chamadas/consultas` com **um** critério (`documentHashes[]`, `accountHashes[]`, `consentId` ou `fapiInteractionId`), `de`, `ate` (até 90 dias), `role`, `limite` (padrão 100, até 500) e `cursor`, devolvendo as medições com os nomes oficiais e só o prefixo de 8 caracteres de cada hash; qualquer violação dá `422` com `errors[]`.
- **FR-015**: A API MUST NOT registrar em log o corpo das consultas por pseudônimo.
- **FR-016**: A API MUST responder erros em `application/problem+json` e oferecer `GET /saude/vivo` e `GET /saude/pronto`.
- **FR-017**: O contrato OpenAPI 3.1 do Validador PCM MUST descrever essas rotas exatamente como implementadas, e a cópia usada pelo back-office MUST ser atualizada a partir dele.
- **FR-018**: No ambiente local, o cadastro de participantes MUST ser carregado da lista de transmissoras do Coletor (`GET /api/v1/transmissoras`: `organisationId` e `nome`), com o papel transmissora, atualizado de tempos em tempos e mantido como está se o Coletor estiver fora do ar; a Instituição A entra pela configuração como receptora. Em produção, a fonte é o Diretório (RN81, PA32).

**Execução local e portões**

- **FR-019**: O repositório MUST subir inteiro com `docker compose`: ingestor, consumidor e API (uma imagem só), log, banco de eventos e banco de cadastro.
- **FR-020**: O compose do back-office MUST trocar o dublê do Validador PCM pelo Validador PCM real, que atende pelo mesmo nome e porta (`pcm:8080`), e apontar o Coletor para o ingestor real no lugar do ingestor falso.
- **FR-021**: O repositório MUST ter o script de portões que roda no contêiner do SDK .NET: restore, build com avisos como erro, formatação, testes com cobertura (100% no domínio, 80% no total) e varredura de termos proibidos nos arquivos alterados e na mensagem de commit.
- **FR-022**: Os cenários de [recebimento-de-eventos.feature](../../docs/01-requisitos/gherkin/recebimento-de-eventos.feature) desta spec MUST rodar como testes automatizados; os de integração MUST usar contêineres descartáveis, sem nada externo.

### Key Entities

- **Lote**: array de eventos enviado por um produtor num `POST`; tem tamanho, produtor e o resultado (aceitos e `rejected`).
- **Medição (`chamada.capturada`)**: uma chamada HTTP da instituição a uma transmissora, com os campos do contrato 0.5.0; identificada por `eventId`, ligada à chamada por `fapiInteractionId` e à transmissora por `serverOrgId`.
- **Recusa**: posição no lote e motivo legível.
- **Produtor**: quem envia (hoje, o Coletor), com a credencial, os fluxos permitidos e a cota por minuto.
- **Participante**: `organisationId`, nome e papéis (transmissora, receptora).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% dos eventos que receberam `202` aparecem na tabela bruta, inclusive depois de derrubar e subir o consumidor no meio do envio.
- **SC-002**: O ingestor responde o `202` em até 50 ms no p99 com o log saudável (RNF02), e o consumidor parado não muda essa resposta.
- **SC-003**: Um evento aceito fica disponível na consulta do BFF em até 1 minuto, com o consumidor rodando.
- **SC-004**: Reenviar o mesmo lote 3 vezes não muda a quantidade de eventos gravados.
- **SC-005**: A consulta por `consentId` ou `fapiInteractionId` numa janela de 7 dias responde em até 1 s no p95 (RNF13).
- **SC-006**: Nenhuma resposta, log ou URL traz documento, conta ou hash inteiro.
- **SC-007**: Quem desenvolve sobe o ambiente local do back-office e vê, na busca do atendimento do portal, as chamadas que o Coletor fez ao Simulador, sem mudar nada no BFF nem no portal.
- **SC-008**: Os portões passam com 100% de cobertura no domínio e pelo menos 80% no total.

## Assumptions

- O produtor desta spec é só o Coletor, com `role` = `CLIENT` e `source` `trafego` ou `coleta`; o papel SERVER segue adiado (RN03).
- Os fluxos `reporte.lote` e `reporte.resposta` e o importador do fornecedor de Open Finance ficam para a spec de conciliação (006), porque dependem da PA25; o cenário "Lote do fornecedor entra pelo importador" não entra aqui.
- `GET /chamadas/{fapiInteractionId}` (P-03) entra na spec 002, só com a medição.
- A cota de ingestão por produtor tem um valor padrão configurável; o valor final depende do volume real (PA28).
- A retenção segue a RNF08 (90 dias para eventos), ainda pendente do jurídico (PA08); a tabela bruta já nasce com essa expiração configurável.
- Os três defeitos conhecidos do Coletor (`attempt` sempre 1, `statusOrigin` sem `intermediary`, `timeToFirstByte` igual ao `processTimespan` na coleta) não bloqueiam esta spec: os eventos são aceitos como chegam.
- No local, a autenticação é o token de serviço fixo do back-office; o mecanismo de produção depende do time de infra (PA31).
