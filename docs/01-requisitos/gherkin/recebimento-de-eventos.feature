# language: pt
# Casos de uso: UC01 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Contrato: ../contrato-de-entrada.md
Funcionalidade: Receber eventos dos produtores
  Como Coletor, gateway ou sistema de reporte
  Quero entregar eventos sem depender do PCM
  Para que nada se perca e nenhuma chamada de negócio atrase

  # ADR-002
  Cenário: Lote válido é aceito depois de durável
    Dado um lote com 500 eventos "medicao.client" válidos do Coletor
    Quando o Coletor envia o lote ao endpoint de ingestão
    Então a resposta deve ser 202
    E os 500 eventos devem estar no log

  # RN33
  Cenário: Evento com documento em claro é recusado
    Dado um lote com 10 eventos em que o terceiro traz o documento "123.456.789-09" em claro
    Quando o Coletor envia o lote
    Então a resposta deve ser 400
    E a recusa deve apontar só a posição 3
    E os outros 9 eventos devem estar no log

  # Contrato de entrada
  Cenário: Reenvio do mesmo lote não duplica
    Dado que um lote de 100 eventos já foi aceito
    Quando o Coletor reenvia o mesmo lote
    Então a resposta deve ser 202
    E deve haver só 100 eventos gravados para esse lote

  # ADR-002
  Cenário: Produtor acima da cota recebe 429
    Dado que o Coletor passou da cota de ingestão do minuto
    Quando envia mais um lote
    Então a resposta deve ser 429 com "Retry-After"

  # PR04
  Cenário: PCM fora do ar não atrasa o produtor
    Dado que o consumidor do PCM está parado
    Quando o Coletor envia 10 lotes
    Então todos devem receber 202
    E o atraso do consumidor deve aparecer na observabilidade

  # Contrato de entrada
  Cenário: Eventos chegam fora de ordem
    Dado que o reporte de uma chamada chega antes da medição dela
    Quando a medição chega 3 horas depois
    Então os dois devem cair na janela da hora da chamada
