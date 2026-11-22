# Contrato de entrada

> **Situação: pendente de alinhamento com o Coletor.** O Coletor está sendo documentado em paralelo. Este documento registra o que o PCM **assume** receber. Nada aqui obriga o Coletor até ser acordado entre os dois módulos. Cada ponto a alinhar está em [Pontos a alinhar](#pontos-a-alinhar).

Relacionados: [ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md) · [regras de negócio](regras-de-negocio.md) · [campos obrigatórios](campos-obrigatorios.md)

## Fluxos de entrada
O PCM recebe três fluxos, todos pelo **mesmo endpoint de ingestão**. O broker interno nunca é exposto aos produtores ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)).

| Fluxo | Produtor | O que é | Situação |
|---|---|---|---|
| `medicao.client` | **Coletor** | Uma chamada que a instituição fez como receptora, medida no próprio cliente HTTP | Pendente de alinhamento com o Coletor |
| `medicao.server` | Gateway da transmissora ([PA19](../07-gerenciamento/perguntas.md#pa19)) | Uma chamada que a instituição recebeu como transmissora | Produtor a definir |
| `reporte.lote` e `reporte.resposta` | Sistema de reporte ([PA25](../07-gerenciamento/perguntas.md#pa25)) | O lote antes do envio à PCM oficial e a resposta dela depois | Produtor a confirmar |

## Endpoint de ingestão
- `POST /ingestao/v1/{fluxo}` com um array JSON de eventos, comprimido com gzip, até 5.000 eventos ou 5 MB.
- Autenticação por produtor (mTLS interno ou token de serviço); cada produtor só escreve nos fluxos dele.
- Respostas: `202` quando o lote está gravado no log; `400` com a lista de eventos recusados, por posição, quando o contrato é violado; `413` acima do limite; `429` quando o produtor passa da própria cota, com `Retry-After`; `503` quando o log está indisponível.
- O produtor reenvia o lote inteiro em `429`, `503` ou falha de rede. O PCM tolera reenvio: o evento é idempotente pela `chaveDoEvento`.

## <a id="medicao-client"></a>Evento `medicao.client` (Coletor)
O que o PCM assume que o Coletor já sabe na hora da chamada. A maior parte já existe na telemetria da POC ([confronto](confronto-com-a-poc.md)).

Onde existe campo equivalente no reporte oficial, o nome é o oficial ([campos](campos-obrigatorios.md#reporte), [F09](../00-visao-geral/referencias.md#f09)), com o mesmo significado. Campos sem equivalente oficial são próprios do PCM e estão marcados como tal; servem só para conciliar e estimar, e nunca vão para o reporte.

| Campo | Nome | Tipo | Obrigatório | Descrição | Usado em |
|---|---|---|---|---|---|
| `chaveDoEvento` | Próprio | UUID | Sim | Identificador do evento, para idempotência do reenvio | Ingestão |
| `role` | Oficial | `CLIENT` ou `SERVER` | Sim | Papel da instituição na chamada | Conciliação |
| `fapiInteractionId` | Oficial | UUID | Sim | Valor **enviado** no cabeçalho `x-fapi-interaction-id` | Conciliação, pareamento |
| `fapiInteractionIdRecebido` | Próprio | UUID ou vazio | Sim | Valor que voltou na resposta; vazio sem resposta | [VAL-53](catalogo-de-validacoes.md#val53), [VAL-54](catalogo-de-validacoes.md#val54) |
| `tentativa` | Próprio | Inteiro | Sim | 1 na primeira chamada, 2 ou mais nas repetições | [VAL-53](catalogo-de-validacoes.md#val53) |
| `timestamp` | Oficial | Data e hora UTC com ms | Sim | No CLIENT, instante imediatamente antes do primeiro byte enviado | [RN15](regras-de-negocio.md#rn15) |
| `processTimespan` | Oficial | Número (ms) | Sim | Pela definição vigente (2026D): no CLIENT, até o último byte da resposta recebido | [RN16](regras-de-negocio.md#rn16) |
| `httpMethod` | Oficial | Texto | Sim | Método HTTP | [RN14](regras-de-negocio.md#rn14) |
| `endpointUriPrefix` | Oficial | Texto | Sim no CLIENT | `https://{host}/{prefixo antes de /open-banking}` | [RN18](regras-de-negocio.md#rn18) |
| `endpoint` | Oficial | Texto ou vazio | Não | Template já resolvido pelo Coletor; vazio se não souber | [RN12](regras-de-negocio.md#rn12), [VAL-55](catalogo-de-validacoes.md#val55) |
| `url` | Próprio | Texto | Sim | Caminho chamado, **sem** query string, para o PCM resolver o template | [RN12](regras-de-negocio.md#rn12) |
| `statusCode` | Oficial | Inteiro, 0 sem resposta | Sim | Status recebido; o 0 é só da medição e nunca vai para o reporte ([RN13](regras-de-negocio.md#rn13)) | Conciliação |
| `desfecho` | Próprio | `resposta`, `timeout`, `falha-de-conexao`, `cancelada-antes-do-envio` | Sim | Como a chamada terminou | [RN39](regras-de-negocio.md#rn39) |
| `origemDoStatus` | Próprio | `contraparte` ou `intermediario` | Sim | Se o status veio da contraparte ou de um proxy da instituição | [VAL-57](catalogo-de-validacoes.md#val57) |
| `errorCodes` | Oficial (`additionalInfo`) | Texto ou vazio | Não | `errors[0].code` do corpo de um 4xx ou 5xx | [VAL-22](catalogo-de-validacoes.md#val22) |
| `clientOrgId` | Oficial | UUID | Sim | Organização da instituição que chamou | [RN17](regras-de-negocio.md#rn17) |
| `clientSSId` | Oficial | UUID | Sim | Software statement usado | [RN17](regras-de-negocio.md#rn17) |
| `serverOrgId` | Oficial | UUID | Sim | Organização da transmissora, pelo Diretório | [VAL-56](catalogo-de-validacoes.md#val56) |
| `consentId` | Oficial (`additionalInfo`) | Texto ou vazio | Não | Consentimento da chamada | [RN19](regras-de-negocio.md#rn19) |
| `grantType` | Oficial (`additionalInfo`) | Texto ou vazio | Não | Em `/token` | [VAL-23](catalogo-de-validacoes.md#val23) |
| `personType` | Oficial (`additionalInfo`) | `PF`, `PJ` ou vazio | Não | Quando conhecido | [RN19](regras-de-negocio.md#rn19) |
| `documentoHash` | Próprio | 64 hex ou vazio | Não | HMAC do documento, nunca o documento ([RN33](regras-de-negocio.md#rn33)) | Investigação |
| `produtor` | Próprio | Texto | Sim | Instância e versão do Coletor | Rastreio |

## Evento `medicao.server`
Os mesmos campos, com o sentido oficial do papel SERVER ([RN15](regras-de-negocio.md#rn15), [RN16](regras-de-negocio.md#rn16)): `timestamp` é o instante em que a chamada foi recebida; `processTimespan` vai da chegada ao gateway até o último byte da resposta enviado; `endpointUriPrefix` não se aplica; `fapiInteractionIdRecebido` indica se o identificador veio do CLIENT ou foi gerado pela instituição; `clientOrgId` e `clientSSId` vêm do certificado e do token do chamador.

## Eventos do reporte
- `reporte.lote`: o array que vai ser enviado à PCM oficial, **exatamente** como vai sair, com `loteId`, `envioPrevistoEm` e os itens no formato oficial ([campos](campos-obrigatorios.md#reporte)).
- `reporte.resposta`: `loteId`, `enviadoEm`, o status HTTP e, por item, `status` (`ACCEPTED` ou `DISCARDED`), `reportId` e `message`, na mesma ordem do envio ([RN34](regras-de-negocio.md#rn34)).

## Entrega, ordem e duplicidade
- **Entrega pelo menos uma vez:** o produtor pode reenviar; o PCM elimina a duplicata pela `chaveDoEvento`.
- **Sem ordem garantida:** o PCM ordena pela hora do evento, não pela chegada ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)).
- **Atraso tolerado:** um evento pode chegar até 7 dias depois da chamada; depois disso, é guardado mas não altera janela fechada além do prazo oficial.
- **O PCM nunca atrasa o produtor** ([PR04](../00-visao-geral/premissas.md#pr04)): o produtor envia em segundo plano, com buffer próprio, como o `TelemetryChannel` da POC.

## O que o PCM não recebe
- Corpo de requisição ou de resposta ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).
- Documento do cliente em claro ([RN33](regras-de-negocio.md#rn33)).
- Cabeçalho `Authorization` ou qualquer credencial.
- Query string (pode conter dado do cliente); o template basta.

## <a id="pontos-a-alinhar"></a>Pontos a alinhar
| # | Ponto | Com quem |
|---|---|---|
| 1 | O Coletor publica a medição pelo endpoint de ingestão comum, ou a plataforma terá um endpoint único para MQD e PCM, com fluxos separados? | Coletor, MQD |
| 2 | O Coletor consegue informar `tentativa`, `desfecho` e `origemDoStatus`? A POC só tinha `outcome` e `status_code`. | Coletor |
| 3 | O Coletor calcula `timestamp` e `processTimespan` pela definição oficial vigente (a POC bufferiza o corpo, então já mede até o último byte)? | Coletor |
| 4 | O Coletor resolve o template do endpoint? Se sim, o PCM usa o dele e só confere. | Coletor |
| 5 | Qual a chave do HMAC do documento e quem a guarda? Precisa ser a mesma entre os módulos. | Coletor, MQD, segurança |
| 6 | Quem é o produtor da medição SERVER ([PA19](../07-gerenciamento/perguntas.md#pa19)) e do reporte ([PA25](../07-gerenciamento/perguntas.md#pa25))? | Arquitetura |
| 7 | O Coletor guarda a medição por quanto tempo, caso o PCM precise pedir reenvio? | Coletor |
