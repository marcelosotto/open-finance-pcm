# Contrato de entrada

> **Situação: conferido com o Coletor em 04/12/2026.** O contrato de envio da biblioteca de medição (versão **0.5.0**, já com `accountHash`) usa os nomes e os valores deste contrato, com as propriedades de `additionalInfo` dentro do objeto, como no reporte oficial. O que ainda falta, sobretudo com o fornecedor de Open Finance, está em [Pontos a alinhar](#pontos-a-alinhar).

Relacionados: [ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md) · [regras de negócio](regras-de-negocio.md) · [campos obrigatórios](campos-obrigatorios.md)

## Quem envia o quê
O Validador PCM tem o **próprio ingestor** ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)). Ninguém fala com o Kafka dele.

| Fluxo | Produtor | O que é | Situação |
|---|---|---|---|
| `chamada.capturada` | **Biblioteca de medição** do Coletor: no gateway da instituição (`source` = `trafego`) e na coleta ativa (`source` = `coleta`), sempre com `role` = `CLIENT`. A medição nas APIs que respondem (`role` = `SERVER`) está adiada ([RN03](regras-de-negocio.md#rn03), [PA19](../07-gerenciamento/perguntas.md#pa19)) | Uma chamada HTTP a uma transmissora, inclusive cada repetição, **só metadados**, nunca o corpo | Em uso: contrato 0.5.0 |
| `reporte.lote` | **Fornecedor de Open Finance**, pelo importador do Validador PCM | O lote que o fornecedor envia à PCM oficial, de preferência antes do envio | Pendente do fornecedor ([PA25](../07-gerenciamento/perguntas.md#pa25)) |
| `reporte.resposta` | **Fornecedor de Open Finance**, pelo importador do Validador PCM | A resposta da PCM oficial a cada lote | Pendente do fornecedor ([PA25](../07-gerenciamento/perguntas.md#pa25)) |

A biblioteca é um jeito só de medir nos dois papéis. Ela roda fora do caminho da chamada e envia em segundo plano. O Coletor é "quem captura e envia"; ele não guarda nada depois do aceite, e o reenvio é pela releitura do log do ingestor.

O fornecedor pode dar acesso por API, export ou webhook. O **importador** do Validador PCM adapta essa forma ao fluxo `reporte.*` e publica no mesmo ingestor. Assim o resto do Validador PCM não depende de como o fornecedor entrega.

## Endpoint de ingestão
- `POST /ingestao/v1/{fluxo}`, com um array JSON de eventos comprimido com gzip, até 5.000 eventos ou 5 MB. O protocolo é HTTP; gRPC fica como evolução se o teste de carga pedir ([PA14](../07-gerenciamento/perguntas.md#pa14)).
- Autenticação por produtor (mTLS interno ou token de serviço). Cada produtor só escreve nos fluxos dele.
- Respostas:
  - `202` quando o lote está gravado no log, com o corpo `{"rejected":[{"index":2,"reason":"..."}]}`: a lista vazia quando tudo entrou, ou as posições recusadas por violar o contrato, **contadas a partir de 0** (**aceite parcial**: os demais eventos entram). É o mesmo formato do Validador MQD e o que o Coletor espera (decisão D19 do contrato de envio dele);
  - `400` quando o lote inteiro é inválido (não é um array JSON, gzip corrompido);
  - `401` sem a credencial do produtor;
  - `413` acima do limite;
  - `429` com `Retry-After` quando o produtor passa da própria cota;
  - `503` quando o log está indisponível.
- O produtor reenvia o lote inteiro em `429`, `503` ou falha de rede. O ingestor tolera o reenvio: o evento é idempotente pelo `eventId`.

## <a id="envelope"></a>Envelope comum
Todo evento da biblioteca traz o envelope do contrato de envio do Coletor. O Validador PCM grava `source` e `producer` e confere os outros na porta.

| Campo | Tipo | Obrigatório | Descrição | Usado em |
|---|---|---|---|---|
| `eventType` | `chamada.capturada` | Sim | Tipo do evento; o ingestor do Validador PCM aceita só este da biblioteca | Ingestão |
| `schemaVersion` | SemVer | Sim | Versão do contrato de envio; MAJOR diferente é recusado | Ingestão |
| `source` | `trafego`, `coleta` ou `carga` | Sim | Tráfego de outro sistema, coleta ativa do Coletor ou teste de carga | [RN09](regras-de-negocio.md#rn09) |
| `environment` | Texto | Sim | Marca do ambiente; diferente da do ingestor é recusado | [RN09](regras-de-negocio.md#rn09) |
| `producedAt` | Data e hora UTC com ms | Sim | Quando a biblioteca gerou o evento | Observabilidade |

## <a id="chamada-capturada"></a>Evento `chamada.capturada`
Um registro por chamada, com `role` dizendo o papel. Onde existe campo equivalente no reporte oficial, o nome e o significado são os oficiais ([campos](campos-obrigatorios.md#reporte), [F01](../00-visao-geral/referencias.md#f01), [F09](../00-visao-geral/referencias.md#f09)). O que não tem nome oficial fica em inglês, em `camelCase`, e marcado como **Próprio**. Os campos próprios servem só para conciliar e estimar; nunca vão para o reporte.

| Campo | Nome | Tipo | Obrigatório | Descrição | Usado em |
|---|---|---|---|---|---|
| `eventId` | Próprio | UUID | Sim | Identificador do evento, para idempotência do reenvio | Ingestão |
| `role` | Oficial | `CLIENT` ou `SERVER` | Sim | Papel da instituição na chamada | Conciliação |
| `fapiInteractionId` | Oficial | UUID | Sim | No CLIENT, o valor **enviado** em `x-fapi-interaction-id`; no SERVER, o valor usado na resposta | Conciliação, pareamento |
| `receivedFapiInteractionId` | Próprio | UUID ou vazio | Sim | No CLIENT, o que voltou na resposta; no SERVER, o que veio na requisição (vazio se a instituição gerou) | [VAL-53](catalogo-de-validacoes.md#val53), [VAL-54](catalogo-de-validacoes.md#val54) |
| `attempt` | Próprio | Inteiro | Sim | 1 na primeira chamada; 2 ou mais nas repetições | [VAL-53](catalogo-de-validacoes.md#val53) |
| `timestamp` | Oficial | Data e hora UTC com ms | Sim | No CLIENT, instante imediatamente antes do primeiro byte enviado; no SERVER, instante em que a chamada foi recebida | [RN15](regras-de-negocio.md#rn15) |
| `processTimespan` | Oficial | Número (ms), maior que zero | Sim | Pela definição oficial vigente na data da chamada. Desde a 2026D: no CLIENT, até o último byte da resposta recebido; no SERVER, da chegada até o último byte enviado ([PA27](../07-gerenciamento/perguntas.md#pa27)) | [RN16](regras-de-negocio.md#rn16) |
| `timeToFirstByte` | Próprio | Número (ms) ou vazio | Sim | Do `timestamp` até o primeiro byte da resposta. Campo extra; cobre a definição anterior à 2026D ([PA27](../07-gerenciamento/perguntas.md#pa27)) | [RN16](regras-de-negocio.md#rn16) |
| `httpMethod` | Oficial | Texto | Sim | Método HTTP | [RN14](regras-de-negocio.md#rn14) |
| `endpointUriPrefix` | Oficial | Texto | Sim no CLIENT | `https://{host}/{prefixo antes de /open-banking}`; não se aplica ao SERVER | [RN18](regras-de-negocio.md#rn18) |
| `endpoint` | Oficial | Texto ou vazio | Não | Template já resolvido pela biblioteca; vazio se ela não souber | [RN12](regras-de-negocio.md#rn12), [VAL-55](catalogo-de-validacoes.md#val55) |
| `unknownEndpoint` | Próprio | Booleano | Sim | URL fora do catálogo da biblioteca | [RN12](regras-de-negocio.md#rn12) |
| `path` | Próprio | Texto | Sim | Caminho chamado, **sem** query string, para o Validador PCM resolver o template | [RN12](regras-de-negocio.md#rn12) |
| `apiVersion`, `family`, `frequencyClass` | Próprio | Texto ou vazio | Sim | Do catálogo da biblioteca; vazios se ela não souber. A classe de frequência entra no p95 do papel SERVER | [RN62](regras-de-negocio.md#rn62), [API](../02-arquitetura/api.md) |
| `responseBytes` | Próprio | Inteiro | Sim | Tamanho do corpo da resposta (o corpo não vem) | Investigação |
| `statusCode` | Oficial | Inteiro de 200 a 599, ou vazio | Sim quando houver | Status da chamada. Timeout de 15 s é **408**, como no reporte ([RN13](regras-de-negocio.md#rn13)). Nunca `0`: sem nenhum status (falha de conexão), o campo fica vazio e `outcome` diz por quê | Conciliação |
| `outcome` | Próprio | `response`, `timeout`, `connection-failure`, `cancelled-before-send` | Sim | Como a chamada terminou | [RN39](regras-de-negocio.md#rn39) |
| `statusOrigin` | Próprio | `counterparty` ou `intermediary` | Sim | Se o status veio da contraparte ou de um intermediário da instituição (proxy, WAF) | [VAL-57](catalogo-de-validacoes.md#val57) |
| `clientOrgId` | Oficial | UUID | Sim | Organização que chamou; no SERVER, vem do certificado e do token do chamador | [RN17](regras-de-negocio.md#rn17) |
| `clientSSId` | Oficial | UUID | Sim | Software statement usado na chamada | [RN17](regras-de-negocio.md#rn17) |
| `serverOrgId` | Oficial | UUID | Sim | Organização que respondeu, pelo Diretório | [VAL-56](catalogo-de-validacoes.md#val56) |
| `correlationId` | Oficial | Texto ou vazio | Não | Liga as páginas de uma mesma paginação | Investigação |
| `additionalInfo` | Oficial | Objeto | Sim no CLIENT (`{}` quando não há o que informar); no SERVER, quando a família exigir | Mesma estrutura do reporte oficial: as propriedades ficam **dentro** do objeto, nunca no primeiro nível ([propriedades](#additional-info)) | [RN19](regras-de-negocio.md#rn19) |
| `documentHash` | Próprio | 64 hex ou vazio | Não | Apelido do documento, calculado pela biblioteca com a chave HMAC única da plataforma; nunca o documento ([RN33](regras-de-negocio.md#rn33), [ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)) | Investigação |
| `accountHash` | Próprio | 64 hex ou vazio | Não | Apelido da conta, com a mesma chave e a mesma `hmacKeyVersion` do `documentHash`. Enviado desde o contrato de envio 0.5.0 do Coletor (pedido do back-office) | Busca da [API](../02-arquitetura/api.md) |
| `hmacKeyVersion` | Próprio | Texto | Sim se houver `documentHash` ou `accountHash` | Versão da chave usada, para a rotação | Investigação |
| `producer` | Próprio | Texto | Sim | Instância e versão da biblioteca | Rastreio |

### <a id="additional-info"></a>Propriedades de `additionalInfo`
Seguem a estrutura e os nomes do reporte oficial ([F01](../00-visao-geral/referencias.md#f01), [RN19](regras-de-negocio.md#rn19)). A biblioteca preenche as que conhece; as exigidas por endpoint, método e status vêm da matriz vigente.

| Propriedade | Tipo | Descrição | Usado em |
|---|---|---|---|
| `errorCodes` | Lista de textos, como no reporte oficial (um texto solto também é aceito) | `errors[0].code` do corpo de um 4xx ou 5xx, extraído pela biblioteca; o corpo não sai dela. No zoom do desempenho, a lista aparece com os códigos separados por vírgula | [VAL-22](catalogo-de-validacoes.md#val22) |
| `consentId` | Texto (URN) | Consentimento da chamada | [RN19](regras-de-negocio.md#rn19), pareamento |
| `grantType` | Texto | Em `/token` | [VAL-23](catalogo-de-validacoes.md#val23) |
| `personType` | `PF` ou `PJ` | Quando conhecido | [RN19](regras-de-negocio.md#rn19) |
| Demais da matriz (ex.: `enrollmentId`) | Pela matriz | Mesmo objeto, mesmos nomes oficiais | [RN31](regras-de-negocio.md#rn31) |

Uma propriedade de `additionalInfo` enviada no primeiro nível do evento viola o contrato e é recusada por posição (na lista `rejected` do `202`).

**Decisão interna, fora do contrato:** o Validador PCM guarda o objeto como chegou e, **depois da leitura**, pode promover propriedades a colunas próprias (por exemplo `consent_id` e `error_codes` no ClickHouse) para parear, agrupar, validar e buscar pela [API](../02-arquitetura/api.md) ([modelo de dados](../04-dados/modelo-de-dados.md#clickhouse)). Hoje `consent_id` e `error_codes` são colunas materializadas. Isso não muda o contrato de entrada.

## Eventos do reporte
- `reporte.lote`: o array enviado à PCM oficial, **exatamente** como sai do fornecedor, com `batchId`, `scheduledSendAt` (ou `sentAt`, se só houver acesso depois do envio) e os itens no formato oficial ([campos](campos-obrigatorios.md#reporte)).
- `reporte.resposta`: `batchId`, `sentAt`, o status HTTP e, por item, `status` (`ACCEPTED` ou `DISCARDED`), `reportId` e `message`, na mesma ordem do envio ([RN34](regras-de-negocio.md#rn34)).

Sem acesso antes do envio, o importador traz o lote e a resposta em D+1, e o Validador PCM confere depois do fato ([PA25](../07-gerenciamento/perguntas.md#pa25)).

## Entrega, ordem e duplicidade
- **Entrega pelo menos uma vez:** o produtor pode reenviar; o Validador PCM elimina a duplicata pelo `eventId`.
- **Sem ordem garantida:** o Validador PCM ordena pela hora do evento, não pela chegada ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)).
- **Atraso tolerado:** um evento pode chegar até 7 dias depois da chamada. Depois disso, é guardado, mas não altera janela fechada além do prazo oficial.
- **O Validador PCM nunca atrasa o produtor** ([PR04](../00-visao-geral/premissas.md#pr04)): a biblioteca envia em segundo plano, com buffer próprio.

## O que o Validador PCM não recebe
- Corpo de requisição ou de resposta. O corpo vai só ao Validador MQD, e só para `GET` 2XX, por filtro da biblioteca ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).
- Documento do cliente em claro ([RN33](regras-de-negocio.md#rn33)) nem a chave HMAC.
- Cabeçalho `Authorization` ou qualquer credencial.
- Query string (pode conter dado do cliente); o template basta.

## <a id="pontos-a-alinhar"></a>Pontos a alinhar
| # | Ponto | Com quem |
|---|---|---|
| 1 | ~~Conferir campo a campo este contrato contra o contrato de saída da biblioteca (nome do fluxo, `eventId` determinístico, `attempt`, `outcome`, `statusOrigin`).~~ **Fechado em 23/11/2026:** o contrato de envio do Coletor (versão 0.4.0) usa os mesmos nomes e valores, com `additionalInfo` como objeto. | Coletor |
| 2 | ~~`processTimespan` pela definição oficial vigente e `timeToFirstByte` à parte.~~ **Fechado em 04/12/2026:** o contrato 0.5.0 do Coletor segue a 2026D ([PA27](../07-gerenciamento/perguntas.md#pa27)). | Coletor |
| 3 | ~~A biblioteca resolve o template do endpoint?~~ **Fechado em 04/12/2026:** resolve, pela lista aceita pela PCM oficial (RN93 do Coletor); o Validador PCM usa o dela e só confere, e trata `endpoint` vazio com `unknownEndpoint` = `true` como "endpoint desconhecido" no desempenho. | Coletor |
| 5 | **Defeitos vistos no Coletor em 04/12/2026, que cegam validações do Validador PCM:** (a) `attempt` sai sempre 1, também nas repetições da coleta, e a [VAL-53](catalogo-de-validacoes.md#val53) não separa repetição de reuso; (b) `statusOrigin` nunca sai `intermediary`, e a [VAL-57](catalogo-de-validacoes.md#val57) nunca dispara; (c) na coleta ativa, `timeToFirstByte` sai igual ao `processTimespan`. O Validador PCM não depende deles para o [desempenho](regras-de-negocio.md#desempenho), que usa `statusCode`, `outcome` e `processTimespan`. | Coletor |
| 4 | Forma de acesso ao lote e à resposta (API, export ou webhook), se é possível antes do envio, e se o fornecedor reporta também o lado SERVER. | Fornecedor de Open Finance |
