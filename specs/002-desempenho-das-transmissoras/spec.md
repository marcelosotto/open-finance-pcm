# Feature Specification: Desempenho das transmissoras

**Feature Branch**: `main` (commit direto na branch do checkout)

**Created**: 2026-12-04

**Status**: Draft

**Input**: User description: "Desempenho das transmissoras: disponibilidade por minuto, dia e 90 dias, P95 diário contra o SLA da classe, situação do dia e do mês, limites 429/423/529 à parte, erros por status e código, evidências, e a API P-11 com o GET /chamadas/{fapiInteractionId} da medição. Usar docs/ e desempenho-das-transmissoras.feature. Nome curto: desempenho-das-transmissoras"

**Fontes**: [UC13](../../docs/01-requisitos/casos-de-uso/README.md#uc13) · [UC12](../../docs/01-requisitos/casos-de-uso/README.md#uc12) (só a medição) · [desempenho-das-transmissoras.feature](../../docs/01-requisitos/gherkin/desempenho-das-transmissoras.feature) · RN48 a RN59, RN64 · VAL-65 a VAL-69 · UI10 a UI14 · [API P-11](../../docs/02-arquitetura/api.md) · [modelo de dados](../../docs/04-dados/modelo-de-dados.md)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ver quem está fora da regra oficial no mês (Priority: P1)

Júlia (SRE) abre o desempenho do mês e vê, para cada transmissora:
- quantas chamadas a instituição fez;
- quantos endpoints estão conformes, dentro da tolerância e não conformes;
- a disponibilidade do mês e a disponibilidade dos últimos 90 dias;
- o pior P95 contra o SLA do endpoint;
- os limites recebidos (429, 423 e 529).

Cada número traz a etiqueta "pela medição da instituição" e a quantidade de chamadas em que se baseia.

**Why this priority**: é o que a PCM oficial vai avaliar. Saber antes, por banco, é o objetivo do bloco.

**Independent Test**: com medições de exemplo gravadas, `GET /api/v1/desempenho/transmissoras?mes=` devolve as contagens e situações esperadas.

**Acceptance Scenarios**:

1. **Given** 100 chamadas de coleta, 50 de tráfego e 30 de carga ao Banco Alfa, **When** o desempenho do dia é calculado, **Then** o Banco Alfa tem 150 chamadas (RN48).
2. **Given** um minuto com 255 chamadas 200, 3 chamadas 500, 1 chamada 408 e 2 chamadas 404, **When** a disponibilidade do minuto é calculada, **Then** ela é 255/259, e as 2 chamadas 404 aparecem como recusas (RN51).
3. **Given** 9 chamadas 200 e 1 falha de conexão sem status num minuto, **When** a disponibilidade é calculada, **Then** ela é 90% (RN51).
4. **Given** 50 chamadas 200 e 10 chamadas 429, 423 ou 529 num minuto, **When** o desempenho é calculado, **Then** a disponibilidade é 100% e o quadro de limites mostra as 10 (RN50, RN55).
5. **Given** 10 chamadas 200 e 1 `cancelled-before-send`, **When** o desempenho é calculado, **Then** o minuto tem 10 chamadas válidas (RN50).
6. **Given** a média das disponibilidades por minuto de ontem em 94,2%, **When** o dia fecha, **Then** o dia fica não conforme na disponibilidade e aponta a VAL-67 (RN52).
7. **Given** chamadas medidas hoje, **When** o desempenho é consultado, **Then** os números de hoje vêm com situação "provisorio" (RN64).
8. **Given** qualquer consulta de desempenho, **Then** cada número traz a etiqueta da medição da instituição e a quantidade de chamadas (RN49).

---

### User Story 2 - Descer da transmissora ao endpoint e ao dia (Priority: P1)

Júlia abre uma transmissora. Vê os endpoints, do pior para o melhor, cada um com:
- a situação do mês;
- um quadrado por dia: conforme, dentro da tolerância, não conforme ou sem chamada.

Abre um endpoint. Vê uma linha por dia, com chamadas, P95, SLA, disponibilidade e situação, e a série por hora do dia escolhido.

**Why this priority**: sem o zoom, o número ruim não leva à causa.

**Independent Test**: `GET /desempenho/endpoints`, `/dias` e `/horas` devolvem a situação de cada dia e do mês pela RN53 e pela RN54.

**Acceptance Scenarios**:

1. **Given** 10.555 chamadas 200 a um endpoint num dia, **When** o P95 é calculado, **Then** ele é o tempo na posição 10.027 da lista em ordem crescente (RN53).
2. **Given** um endpoint de SLA 1.500 ms, **When** o P95 do dia é 1.400 ou 1.500, **Then** o dia fica conforme. Com 1.750 ou 1.800, fica dentro da tolerância. Com 1.820, fica não conforme (RN54).
3. **Given** 30 dias com chamadas, 27 conformes e 3 dentro da tolerância, **When** o mês fecha, **Then** o endpoint fica conforme no mês (RN54).
4. **Given** 31 dias, com 28 conformes, 2 dentro da tolerância e 1 não conforme, **When** o mês fecha, **Then** o endpoint fica não conforme (RN54).
5. **Given** que até o dia 12 o endpoint teve 9 dias conformes e 3 dentro da tolerância, **When** o dia 12 fecha, **Then** o endpoint fica "em risco" no mês e aponta a VAL-66.

---

### User Story 3 - Ver os erros e as chamadas de exemplo (Priority: P2)

Júlia abre os erros de uma transmissora numa janela de tempo. Eles vêm agrupados por status, `errorCodes` e `outcome`, e cada grupo traz:
- a quantidade de ocorrências;
- a primeira e a última ocorrência;
- se ainda está acontecendo.

Em seguida, pede até 5 chamadas de exemplo, de um erro ou de um dia lento. Abre uma delas pelo `fapiInteractionId`.

**Why this priority**: é o que leva à conversa com a transmissora ou ao fornecedor.

**Independent Test**: `GET /desempenho/erros`, `/evidencias` e `/chamadas/{fapiInteractionId}` devolvem os grupos, as 5 chamadas e a medição.

**Acceptance Scenarios**:

1. **Given** respostas 503 com `SERVICE_UNAVAILABLE` entre 10:00 e 10:40 e o relógio às 10:45, **When** os erros da última hora são consultados, **Then** o grupo vem com primeira ocorrência 10:00, última 10:40 e não "ainda acontecendo" (RN57).
2. **Given** um dia não conforme com 400 chamadas, **When** as evidências são pedidas com `lentas=true`, **Then** vêm as 5 chamadas mais lentas, com o `fapiInteractionId` (RN58).
3. **Given** a chamada "6f1c2d3e-0000-4000-8000-000000000001" medida com 408 depois de 15.020 ms, **When** ela é consultada pelo `fapiInteractionId`, **Then** vem a medição, com statusCode 408, outcome "timeout", processTimespan 15020 e attempt (UC12).

---

### Edge Cases

- **Minuto sem chamada válida:** não tem valor e não entra na média do dia (RN51).
- **Dia sem chamada 2XX:** fica sem P95 e sem situação de tempo de resposta.
- **Endpoint sem classe de frequência:** fica sem SLA. O dia mostra o P95 com a situação "sem SLA" e não conta para conforme ou não conforme no mês.
- **Endpoint desconhecido:** com `endpoint` vazio e `unknownEndpoint` = `true`, o endpoint aparece como "endpoint desconhecido", agrupado pelo método e pela versão.
- **Evento que chega atrasado para um dia já calculado:** o dia é recalculado e a situação muda; o mesmo vale para os 7 dias de atraso tolerado.
- **`mes` fora do formato `AAAA-MM`, `dia` fora de `AAAA-MM-DD` ou `de`/`ate` com mais de 90 dias:** `422`.
- **Transmissora sem chamadas no mês:** não aparece na lista.
- **`GET /chamadas/{fapiInteractionId}` sem medição nos últimos 90 dias:** `404`.
- **Repetição da mesma chamada (`attempt` > 1):** cada tentativa é uma chamada HTTP e conta (RN48). Hoje o Coletor manda `attempt` sempre 1 (defeito conhecido).

## Requirements *(mandatory)*

### Functional Requirements

**Cálculo**

- **FR-001**: O sistema MUST calcular o desempenho só com `role` = `CLIENT` e `source` `trafego` ou `coleta`. O recorte é por transmissora (`serverOrgId`), endpoint, método e versão *major* da API, e o dia é o dia UTC (RN48).
- **FR-002**: O sistema MUST excluir da disponibilidade e do tempo de resposta as chamadas 423, 429 e 529, as com `processTimespan` ≤ 0 e as `cancelled-before-send` (RN50).
- **FR-003**: A disponibilidade de cada minuto MUST ser 2XX ÷ (2XX + 408 + 5XX + 422 + falha de conexão). Os demais 4XX contam como recusas, e o minuto sem chamada válida não tem valor (RN51).
- **FR-004**: A disponibilidade diária MUST ser a média dos minutos com valor. A longa MUST ser a média das diárias com valor nos 90 dias corridos até o dia. Abaixo de 95% (diária) ou de 99,5% (longa), o valor fica não conforme e aponta a VAL-67 ou a VAL-68 (RN52).
- **FR-005**: O P95 diário MUST usar só as chamadas 2XX válidas: os tempos em ordem crescente e o valor na posição `i95 = arredondar(0,95 × n)`, com o meio arredondado para cima. O SLA MUST seguir a classe de frequência: 1.500 ms para `alta` e `media-alta`, 2.000 ms para `media` e 4.000 ms para `baixa` (RN53).
- **FR-006**: O dia MUST ficar conforme quando P95 ≤ SLA, dentro da tolerância quando P95 ≤ SLA × 1,2 e não conforme acima disso. O dia não conforme aponta a VAL-65 (RN54).
- **FR-007**: O mês do endpoint MUST ficar conforme quando os dias conformes forem pelo menos `arredondar(0,9 × dias com chamadas)` e nenhum dia for não conforme. Senão, fica não conforme. Enquanto o mês não fecha, fica "em risco" e aponta a VAL-66 quando os dias dentro da tolerância passam de 10% dos dias com chamadas (RN54).
- **FR-008**: O sistema MUST contar à parte, por dia: 429, 423, 529 e 202. O 202 também conta como sucesso. Também MUST contar o consumo do mês: os 2XX e os 423 (RN55, RN56).
- **FR-009**: O dia corrente e o mês corrente MUST vir com situação "provisorio"; os fechados vêm com "fechado" (RN64).
- **FR-010**: O cálculo MUST ser repetível: os mesmos eventos dão o mesmo resultado, um evento reenviado não conta duas vezes, e um evento atrasado faz o dia ser recalculado (constituição VII).

**API P-11 (para o BFF)**

- **FR-011**: `GET /api/v1/desempenho/transmissoras?mes=` MUST devolver uma linha por transmissora com chamadas no mês:
  - `organisationId` e `chamadas`;
  - `conformes`, `dentroDaTolerancia` e `naoConformes` (contagem de endpoints);
  - `disponibilidadeDoMes` e `disponibilidadeLonga`;
  - o pior `p95` com o `sla` dele;
  - `limites` (`429`, `423` e `529`) e `situacao`.
  
  A ordem é mais endpoints não conformes primeiro.
- **FR-012**: `GET /api/v1/desempenho/endpoints?mes=&transmissora=` MUST devolver uma linha por endpoint, método e versão com:
  - `situacaoDoMes` e `emRisco`;
  - `dias[]`, com `dia` e `situacao`;
  - `chamadas`, `disponibilidade`, `p95DoPiorDia`, `sla`, `frequencyClass` e `limites`.
  
  O pior vem primeiro.
- **FR-013**: `GET /api/v1/desempenho/dias?mes=&transmissora=&endpoint=&metodo=&versao=` MUST devolver um item por dia com:
  - `chamadas`, `p95`, `sla`, `disponibilidade` e `situacao`;
  - `situacaoDaDisponibilidade`, `erros`, `recusas` e `limites`;
  - `validacoes`: a VAL-65 e a VAL-67, quando se aplicam.
- **FR-014**: `GET /api/v1/desempenho/horas?dia=&transmissora=&endpoint=&metodo=&versao=` MUST devolver 24 itens com `chamadas`, `erros`, `disponibilidade`, `p95` e `limites`.
- **FR-015**: `GET /api/v1/desempenho/erros?de=&ate=&transmissora=[&endpoint=&metodo=]` MUST agrupar os não 2XX por `statusCode`, `errorCode` e `outcome`. Cada grupo traz:
  - `tipo` (`erro`, `limite` ou `recusa`) e `ocorrencias`;
  - `primeiraEm` e `ultimaEm`;
  - `aindaAcontecendo`, verdadeiro quando há ocorrência nos últimos 10 minutos.
  
  A janela vai até 90 dias (RN57).
- **FR-016**: `GET /api/v1/desempenho/evidencias?dia=&transmissora=&endpoint=&metodo=` MUST receber um de `statusCode`, `errorCode`, `outcome` ou `lentas=true` e devolver até 5 chamadas:
  - `fapiInteractionId`, `timestamp`, `statusCode` e `outcome`;
  - `processTimespan`, `attempt` e `correlationId`.
  
  Com `lentas=true`, vêm as mais lentas; nos outros casos, as mais recentes (RN58).
- **FR-017**: `GET /api/v1/chamadas/{fapiInteractionId}` MUST devolver as medições da chamada dos últimos 90 dias, todas as tentativas, no esquema `Medicao`. Sem medição, devolve `404` (UC12). Os outros blocos da investigação (lote, resposta oficial, previsão) ficam para as specs deles.
- **FR-018**: Toda resposta de desempenho MUST trazer `base: "medicao-da-instituicao"` e a quantidade de chamadas de cada número (RN49).
- **FR-019**: O OpenAPI MUST ganhar as rotas P-11 com a classe `agregado` (a de `evidencias` é `tecnico`), e a cópia do back-office MUST ser atualizada.

### Key Entities

- **Desempenho do dia:** uma linha por dia × transmissora × endpoint × método × versão major, com:
  - chamadas válidas, sucessos, erros e recusas;
  - 429, 423, 529 e 202;
  - disponibilidade diária, P95, SLA, classe de frequência e situação;
  - quando foi calculado.
- **Grupo de erro:** status, `errorCode`, `outcome` e tipo, com a contagem, a primeira e a última ocorrência.
- **Evidência:** uma chamada de exemplo, com os campos da medição.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Para os mesmos eventos, o P95, a disponibilidade e as situações batem exatamente com o cálculo feito à mão nos cenários do `.feature`.
- **SC-002**: Uma chamada medida aparece no desempenho do dia em até 2 minutos.
- **SC-003**: A tela da lista de transmissoras do mês responde em até 1 s no ambiente local, com um mês de coleta do Simulador.
- **SC-004**: Reenviar os mesmos eventos não muda nenhum número.
- **SC-005**: De uma transmissora não conforme, a Júlia chega a uma chamada de exemplo em até 4 cliques (transmissora › endpoint › dia › evidência).

## Assumptions

- A fórmula segue a leitura atual das RN51 a RN54. A forma de juntar os minutos no dia e quais status entram no P95 ficam a confirmar no Manual vigente (PA23). A mudança, se vier, é de regra, com nova versão.
- As ocorrências e os alertas da VAL-65 a VAL-69 são da spec 003. Aqui, o dia e o mês só apontam a validação (`validacoes`, `emRisco`). Os passos "deve abrir uma ocorrência" do `.feature` passam a "deve apontar a VAL-xx".
- A VAL-69 (limites acima da meta interna) depende das metas da spec 004. Aqui, os limites são só contados.
- A tela T27 (BFF e portal) é a spec seguinte da sequência.
- O mês é o mês UTC, e a lista mostra só transmissoras com chamadas no mês.
