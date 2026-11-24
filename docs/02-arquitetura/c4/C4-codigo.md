# C4 — Código

Níveis: [C1 — Contexto](C1-contexto.md) · [C2 — Contêineres](C2-conteineres.md) · [C3 — Componentes](C3-componentes.md)

Mostra as classes centrais do motor de validação, da conciliação e das ocorrências. É o desenho de referência para as specs; nomes de classe podem mudar no plano de cada spec, mas as fronteiras não. Nenhum código foi escrito ainda.

## Motor de validação

Cada validação implementa uma de duas portas: `IValidacaoDeItem`, que olha um evento só, ou `IValidacaoDeJanela`, que olha um conjunto já pareado. O motor não conhece nenhuma regra concreta: recebe as ativas do `CatalogoDeValidacoes`, na versão vigente.

```mermaid
classDiagram
  direction LR

  class EventoNormalizado {
    +Guid FapiInteractionId
    +Papel Papel
    +Fonte Fonte
    +string Endpoint
    +string HttpMethod
    +int StatusCode
    +DateTimeOffset Timestamp
    +double ProcessTimespanMs
    +Guid ClientOrgId
    +Guid ServerOrgId
    +Guid ClientSsId
    +IReadOnlyDictionary AdditionalInfo
    +Desfecho Desfecho
    +int Tentativa
  }

  class IValidacaoDeItem {
    <<interface>>
    +IdDeValidacao Id
    +EfeitoOficial Efeito
    +Resultado Avaliar(EventoNormalizado e, ContextoDeRegras c)
  }

  class IValidacaoDeJanela {
    <<interface>>
    +IdDeValidacao Id
    +IEnumerable~Resultado~ Avaliar(Par p, ContextoDeRegras c)
  }

  class ContextoDeRegras {
    +ListaDeEndpoints Endpoints
    +MatrizAdditionalInfo Matriz
    +Tolerancias Tolerancias
    +IRelogio Relogio
    +IParticipantes Participantes
  }

  class CatalogoDeValidacoes {
    +IReadOnlyList~IValidacaoDeItem~ DeItem(Versao v)
    +IReadOnlyList~IValidacaoDeJanela~ DeJanela(Versao v)
  }

  class MotorDeValidacao {
    +ResultadoDoItem ValidarItem(EventoNormalizado e)
    +ResultadoDaJanela ValidarJanela(Janela j)
  }

  class Resultado {
    +IdDeValidacao Validacao
    +int Versao
    +bool Falhou
    +Previsao Previsao
    +string Mensagem
  }

  class IdDeValidacao {
    <<value object>>
    +string Codigo
    +int Versao
  }

  class VAL04_FapiInteractionIdValido
  class VAL06_EndpointPorTemplate
  class VAL20_MatrizAdditionalInfo
  class VAL43_CampoDeComparacaoOficial
  class VAL50_TimeoutReportadoComo408

  IValidacaoDeItem <|.. VAL04_FapiInteractionIdValido
  IValidacaoDeItem <|.. VAL06_EndpointPorTemplate
  IValidacaoDeItem <|.. VAL20_MatrizAdditionalInfo
  IValidacaoDeJanela <|.. VAL43_CampoDeComparacaoOficial
  IValidacaoDeJanela <|.. VAL50_TimeoutReportadoComo408

  MotorDeValidacao --> CatalogoDeValidacoes
  MotorDeValidacao --> ContextoDeRegras
  MotorDeValidacao ..> EventoNormalizado
  MotorDeValidacao ..> Resultado
  Resultado --> IdDeValidacao
```

<!-- svg: 02-arquitetura--c4--C4-codigo--1.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C4-codigo--1.svg)</sub>

