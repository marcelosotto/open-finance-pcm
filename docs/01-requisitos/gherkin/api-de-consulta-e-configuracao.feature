# language: pt
# Casos de uso: UC07, UC08, UC10, UC11, UC12 — ../casos-de-uso/README.md
# API: ../../02-arquitetura/api.md · ADR-008 · Contrato: ../../../openapi/validador-pcm.yaml
Funcionalidade: API de consulta e configuração para o BFF do back-office
  Como BFF do back-office da plataforma
  Quero consultar e configurar o Validador PCM por uma API só minha
  Para que as telas do portal interno mostrem e mudem os dados com histórico e sem corrida

  # ADR-008, RNF14
  Cenário: Chamada sem a identidade do BFF é recusada
    Dado um pedido a "GET /api/v1/ocorrencias" sem token de serviço nem certificado do BFF
    Quando o pedido chega à API
    Então a resposta deve ser 401 em "application/problem+json"

  # RNF14, ADR-004
  Cenário: Busca por pseudônimo vai no corpo e não aparece em log
    Dado eventos medidos com documentHash "a1b2c3d4" seguido de 56 caracteres hexadecimais, nos últimos 10 dias
    Quando o BFF faz "POST /api/v1/chamadas/consultas" com esse documentHash no corpo
    Então a resposta deve ser 200 com os eventos desse pseudônimo
    E nenhum evento da resposta deve trazer o hash inteiro
    E o log da API não deve conter o corpo da consulta

  # API, RNF08
  Esquema do Cenário: Consulta fora do limite é recusada
    Dado uma consulta de chamadas com <criterio> e janela de <dias> dias
    Quando o BFF faz "POST /api/v1/chamadas/consultas"
    Então a resposta deve ser <status>

    Exemplos:
      | criterio                      | dias | status |
      | um consentId                  | 90   | 200    |
      | um consentId                  | 91   | 422    |
      | consentId e fapiInteractionId | 10   | 422    |
      | nenhum critério               | 10   | 422    |

  # RN42, RN74, UC12
  Cenário: Investigação marca a estimativa da contraparte
    Dado uma chamada CLIENT medida, enviada no lote do fornecedor e aceita pela PCM oficial
    Quando o BFF faz "GET /api/v1/chamadas/{fapiInteractionId}" dessa chamada
    Então a resposta deve trazer a medição, o item do lote e a resposta "ACCEPTED"
    E o reporte estimado da contraparte e a previsão de pareamento devem vir com estimativa verdadeira

  # T-04, ADR-008
  Cenário: Escrita sem If-Match é recusada
    Quando o BFF faz "PUT /api/v1/metas" sem o cabeçalho If-Match
    Então a resposta deve ser 428
    E as metas não devem mudar

  # T-04, ADR-008
  Cenário: Mudança aprovada sobre um valor que já mudou é recusada
    Dado que o BFF leu as metas com o ETag "v7"
    E que outra mudança gravou as metas como "v8"
    Quando o BFF faz "PUT /api/v1/metas" com If-Match "v7"
    Então a resposta deve ser 412
    E as metas devem continuar como em "v8"

  # RN61
  Cenário: Meta interna mais frouxa que a oficial é recusada
    Dado que a meta oficial de SLA D+1 é 99%
    Quando o BFF faz "PUT /api/v1/metas" com meta interna de 98% para esse indicador
    Então a resposta deve ser 422 com o erro no campo "metaInterna"

  # RN80, ADR-008
  Cenário: Escrita aprovada fica no histórico com quem pediu e quem aprovou
    Dado que o BFF leu as antecedências de alerta com o ETag "v3"
    Quando o BFF faz "PUT /api/v1/configuracao/antecedencias-de-alerta" com antesDoCorteD1 de 3 horas, If-Match "v3", X-Usuario "analista.1", X-Aprovador "staff.2", X-Proposta-Id "PR-104" e X-Motivo "Fornecedor pediu mais tempo"
    Então a resposta deve ser 200 com um ETag novo
    E o histórico de "antecedencias-de-alerta" deve ter o antes, o depois, "analista.1", "staff.2", "PR-104" e o motivo

  # RN72
  Cenário: Transição fora da máquina de estados é recusada
    Dado uma ocorrência no estado "RESOLVIDA"
    Quando o BFF faz "POST /api/v1/ocorrencias/{ocorrenciaId}/transicoes" com para "EM_TRATAMENTO" e o If-Match atual
    Então a resposta deve ser 409
    E o estado deve continuar "RESOLVIDA"

  # RN73
  Cenário: Nível informativo não recebe canal
    Quando o BFF faz "PUT /api/v1/canais-alerta" com um destino para o nível "informativo"
    Então a resposta deve ser 422
