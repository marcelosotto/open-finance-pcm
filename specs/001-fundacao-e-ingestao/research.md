# Research: Fundação e ingestão

Nenhum ponto do contexto técnico ficou em aberto. As decisões abaixo registram as escolhas e o motivo.

## R1. Base do código: o molde do Validador MQD
- **Decisão:** copiar a fundação do MQD:
  - `Directory.Build.props` (avisos como erro, análise `latest-recommended`, versões centrais);
  - `global.json`, `.editorconfig` e o `Dockerfile` multiestágio;
  - o `Host` com papéis e `--verificar`;
  - `RotasDoIngestor`, `LogDeEventos`, `LimiteDeTaxa`, `ClienteClickHouse` e `Migracoes`;
  - as ferramentas de cobertura e anonimato.
  
  Tudo é adaptado ao contrato do PCM.
- **Motivo:** o MQD já recebe o mesmo Coletor, no mesmo formato (contrato de envio 0.5.0, `202 + rejected`), e
  roda no mesmo ambiente local. Reaproveitar reduz o risco e mantém um jeito só de operar os módulos.
- **Alternativas:** um pacote comum entre os módulos foi descartado, porque os repositórios são independentes
  e um pacote compartilhado acoplaria as versões. Começar do zero também foi descartado: daria mais código,
  com o mesmo resultado.

## R2. Idempotência pelo `eventId`
- **Decisão:**
  - `eventos_medicao` como `ReplacingMergeTree(received_at)`, com `event_id` no fim da chave de ordenação
    (modelo de dados);
  - as leituras usam `FINAL` ou `LIMIT 1 BY event_id`.
- **Motivo:** o reenvio do mesmo lote não pode duplicar a contagem (SC-004). A tabela já resolve isso sem um
  serviço a mais (XI).
- **Alternativas:** Redis para a idempotência na porta, como no MQD, foi descartado. O MQD precisa do Redis por
  causa da cota de amostras. No PCM ele seria uma peça a mais só para isso.

## R3. Validação na porta: esquema fechado
- **Decisão:** a conferência do evento é uma função pura em `Pcm.Dominio`. Ela recusa o evento, com motivo
  legível, quando:
  - aparece um campo fora do contrato. Isso pega `consentId` no primeiro nível, corpo de requisição ou de
    resposta, `authorization` e `queryString`;
  - falta um campo obrigatório, ou um campo vem com tipo errado;
  - `statusCode` vem igual a 0, ou fora da faixa de 200 a 599;
  - `statusCode` vem vazio com `outcome` = `response`;
  - `processTimespan` vem menor ou igual a zero;
  - `path` traz `?`;
  - um hash não tem 64 caracteres hexadecimais, ou vem sem `hmacKeyVersion`;
  - `environment` é diferente do ambiente do ingestor;
  - o MAJOR de `schemaVersion` é diferente;
  - há um CPF ou CNPJ em claro em qualquer texto. São aceitos só os formatos com máscara ou com 11 ou 14
    dígitos que passam no dígito verificador. O detector não olha os campos de UUID nem os de hash.
- **Motivo:** RN33 e ADR-004. Um esquema fechado barra qualquer corpo ou credencial, seja qual for o nome do
  campo.
- **Alternativas:** usar JSON Schema na porta, com o JsonSchema.Net, foi descartado. A mensagem de recusa
  precisa dizer o motivo de negócio ("o timeout de 15 s é 408"), e um esquema genérico não dá isso.

## R4. Log e confirmação
- **Decisão:**
  - o ingestor grava os aceitos com um produtor Kafka idempotente, com `acks=all`, e responde `202` só depois
    do ack de todos;
  - a chave da mensagem é o `serverOrgId`;
  - em `503`, nada é confirmado e o produtor reenvia o lote inteiro;
  - o tópico `pcm.chamada.capturada` tem 3 partições no local, com retenção de 30 dias (RNF08).
- **Motivo:** ADR-002, RNF04 e PR04. A chave pelo `serverOrgId` deixa juntas as chamadas da mesma transmissora,
  o que a spec 002 vai usar.

