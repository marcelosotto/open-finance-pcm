# language: pt
# Casos de uso: UC02, UC06 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Validações (VAL-xx): ../catalogo-de-validacoes.md
Funcionalidade: Validar o lote de reporte antes do envio
  Como engenheiro do reporte
  Quero saber o que a PCM oficial vai descartar
  Para corrigir antes de o dado ir ao regulador

  Contexto:
    Dado que a Instituição A tem a organização "aaaaaaaa-0000-4000-8000-00000000000a"
    E que a lista de endpoints aceitos vigente inclui "/open-banking/accounts/v2/accounts/{accountId}/balances"

  # RN11, VAL-04
  Esquema do Cenário: fapiInteractionId inválido é descartado
    Dado um item CLIENT com fapiInteractionId "<valor>"
    Quando o Validador PCM valida o lote
    Então a previsão do item deve ser "DISCARDED" pela validação "VAL-04"

    Exemplos:
      | valor                                |
      |                                      |
      | 123                                  |
      | 00000000-0000-0000-0000-000000000000 |

  # RN12, VAL-06
  Cenário: Caminho real no lugar do template
    Dado um item com endpoint "/open-banking/accounts/v2/accounts/abc-123/balances"
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "DISCARDED" pela validação "VAL-06"
    E a mensagem deve começar com "Unlisted endpoint:"

  # RN13, VAL-07
  Esquema do Cenário: statusCode fora da faixa
    Dado um item com statusCode <status>
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "<previsao>"

    Exemplos:
      | status | previsao  |
      | 199    | DISCARDED |
      | 200    | ACCEPTED  |
      | 408    | ACCEPTED  |
      | 599    | ACCEPTED  |
      | 600    | DISCARDED |

  # RN16, VAL-11
  Cenário: processTimespan zero é descartado
    Dado um item com processTimespan 0
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "DISCARDED" pela validação "VAL-11"

  # RN17, VAL-13
  Cenário: Organização do papel diferente de quem reporta
    Dado um item CLIENT com clientOrgId do Banco Alfa
    Quando a Instituição A valida o lote
    Então a previsão deve ser "DISCARDED" pela validação "VAL-13"

  # RN22, VAL-10
  Cenário: Item com mais de 7 dias no envio previsto
    Dado um item com timestamp de 7 dias e 1 hora antes do envio previsto
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "DISCARDED" pela validação "VAL-10"

  # RN19, VAL-16
  Cenário: additionalInfo ausente no CLIENT
    Dado um item CLIENT sem additionalInfo
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "DISCARDED" pela validação "VAL-16"

  # RN19, VAL-16
  Cenário: additionalInfo ausente no SERVER é aceito quando a família não exige
    Dado um item SERVER de "/open-banking/accounts/v2/accounts" sem additionalInfo
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "ACCEPTED"

  # RN31, VAL-23
  Cenário: token de código sem consentId gera notificação
    Dado um item CLIENT de "POST /token" com statusCode 200 e grantType "AUTHORIZATION_CODE"
    E sem consentId nem enrollmentId no additionalInfo
    Quando o Validador PCM valida o lote
    Então a previsão deve ser "ACCEPTED"
    E deve haver notificação prevista pela validação "VAL-23"

  # RN32, VAL-19
  Cenário: Lote acima de 5.000 itens
    Dado um lote de reporte com 5.001 itens
    Quando o Validador PCM valida o lote
    Então deve abrir uma ocorrência crítica pela validação "VAL-19"

  # RN34, VAL-46
  Cenário: Validador PCM aceitou e a PCM oficial descartou
    Dado um item que o Validador PCM previu como "ACCEPTED"
    Quando a resposta oficial do lote traz esse item como "DISCARDED"
    Então deve abrir uma ocorrência pela validação "VAL-46"
    E a ocorrência deve trazer a mensagem oficial

  # RN35, VAL-34
  Cenário: Item descartado sem reenvio
    Dado um item descartado pela PCM oficial há 3 dias
    E nenhum item corrigido com o mesmo fapiInteractionId e papel foi enviado depois
    Quando o Validador PCM verifica os reenvios
    Então deve haver ocorrência pela validação "VAL-34"
