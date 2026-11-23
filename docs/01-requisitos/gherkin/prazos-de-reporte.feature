# language: pt
# Casos de uso: UC03 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Validações (VAL-xx): ../catalogo-de-validacoes.md
Funcionalidade: Vigiar o prazo de envio
  Como analista de conformidade
  Quero saber antes do corte o que vai ficar fora do prazo
  Para que o SLA de envio não estoure

  Contexto:
    Dado que o corte do SLA D+1 é às 08:00 GMT
    E que a antecedência do aviso de D+1 é de 2 horas
    E que a meta interna do SLA D+1 é 98% e a oficial é 95%

  # RN23, VAL-30
  Cenário: Evento sem envio a duas horas do corte
    Dado uma chamada medida em 21/11 às 15:00 que não está em nenhum lote enviado
    Quando o relógio chega a 22/11 às 06:00
    Então deve abrir uma ocorrência pela validação "VAL-30"

  # RN23
  Cenário: Evento enviado a tempo não gera aviso
    Dado uma chamada medida em 21/11 às 15:00
    E um lote enviado em 21/11 às 23:00 com essa chamada
    Quando o relógio chega a 22/11 às 06:00
    Então não deve haver ocorrência de prazo para essa chamada

  # RN21, RN24, VAL-32
  Esquema do Cenário: Projeção do SLA D+1 por endpoint e método
    Dado que "GET /open-banking/accounts/v2/accounts" teve 10.000 chamadas medidas em 21/11
    E que <enviados> delas já foram enviadas às 06:00 de 22/11
    Quando o Validador PCM projeta o SLA D+1 sem novos envios
    Então a projeção deve ser <projecao>%
    E a severidade deve ser "<severidade>"

    Exemplos:
      | enviados | projecao | severidade |
      | 9900     | 99       | nenhuma    |
      | 9700     | 97       | alta       |
      | 9400     | 94       | crítica    |

  # RN22, VAL-31
  Cenário: Evento perto do sétimo dia
    Dado uma chamada medida há 6 dias e 1 hora que não está em nenhum lote enviado
    Quando o Validador PCM verifica os prazos
    Então deve abrir uma ocorrência crítica pela validação "VAL-31"

  # RN20, RN25, VAL-33
  Cenário: Tolerância do mês perto do fim
    Dado que a meta diária falhou em 2 dias de novembro
    Quando ela falha no terceiro dia
    Então deve abrir uma ocorrência crítica pela validação "VAL-33"
    E a ocorrência deve dizer que a tolerância de 3 dias do mês acabou