## R5. Consumidor em lote
- **Decisão:** o worker lê até 5.000 mensagens ou 1 s, o que vier primeiro, e faz um `INSERT` síncrono no
  ClickHouse, em `JSONEachRow`. O offset só é confirmado depois do insert. Se o insert falhar, o worker não
  confirma e tenta de novo, sem perder mensagem.
- **Motivo:** ADR-002, que pede o consumidor em lote com insert síncrono. Isso dá o SC-001 e o SC-003 (até
  1 minuto).

## R6. Cadastro de participantes (PA32)
- **Decisão:**
  - o worker lê `GET {Coletor}/api/v1/transmissoras` a cada 5 minutos, com paginação por cursor e o
    `Authorization: Bearer` do token de serviço;
  - grava cada uma em `participantes` (MongoDB), com `papeis: ["transmissora"]`;
  - a própria instituição vem de configuração (`Pcm__Participantes__InstituicaoPropria__OrganisationId` e
    `__Nome`), com `papeis: ["receptora"]`;
  - com o Coletor fora do ar, o cadastro fica como está e a falha é registrada em métrica e log;
  - em produção, a fonte é o Diretório, que fica para outra spec.
- **Motivo:** a resposta do usuário à PA32. O Coletor já tem os bancos do Simulador com os mesmos
  `organisationId` que aparecem no `serverOrgId` dos eventos.
- **Alternativas:** uma semente fixa no compose foi descartada pelo usuário.

## R7. Autenticação
- **Decisão:** o mesmo `Bearer token-de-servico-local` para três usos: o Coletor no ingestor, o BFF na API e o
  PCM na API do Coletor. A comparação é em tempo constante, como a `Portaria` do Coletor. A resposta é `401`
  sem o token e `403` com um token válido de outro produtor ou papel. O mecanismo de produção fica para a PA31.
- **Motivo:** T-02 e o padrão do ambiente local.

## R8. Consulta de chamadas
- **Decisão:**
  - `POST /api/v1/chamadas/consultas` aceita o formato que o BFF já envia: `documentHashes[]` e
    `accountHashes[]` como `{hash, hmacKeyVersion}`, `consentId`, `fapiInteractionId`, `de`, `ate`, `role`,
    `limite` e `cursor`;
  - o cursor é opaco: `timestamp` e `event_id` da última linha, em base64url;
  - a resposta segue o esquema `Medicao` do OpenAPI, com `documentHashPrefixo` e `accountHashPrefixo` de 8
    caracteres no lugar do hash.
- **Motivo:** o BFF não muda (SC-007). Os campos que ele lê são `timestamp`, `role`, `family`, `statusCode`,
  `outcome`, `statusOrigin`, `clientOrgId`, `serverOrgId` e `additionalInfo.consentId`
  (`ModulosHttp.LerChamada`).
- **Índices:** bloom filter em `document_hash`, `account_hash`, `consent_id` e `fapi_interaction_id` (modelo de
  dados).

## R9. Observabilidade
- **Decisão:** métricas em OpenTelemetry, com `System.Diagnostics.Metrics`:
  - `pcm.ingestor.eventos` (aceitos e recusados, por motivo);
  - `pcm.ingestor.lotes` (por status);
  - `pcm.consumidor.atraso`;
  - `pcm.participantes.sincronizacao`.
  
  Logs estruturados, com o `X-Correlation-Id`.
- **Motivo:** RNF10 e o FR-010. Por enquanto as métricas não são exportadas para fora do compose (PA30).

## R10. Troca do dublê no back-office
- **Decisão:**
  - no perfil `coletor` de `compose/pcm.yml`, sair o `pcm-local` e o `coletor-ingestor-pcm` e entrar os
    serviços reais (alias `pcm` na `pcm-api`), no molde de `compose/mqd.yml`, com `build: ../../open-finance-pcm`;
  - `compose/coleta.yml` passa a apontar para `pcm-ingestor`;
  - o perfil `dubles` não muda.
- **Motivo:** o FR-020. O BFF continua em `http://pcm:8080`.
- **Commit:** no `main` local do back-office, separado do commit do PCM, sem push.
