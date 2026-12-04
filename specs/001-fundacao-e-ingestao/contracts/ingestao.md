# Contrato: `POST /ingestao/v1/chamada.capturada`

A fonte é o [contrato de entrada](../../../docs/01-requisitos/contrato-de-entrada.md#endpoint-de-ingestao). Aqui fica só o que esta spec implementa.

## Pedido
- `Authorization: Bearer <token do produtor>`. No local, `token-de-servico-local`.
- `Content-Encoding: gzip` e `Content-Type: application/json`.
- Corpo: um array JSON de eventos `chamada.capturada`, com até 5.000 eventos e até 5 MB depois de descomprimido.

## Respostas
| Status | Quando | Corpo |
|---|---|---|
| `202` | Os aceitos já estão no log | `{"rejected":[{"index":2,"reason":"consentId vai dentro de additionalInfo"}]}` (`[]` quando todos entraram) |
| `400` | Gzip inválido ou conteúdo que não é array JSON | `application/problem+json` |
| `401` | Sem credencial | idem |
| `403` | A credencial não pode escrever neste fluxo | idem |
| `404` | Fluxo desconhecido (`/ingestao/v1/outro`) | idem |
| `413` | Mais de 5.000 eventos ou mais de 5 MB | idem |
| `429` | Passou da cota do produtor, com `Retry-After` em segundos | idem |
| `503` | O log está indisponível | idem |

- `index` começa em **0**, como o Coletor lê (contrato de envio, D19, `LeituraDaResposta`). A "posição 3" dos cenários Gherkin é o terceiro evento, ou seja, `index` 2. `reason` vem em português.
- O Coletor também aceita o `400` com `rejected`, mas o PCM só usa o `400` para o lote inteiro inválido, sem `rejected`.

## Saúde
- `GET /saude/vivo` responde `200` quando o processo está de pé.
- `GET /saude/pronto` responde `200` quando o papel tem o que precisa: o log, no ingestor; ClickHouse e MongoDB, no worker e na API. Senão, responde `503`.
