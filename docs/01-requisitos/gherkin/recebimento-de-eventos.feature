# language: pt
# Casos de uso: UC01 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Contrato: ../contrato-de-entrada.md
Funcionalidade: Receber eventos dos produtores
  Como biblioteca de medição ou importador do fornecedor de Open Finance
  Quero entregar eventos ao ingestor do Validador PCM sem depender dele
  Para que nada se perca e nenhuma chamada de negócio atrase

  # ADR-002
  Cenário: Lote válido é aceito depois de durável
    Dado um lote com 500 eventos "chamada.capturada" válidos, com role "CLIENT"
    Quando a biblioteca de medição envia o lote ao ingestor
    Então a resposta deve ser 202
    E os 500 eventos devem estar no log

  # ADR-002, PA19, RN03 (papel SERVER adiado)
  @adiado
  Cenário: Medição SERVER entra pelo mesmo fluxo
    Dado um lote com 200 eventos "chamada.capturada" com role "SERVER", da biblioteca nas APIs que respondem
    Quando a biblioteca envia o lote ao ingestor
    Então a resposta deve ser 202
    E os eventos devem ser gravados com role "SERVER"

  # RN33
  Cenário: Evento com documento em claro é recusado
    Dado um lote com 10 eventos em que o terceiro traz o documento "123.456.789-09" em claro
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E a lista rejected deve apontar só a posição 3
    E os outros 9 eventos devem estar no log

  # ADR-004
  Cenário: Evento com corpo de resposta é recusado
    Dado um lote com 5 eventos em que o segundo traz o corpo da resposta
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E a lista rejected deve apontar só a posição 2

  # RN13, contrato de entrada
  Cenário: Status zero é recusado
    Dado um evento de timeout com statusCode 0
    Quando a biblioteca envia o lote
    Então a lista rejected deve apontar o evento
    E o motivo deve dizer que o timeout de 15 segundos é 408 e que a falha sem status deixa o campo vazio

  # Contrato de entrada, RN19
  Cenário: Propriedades de additionalInfo chegam dentro do objeto
    Dado um evento "chamada.capturada" CLIENT com additionalInfo contendo consentId "urn:bancoalfa:C1DD33123" e personType "PF"
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E o evento deve ser gravado com o additionalInfo como chegou
    E o consentId deve ficar disponível para o pareamento

  # Contrato de entrada, RN19
  Cenário: Propriedade de additionalInfo no primeiro nível é recusada
    Dado um lote com 3 eventos em que o segundo traz consentId no primeiro nível, fora do additionalInfo
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E a lista rejected deve apontar só a posição 2
    E o motivo deve dizer que consentId vai dentro de additionalInfo

  # RN09
  Cenário: Evento de outro ambiente é recusado
    Dado um lote com 3 eventos em que o primeiro traz environment de outro ambiente
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E a lista rejected deve apontar só a posição 1

  # RN09
  Cenário: Teste de carga é gravado, mas não entra na conciliação
    Dado um lote com 100 eventos "chamada.capturada" com source "carga"
    Quando a biblioteca envia o lote
    Então a resposta deve ser 202
    E os 100 eventos devem ser gravados com source "carga"
    E nenhum deles deve entrar em conciliação, indicadores ou ocorrências

  # Contrato de entrada
  Cenário: Reenvio do mesmo lote não duplica
    Dado que um lote de 100 eventos já foi aceito
    Quando a biblioteca reenvia o mesmo lote, com os mesmos eventId
    Então a resposta deve ser 202
    E deve haver só 100 eventos gravados para esse lote

  # Contrato de entrada
  Cenário: Lote que não é um array JSON é recusado inteiro
    Dado um lote cujo conteúdo, depois do gzip, é um objeto JSON e não um array
    Quando a biblioteca envia o lote
    Então a resposta deve ser 400
    E nenhum evento do lote deve estar no log

  # ADR-002
  Cenário: Produtor acima da cota recebe 429
    Dado que a biblioteca passou da cota de ingestão do minuto
    Quando envia mais um lote
    Então a resposta deve ser 429 com "Retry-After"

  # PR04
  Cenário: Validador PCM fora do ar não atrasa o produtor
    Dado que o consumidor do Validador PCM está parado
    Quando a biblioteca envia 10 lotes
    Então todos devem receber 202
    E o atraso do consumidor deve aparecer na observabilidade

  # ADR-002, PA25 (spec da conciliação)
  @pendente-pa25
  Cenário: Lote do fornecedor entra pelo importador
    Dado um arquivo de exemplo com o lote que o fornecedor de Open Finance enviou à PCM oficial
    Quando o importador do fornecedor lê o arquivo
    Então o ingestor deve receber um evento "reporte.lote" com o batchId do arquivo
    E os itens devem ficar exatamente como o fornecedor enviou

  # Contrato de entrada, PA25 (o lado do reporte entra na spec da conciliação)
  @pendente-pa25
  Cenário: Eventos chegam fora de ordem
    Dado que o reporte de uma chamada chega antes da medição dela
    Quando a medição chega 3 horas depois
    Então os dois devem cair na janela da hora da chamada
