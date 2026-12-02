# C3 — Componentes

Níveis: [C1 — Contexto](C1-contexto.md) · [C2 — Contêineres](C2-conteineres.md) · [C4 — Código](C4-codigo.md)

Mostra os módulos e o caminho de um evento, da ingestão à ocorrência.

```mermaid
flowchart LR
  subgraph ing["Ingestor"]
    i1["Autenticar produtor<br/><small>cota, fluxo permitido</small>"]
    i2["Validar contrato<br/><small>formato, documento em claro,<br/>corpo presente</small>"]
    i3["Publicar no log<br/><small>chave: fapiInteractionId</small>"]
    i1-->i2-->i3
  end

  subgraph cons["Consumidor"]
    c1["Desduplicar<br/><small>eventId</small>"]
    c2["Normalizar<br/><small>template, papel, organizações</small>"]
    c3["Validar item<br/><small>VAL-01 a VAL-23</small>"]
    c4["Gravar lote<br/><small>eventos e resultados</small>"]
    c1-->c2-->c3-->c4
  end

  subgraph wk["Worker (por janela)"]
    w1["Marca d'água<br/><small>janela aberta ou fechada</small>"]
    w2["Conciliar<br/><small>VAL-40 a VAL-46</small>"]
    w3["Estimar contraparte<br/><small>VAL-50 a VAL-58</small>"]
    w4["Prazos<br/><small>VAL-30 a VAL-34</small>"]
    w5["Indicadores<br/><small>VAL-60 a VAL-64</small>"]
    w6["Ocorrências<br/><small>agrupar, abrir, encerrar</small>"]
    w7["Alertas"]
    w1-->w2-->w3-->w6
    w1-->w4-->w6
    w1-->w5-->w6
    w6-->w7
  end

  i3 --> c1
  c4 --> w1

  reg["Regras<br/><small>endpoints, matriz, validações,<br/>metas, tolerâncias (versionadas)</small>"]
  par["Participantes<br/><small>Diretório</small>"]
  rel["Relógio"]

  c2 -.-> par
  c3 -.-> reg
  w2 -.-> reg
  w3 -.-> reg
  w4 -.-> rel
  w1 -.-> rel
  w5 -.-> reg
```

<!-- svg: 02-arquitetura--c4--C3-componentes--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C3-componentes--1.svg)</sub>

| Módulo | Responsabilidade |
|---|---|
| Ingestor | Contrato, autenticação e cota por produtor, recusa de corpo e de documento em claro, publicação no log |
| Importador do fornecedor | Lê o lote e a resposta na forma que o fornecedor oferecer e publica no ingestor ([PA25](../../07-gerenciamento/perguntas.md#pa25)) |
| Normalização | Converte medição e reporte para o mesmo modelo: papel, template, organizações, `timestamp` e `processTimespan` pela definição vigente na data ([RN16](../../01-requisitos/regras-de-negocio.md#rn16)) |
| Validação de item | Aplica as validações que olham um item só ([catálogo](../../01-requisitos/catalogo-de-validacoes.md#campo)) |
| Janelas | Marca d'água, fechamento e reabertura ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)) |
| Conciliação | Medido pela biblioteca × reportado pelo fornecedor, por papel ([PR09](../../00-visao-geral/premissas.md#pr09)) |
| Estimativa | Reporte esperado da contraparte e previsão de pareamento |
| Prazos | Contagem regressiva e projeção dos SLAs |
| Indicadores | Agregados por dia, organização, endpoint e método, com metas |
| Ocorrências | Agrupamento, estados, histórico e reabertura |
| Alertas | Três níveis (informativo, amarelo, vermelho), sem repetição ([RN73](../../01-requisitos/regras-de-negocio.md#rn73)) |
| Regras | Cadastros versionados e reprocessamento ([ADR-005](../../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)) |
| Participantes | Organizações e software statements, a partir do Diretório |
| Relógio | Hora injetada, para testes de prazo e de janela sem esperar |

Cada validação é uma porta testável sozinha ([C4](C4-codigo.md)). Os módulos não se referenciam; conversam pelas portas do domínio ([ADR-006](../../05-adr/ADR-006-monolito-modular.md)).
