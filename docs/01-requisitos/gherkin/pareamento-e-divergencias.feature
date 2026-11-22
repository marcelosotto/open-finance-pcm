# language: pt
# Casos de uso: UC04, UC05 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Validações (VAL-xx): ../catalogo-de-validacoes.md · ADR-003
Funcionalidade: Conciliar e prever o pareamento
  Como analista de conformidade
  Quero saber onde o reporte não bate com o que aconteceu ou com a contraparte
  Para tratar antes de a PCM oficial apontar

  # RN36, RN37, VAL-40
  Cenário: Medido e não reportado
    Dado uma chamada da Instituição A ao Banco Alfa medida pelo Coletor
    E nenhum item de reporte com o mesmo fapiInteractionId e papel CLIENT
    Quando a janela da chamada fecha
    Então a conciliação deve ser "faltando no reporte"

  # ADR-003
  Cenário: Antes do fechamento não há "faltando"
    Dado uma chamada medida há 1 hora e ainda não reportada
    Quando o PCM concilia a janela aberta
    Então o resultado deve ser provisório "dentro do prazo"

  # ADR-003, RN72
  Cenário: Dado atrasado reabre a janela
    Dado uma ocorrência "faltando no reporte" aberta para uma chamada
    Quando o item de reporte dessa chamada chega depois do fechamento
    Então a ocorrência deve ser encerrada como "RESOLVIDA_POR_DADO_ATRASADO"

  # RN37, VAL-42
  Cenário: Mesmo identificador enviado duas vezes
    Dado dois itens enviados com o mesmo fapiInteractionId e papel CLIENT
    Quando a janela fecha
    Então a conciliação deve ser "duplicado"

  # RN38, VAL-43
  Cenário: Status reportado diferente do medido
    Dado uma chamada medida com statusCode 500
    E o item de reporte dela com statusCode 200
    Quando a janela fecha
    Então a conciliação deve ser "campo diferente" no campo "statusCode"
    E a previsão de pareamento deve ser "PAIRED_INCONSISTENT"

  # RN13, RN43, RN44, VAL-50
  Cenário: Timeout de 15 segundos reportado como 408
    Dado uma chamada ao Banco Beta medida com desfecho "timeout" e 15.020 ms
    E o item de reporte com statusCode 408 e processTimespan 15020
    Quando o PCM estima a contraparte
    Então a previsão deve ser "PAIRED_INCONSISTENT"
    E a chamada deve contar como enviada no SLA de 7 dias

  # RN43, VAL-51
  Cenário: 408 antes de 15 segundos
    Dado o item de reporte CLIENT com statusCode 408 e processTimespan 9000
    Quando o PCM estima a contraparte
    Então deve haver ocorrência pela validação "VAL-51"

  # RN43, VAL-52
  Cenário: Falha de conexão sem resposta
    Dado uma chamada à Cooperativa Delta medida com desfecho "falha-de-conexao"
    Quando o PCM estima a contraparte
    Então a previsão deve ser "UNPAIRED"
    E a ocorrência deve dizer que a contraparte talvez não tenha recebido a chamada

  # RN43, VAL-53
  Cenário: Mesmo identificador em duas tentativas
    Dado duas medições com o mesmo fapiInteractionId e tentativas 1 e 2
    Quando o PCM estima a contraparte
    Então deve haver ocorrência pela validação "VAL-53"

  # RN43, VAL-57
  Cenário: Status produzido pelo proxy da instituição
    Dado uma chamada medida com statusCode 502 e origem do status "intermediario"
    Quando o PCM estima a contraparte
    Então deve haver ocorrência pela validação "VAL-57"

  # RN45, VAL-58
  Cenário: Chamada recebida como SERVER fora do lote
    Dado uma chamada da Instituição Gama recebida pelo gateway da Instituição A
    E nenhum item SERVER com o mesmo fapiInteractionId no reporte
    Quando a janela fecha
    Então a previsão deve ser "Instituição A faltante"
