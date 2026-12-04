# Contrato: API para o BFF (recorte desta spec)

A fonte é [`openapi/validador-pcm.yaml`](../../../openapi/validador-pcm.yaml), que é servido em `/swagger`, e as [regras gerais da API](../../../docs/02-arquitetura/api.md#regras-gerais).

| Rota | Nesta spec | Observação |
|---|---|---|
| `GET /api/v1/participantes` | Sim | `{itens:[{organisationId, nome, papeis}], proximoCursor}`. O BFF pede `limite=500` |
| `GET /api/v1/participantes/{organisationId}` | Sim | `404` quando não existe |
| `POST /api/v1/chamadas/consultas` | Sim | Esquemas `ConsultaDeChamadas` e `Medicao` |
| `GET /saude/vivo`, `GET /saude/pronto` | Sim | Fora de `/api/v1` e sem os cabeçalhos de usuário |
| Demais rotas `/api/v1/*` | Não | Respondem `501` em `application/problem+json` até a spec delas |

## Mudança no OpenAPI nesta spec
O esquema `Medicao` ganha os campos do contrato 0.5.0 que ainda faltam: `clientSSId`, `endpointUriPrefix`, `path`, `unknownEndpoint`, `responseBytes`, `correlationId` e `hmacKeyVersion`.

Também ganha `documentHashPrefixo` e `accountHashPrefixo`, só com os 8 primeiros caracteres (T-08).

Depois, a cópia em `open-finance-backoffice/dubles/contratos/validador-pcm.yaml` é atualizada a partir desta.

## Campos que o BFF lê hoje
O BFF lê estes campos (`ModulosHttp.LerChamada`), e eles não podem mudar:
- `timestamp`, `role`, `family`, `statusCode`, `outcome`, `statusOrigin`;
- `clientOrgId`, `serverOrgId`, `additionalInfo.consentId`.

Em `NomesDosBancos`, o BFF lê `itens[].organisationId` e `itens[].nome`.
