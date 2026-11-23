# language: pt
# Casos de uso: UC07 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md · Validações (VAL-xx): ../catalogo-de-validacoes.md
Funcionalidade: Calcular indicadores antes do ecossistema
  Como SRE e gerente de produto
  Quero ver os números que vão ser publicados
  Para agir antes de passar da meta

  # RN45, RN46, VAL-62
  Cenário: Pareamento estimado abaixo de 95%
    Dado que a Instituição A recebeu 1.000 chamadas da Instituição Gama em 21/11
    E que 60 delas não estão no lote de reporte SERVER
    Quando o dia fecha
    Então o pareamento estimado deve ser 94%
    E deve abrir uma ocorrência pela validação "VAL-62"

  # RN46, VAL-63
  Cenário: UNPAIRED e inconsistentes acima de 1%
    Dado que a API de contas teve 10.000 chamadas no dia
    E que o Validador PCM previu 80 UNPAIRED e 40 PAIRED_INCONSISTENT
    Quando o dia fecha
    Então deve abrir uma ocorrência pela validação "VAL-63"

  # RN44
  Cenário: Timeout tolerado não pesa nos 1%
    Dado que a API de contas teve 10.000 chamadas no dia
    E que o Validador PCM previu 95 PAIRED_INCONSISTENT por 408 com pelo menos 15.000 ms
    Quando o dia fecha
    Então não deve haver ocorrência pela validação "VAL-63"

  # RN62, VAL-64
  Esquema do Cenário: p95 do papel SERVER contra o SLA da classe
    Dado que o endpoint da classe "<classe>" teve p95 diário de <p95> ms
    Quando o dia fecha
    Então a ocorrência pela validação "VAL-64" deve <resultado>

    Exemplos:
      | classe     | p95  | resultado    |
      | alta       | 1400 | não existir  |
      | alta       | 1600 | existir      |
      | média      | 1900 | não existir  |
      | baixa      | 4100 | existir      |

  # RN61
  Cenário: Meta interna avisa antes da oficial
    Dado que a meta interna do SLA D+1 é 98% e a oficial é 95%
    Quando o SLA D+1 do dia fica em 97%
    Então o indicador deve ficar amarelo
    E a ocorrência deve ter severidade "alta"

  # RN64
  Cenário: Indicador de janela aberta é provisório
    Dado que a janela das 10:00 ainda não passou da marca d'água
    Quando a Júlia abre a visão geral
    Então os indicadores dessa janela devem aparecer como "provisório"
