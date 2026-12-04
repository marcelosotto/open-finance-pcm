# language: pt
# Casos de uso: UC13, UC12 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md#desempenho
# A ocorrência que nasce de cada VAL-xx apontada aqui é da spec de ocorrências e alertas (003).
Funcionalidade: Desempenho das transmissoras
  Como SRE ou engenheiro de Open Finance
  Quero ver, por transmissora e endpoint, a disponibilidade e o tempo de resposta pela regra oficial
  Para saber antes da PCM oficial quem está fora do SLA e descer até as chamadas que causam o número

  Contexto:
    Dado o endpoint "GET /open-banking/accounts/v2/accounts/{accountId}/balances" de classe de frequência "alta"
    E o Banco Alfa como transmissora com o serverOrgId "bbbbbbbb-0000-4000-8000-00000000000b"

  # RN48, RN09
  Cenário: Só a medição CLIENT de tráfego e de coleta entra no desempenho
    Dado 100 chamadas medidas ao Banco Alfa com source "coleta", 50 com source "trafego" e 30 com source "carga"
    Quando o desempenho do dia é calculado
    Então o Banco Alfa deve ter 150 chamadas no dia

  # RN51
  Cenário: Disponibilidade pontual conta 2XX contra 408, 5XX e 422
    Dado que no minuto 11:34 o Banco Alfa teve 255 chamadas 200, 3 chamadas 500 e 1 chamada 408
    E 2 chamadas 404 no mesmo minuto
    Quando a disponibilidade do minuto é calculada
    Então ela deve ser 255 dividido por 259
    E as 2 chamadas 404 devem aparecer como recusas

  # RN51
  Cenário: Falha de conexão sem status conta como erro
    Dado que no minuto 09:00 o Banco Alfa teve 9 chamadas 200 e 1 chamada com outcome "connection-failure" e sem statusCode
    Quando a disponibilidade do minuto é calculada
    Então ela deve ser 90%

  # RN50, RN55
  Esquema do Cenário: Limites ficam fora da disponibilidade e do tempo de resposta
    Dado que no minuto 10:00 o Banco Alfa teve 50 chamadas 200 e 10 chamadas <status>
    Quando o desempenho do minuto é calculado
    Então a disponibilidade deve ser 100%
    E o quadro de limites deve mostrar 10 chamadas <status>

    Exemplos:
      | status |
      | 429    |
      | 423    |
      | 529    |

  # RN50
  Cenário: Chamada cancelada antes do envio não entra
    Dado 10 chamadas 200 e 1 chamada com outcome "cancelled-before-send" ao Banco Alfa no mesmo minuto
    Quando o desempenho do minuto é calculado
    Então o minuto deve ter 10 chamadas válidas

  # RN52
  Cenário: Disponibilidade diária abaixo de 95% é não conforme
    Dado que a média das disponibilidades por minuto do Banco Alfa ontem foi 94,2%
    Quando o dia fecha
    Então o dia deve ficar "não conforme" na disponibilidade
    E o dia deve apontar a VAL-67

  # RN53
  Cenário: P95 pelo método oficial
    Dado 10.555 chamadas 200 ao endpoint no dia
    Quando o P95 do dia é calculado
    Então o P95 deve ser o tempo na posição 10.027 dos tempos em ordem crescente

  # RN54
  Esquema do Cenário: Situação do dia pelo P95
    Dado que o P95 do endpoint no dia foi <p95> ms
    Quando o dia fecha
    Então o dia deve ficar "<situacao>"

    Exemplos:
      | p95  | situacao                 |
      | 1400 | conforme                 |
      | 1500 | conforme                 |
      | 1750 | dentro da tolerância     |
      | 1800 | dentro da tolerância     |
      | 1820 | não conforme             |

  # RN54
  Cenário: Mês conforme com até 10% dos dias na tolerância
    Dado um mês com 30 dias de chamadas ao endpoint
    E 27 dias conformes e 3 dias dentro da tolerância
    Quando o mês fecha
    Então o endpoint deve ficar "conforme" no mês

  # RN54
  Cenário: Um dia não conforme derruba o mês
    Dado um mês com 31 dias de chamadas ao endpoint
    E 28 dias conformes, 2 dentro da tolerância e 1 não conforme
    Quando o mês fecha
    Então o endpoint deve ficar "não conforme" no mês

  # RN54, VAL-66
  Cenário: Mês em risco antes de fechar
    Dado que até o dia 12 o endpoint teve 9 dias conformes e 3 dentro da tolerância
    Quando o dia 12 fecha
    Então o endpoint deve ficar em risco no mês e apontar a VAL-66

  # RN64
  Cenário: Dia corrente é provisório
    Dado chamadas medidas hoje ao Banco Alfa
    Quando a tela de desempenho é aberta
    Então os números de hoje devem vir com situação "provisorio"

  # RN49
  Cenário: O número vem com a etiqueta da medição da instituição
    Quando o desempenho do Banco Alfa é consultado
    Então cada número deve indicar que é pela medição da instituição
    E deve trazer a quantidade de chamadas em que se baseia

  # RN57
  Cenário: Erro com início, fim e se ainda acontece
    Dado que o Banco Alfa respondeu 503 com errorCodes "SERVICE_UNAVAILABLE" entre 10:00 e 10:40 de hoje
    E agora são 10:55
    Quando os erros da última hora do Banco Alfa são consultados
    Então o erro 503 "SERVICE_UNAVAILABLE" deve vir com primeira ocorrência 10:00 e última 10:40
    E não deve estar "ainda acontecendo"

  # RN58
  Cenário: Até 5 evidências por dia lento
    Dado um dia não conforme com 400 chamadas ao endpoint
    Quando as evidências do dia são pedidas com lentas
    Então devem vir as 5 chamadas mais lentas, com o fapiInteractionId de cada uma

  # UC12
  Cenário: Investigar a chamada de uma evidência
    Dado a chamada "6f1c2d3e-0000-4000-8000-000000000001" medida ao Banco Alfa com 408 depois de 15.020 ms
    Quando a chamada é consultada pelo fapiInteractionId
    Então deve vir a medição com statusCode 408, outcome "timeout", processTimespan 15020 e attempt
