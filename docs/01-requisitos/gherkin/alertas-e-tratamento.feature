# language: pt
# Casos de uso: UC08, UC09, UC10, UC11 — ../casos-de-uso/README.md
# Regras (RNxx): ../regras-de-negocio.md
Funcionalidade: Tratar ocorrências, alertar e manter regras
  Como analista e administrador
  Quero que cada problema tenha dono, destino e histórico
  Para responder ao ecossistema com evidência

  # RN70
  Cenário: Falhas iguais se agrupam
    Dado 300 itens do dia com a mesma falha "VAL-06" no mesmo endpoint e método
    Quando o Validador PCM abre as ocorrências
    Então deve haver uma ocorrência com contagem 300
    E a evidência deve ter até 5 fapiInteractionId

  # RN72
  Cenário: Aceitar risco exige motivo
    Dado uma ocorrência aberta
    Quando a Helena tenta marcá-la como "ACEITA" sem motivo
    Então a mudança deve ser recusada

  # RN72
  Cenário: Ocorrência resolvida reabre se a falha volta
    Dado uma ocorrência "RESOLVIDA" da validação "VAL-06"
    Quando a mesma falha aparece no dia seguinte
    Então a ocorrência deve voltar a "ABERTA" com a nova evidência

  # RN73, PA09
  Esquema do Cenário: Destino do alerta pelo nível
    Dado uma ocorrência de severidade "<severidade>"
    Quando o Validador PCM alerta
    Então o alerta deve ir para "<destino>"

    Exemplos:
      | severidade | destino                                                        |
      | baixa      | painel                                                         |
      | média      | painel e chat do time                                          |
      | alta       | painel e chat do time                                          |
      | crítica    | painel, chat do time, ferramenta de incidentes e conformidade  |

  # RN73
  Cenário: Alerta crítico não se repete
    Dado uma ocorrência crítica aberta que já gerou alerta
    Quando a mesma falha aparece de novo na hora seguinte
    Então nenhum novo alerta deve ser enviado
    E a contagem da ocorrência deve aumentar

  # RN74 (spec 007, estimativa da contraparte)
  @spec-007
  Cenário: Ocorrência com contraparte mostra os dois lados
    Dado uma ocorrência da validação "VAL-50" com o Banco Beta
    Quando a Helena abre a ocorrência
    Então deve ver o que a Instituição A mediu e reportou
    E o que se estima que o Banco Beta reporte, marcado como "estimativa"

  # RN80, PR01 (spec 004, regras e metas versionadas)
  @spec-004
  Cenário: Meta interna mais frouxa que a oficial
    Dado que a meta oficial do SLA D+1 é 95%
    Quando o administrador tenta salvar a meta interna de 93%
    Então a mudança deve ser recusada

  # RN05, RN80 (spec 004)
  @spec-004
  Cenário: Nova lista de endpoints aceitos
    Dado a lista de endpoints aceitos na versão 15
    Quando o administrador publica a versão 16 com um endpoint novo
    Então os lotes validados depois devem usar a versão 16
    E o histórico deve ter autor, data e o endpoint incluído

  # RN82, ADR-005 (spec 009, reprocessamento)
  @spec-009
  Cenário: Reprocessar com uma versão nova de regra
    Dado ocorrências abertas da validação "VAL-20" versão 1 na última semana
    Quando o administrador reprocessa a semana com a versão 2, com motivo
    Então as ocorrências que deixam de existir devem ficar "SUPERADA_POR_NOVA_VERSAO"
    E as novas devem nascer abertas citando a versão 2