- A mensagem de uma validação de campo usa o formato oficial `<tipo>: <detalhe>` ([F14](../../00-visao-geral/referencias.md#f14)).
- `ContextoDeRegras` é imutável e montado por versão: reprocessar com outra versão é montar outro contexto ([ADR-005](../../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)).
- Nenhuma validação lê o relógio do sistema: só `IRelogio`.

## Conciliação e estimativa da contraparte

```mermaid
classDiagram
  direction LR

  class Janela {
    +DateTimeOffset Inicio
    +DateTimeOffset Fim
    +DateTimeOffset MarcaDagua
    +SituacaoDaJanela Situacao
    +int Versao
  }

  class ChaveDePareamento {
    <<value object>>
    +Guid FapiInteractionId
    +Papel Papel
    +Guid Contraparte
  }

  class Par {
    +ChaveDePareamento Chave
    +IReadOnlyList~EventoNormalizado~ Medicoes
    +IReadOnlyList~EventoNormalizado~ Reportes
    +ReporteEsperado Contraparte
  }

  class Conciliador {
    +ResultadoDeConciliacao Conciliar(Par p, Tolerancias t)
  }

  class EstimadorDeContraparte {
    +ReporteEsperado Estimar(EventoNormalizado medicao)
    +PrevisaoDePareamento Prever(EventoNormalizado reporte, ReporteEsperado esperado)
  }

  class ReporteEsperado {
    +Papel Papel
    +int StatusCodeProvavel
    +string Endpoint
    +Guid ClientOrgId
    +Guid ServerOrgId
    +Confianca Confianca
  }

  class ResultadoDeConciliacao {
    <<enumeration>>
    Coerente
    FaltandoNoReporte
    SemMedicao
    Duplicado
    CampoDiferente
  }

  class PrevisaoDePareamento {
    <<enumeration>>
    Paired
    PairedInconsistent
    Unpaired
    Single
  }

  class FechadorDeJanela {
    +void Fechar(Janela j)
    +void Reabrir(Janela j, IEnumerable~ChaveDePareamento~ afetadas)
  }

  FechadorDeJanela --> Janela
  FechadorDeJanela --> Conciliador
  FechadorDeJanela --> EstimadorDeContraparte
  Par --> ChaveDePareamento
  Par --> ReporteEsperado
  Conciliador ..> ResultadoDeConciliacao
  EstimadorDeContraparte ..> PrevisaoDePareamento
  EstimadorDeContraparte ..> ReporteEsperado
```

<!-- svg: 02-arquitetura--c4--C4-codigo--2.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C4-codigo--2.svg)</sub>

- `Par` é montado por uma consulta no ClickHouse sobre a tabela bruta, agrupando pela chave ([ADR-003](../../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)); o domínio não sabe de onde ele veio.
- `EstimadorDeContraparte` aplica os riscos de [RN43](../../01-requisitos/regras-de-negocio.md#rn43). A `Confianca` sobe quando o risco tem evidência direta (status de intermediário, identificador repetido) e é baixa quando é só provável (timeout).

## Ocorrências

```mermaid
classDiagram
  direction LR

  class Ocorrencia {
    +Guid Id
    +IdDeValidacao Validacao
    +Severidade Severidade
    +EstadoDaOcorrencia Estado
    +Guid Organizacao
    +string Endpoint
    +string HttpMethod
    +DateOnly Dia
    +long Contagem
    +IReadOnlyList~Guid~ Evidencias
    +Assumir(usuario)
    +Resolver(usuario, motivo)
    +AceitarRisco(usuario, motivo)
    +MarcarFalsoPositivo(usuario, motivo)
    +EncerrarPorDadoAtrasado()
    +EncerrarPorNovaVersao(IdDeValidacao nova)
    +Reabrir(evidencias)
  }

  class AgrupadorDeOcorrencias {
    +IEnumerable~Ocorrencia~ Agrupar(IEnumerable~Resultado~ falhas)
  }

  class EntradaDeHistorico {
    +DateTimeOffset Quando
    +string Autor
    +string De
    +string Para
    +string Motivo
  }

  class IAlertas {
    <<interface>>
    +Enviar(Ocorrencia o)
  }

  Ocorrencia "1" --> "*" EntradaDeHistorico
  AgrupadorDeOcorrencias ..> Ocorrencia
  Ocorrencia ..> IAlertas : crítica ao abrir
```

<!-- svg: 02-arquitetura--c4--C4-codigo--3.svg --><sub>🔍 [Abrir o diagrama em tela cheia (SVG, com zoom)](../../diagramas/02-arquitetura--c4--C4-codigo--3.svg)</sub>

- As transições seguem a máquina de estados do [modelo de domínio](../../03-design/classes/modelo-de-dominio.md#ocorrencia). Transição inválida lança erro de domínio; `AceitarRisco` e `MarcarFalsoPositivo` exigem motivo ([RN72](../../01-requisitos/regras-de-negocio.md#rn72)).
- A evidência guarda até 5 `fapiInteractionId` ([RN70](../../01-requisitos/regras-de-negocio.md#rn70)).

## Portas e adaptadores

| Porta (domínio) | Adaptador | Contêiner |
|---|---|---|
| `IFonteDeEventos` | Consumidor do log (Kafka; Redpanda no ambiente local) | Consumidor |
| `IRepositorioDeEventos` | ClickHouse, insert em lote síncrono | Consumidor |
| `IConsultaDePares` | ClickHouse, consulta por janela | Worker |
| `IRepositorioDeOcorrencias` | MongoDB, com histórico na mesma transação | Worker, API |
| `IRepositorioDeRegras` | MongoDB, versionado | Todos, com cache |
| `IParticipantes` | Cadastro alimentado pelo Diretório | Todos, com cache |
| `IAlertas` | Chat e ferramenta de incidentes | Worker |
| `IRelogio` | Relógio do sistema; fixo nos testes | Todos |
| `IStatusOficial` (segunda versão) | `GET /report-api/v1/private/report/{fapiInteractionId}` | Worker |
