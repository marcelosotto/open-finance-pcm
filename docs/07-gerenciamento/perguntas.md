# Perguntas em aberto

Não há POC de PCM. Estas perguntas definem o escopo e foram levantadas **antes** de redigir a documentação, para não inventar regra. Cada resposta vira premissa, regra de negócio ou ADR, e a pergunta é riscada aqui, como no simulador.

**Situação em 22/11/2026:** todas as perguntas da lista original foram respondidas. Algumas respostas são propostas que ainda dependem de outra área; elas ficam com **Pendente de** e o responsável, por papel. PA27 nasceu da revisão das respostas e foi respondida em 23/11/2026.

## Escopo

| ID | Pergunta e resposta |
|---|---|
| <a id="pa01"></a>PA01 | ~~**Papéis.** O Validador PCM valida só o CLIENT ou também o SERVER?~~ **Respondida:** os dois papéis, começando pelo CLIENT. **Revisão de 04/12/2026:** o Coletor só mede o CLIENT, e o SERVER foi adiado até haver produtor ([RN03](../01-requisitos/regras-de-negocio.md#rn03)). |
| <a id="pa02"></a>PA02 | ~~**"Dados das outras participantes".** Estimar, ler da PCM oficial ou os dois?~~ **Respondida:** a primeira versão estima o que a contraparte deveria reportar a partir da nossa medição; a leitura do que a PCM oficial disponibiliza entra depois. |
| <a id="pa03"></a>PA03 | ~~**O que é "o reportado".** Lote, telemetria bruta ou os dois?~~ **Respondida:** conciliar a medição com o lote que o fornecedor de Open Finance envia ([PA25](#pa25)). |
| <a id="pa04"></a>PA04 | ~~**Quem envia à PCM oficial?**~~ **Respondida:** o Validador PCM só valida e avisa; quem envia é o fornecedor de Open Finance ([PA25](#pa25)). |
| <a id="pa05"></a>PA05 | ~~**Famílias de API.**~~ **Respondida:** dados, consentimentos, recursos e token; pagamentos e Pix depois. |
| <a id="pa06"></a>PA06 | ~~**Ambiente de uso.**~~ **Respondida:** produção, sobre tráfego real, com o documento só em HMAC; homologação usa o Simulador. |

## Comportamento

| ID | Pergunta e resposta |
|---|---|
| <a id="pa07"></a>PA07 | ~~Qual o atraso aceitável entre a chamada e o alerta?~~ **Respondida:** minutos para prazo em risco e quebra de regra de campo; até 1 hora para pareamento e tendência ([RNF02](../01-requisitos/requisitos.md#rnf03)). |
| <a id="pa08"></a>PA08 | ~~Por quanto tempo guardamos eventos e resultados?~~ **Proposta aprovada:** log de ingestão de 30 dias, eventos e resultados por item de 90 dias, divergências e indicadores de 13 meses. **Pendente de:** jurídico/DPO, que revisa também o acesso de operação do fornecedor do ClickHouse gerenciado (BYOC, só pelo plano de controle; [PA18](#pa18)). |
| <a id="pa09"></a>PA09 | ~~Para onde vão os alertas?~~ **Respondida:** três níveis. Informativo só no painel; amarelo no painel e no chat do time; vermelho também na ferramenta de incidentes, com cópia para conformidade quando houver impacto regulatório ([RN73](../01-requisitos/regras-de-negocio.md#rn73)). |
| <a id="pa10"></a>PA10 | ~~Tela própria ou back-office comum?~~ **Respondida:** back-office comum da plataforma, com um menu PCM. |
| <a id="pa11"></a>PA11 | ~~Metas internas: oficiais ou mais rígidas?~~ **Respondida:** a meta oficial é o limite vermelho; uma margem configurável antes dela é o amarelo (por exemplo, 80% do caminho até a meta) ([RN61](../01-requisitos/regras-de-negocio.md#rn61)). |
| <a id="pa12"></a>PA12 | ~~"PCM simulada" no Simulador?~~ **Respondida:** não. O Validador PCM nunca fala com a PCM oficial; os testes usam arquivos de exemplo de lote e de resposta ([estratégia de testes](../06-testes/estrategia-de-testes.md)). |

## Técnica

| ID | Pergunta e resposta |
|---|---|
| <a id="pa13"></a>PA13 | ~~Stack?~~ **Respondida:** .NET 10, ClickHouse para eventos e agregados, MongoDB para cadastro e tratamento; Redis só se precisar. |
| <a id="pa14"></a>PA14 | ~~Como os eventos chegam?~~ **Respondida:** cada módulo tem o próprio ingestor. A biblioteca de medição envia ao Validador PCM por HTTP, com lotes JSON comprimidos com gzip, só metadados; gRPC fica como evolução, se o teste de carga pedir ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)). |
| <a id="pa18"></a>PA18 | ~~Qual broker e que bases a infra já opera?~~ **Respondida em 23/11/2026 pelo time de infra:** **Kafka**, que a instituição já opera, sempre atrás do ingestor, com releitura de 30 dias; RabbitMQ Streams deixa de ser alternativa. Um **cluster Kafka compartilhado** pela plataforma, com tópicos separados por módulo (Validador MQD, Validador PCM, Coletor), cada um com ACL e retenção próprias. **ClickHouse gerenciado no modelo BYOC** (Bring Your Own Cloud): roda na conta de nuvem da instituição (dados, discos e rede dela), e o fornecedor do ClickHouse opera só pelo plano de controle; um banco por módulo, partição mensal e TTL pela retenção. **MongoDB** para cadastro e tratamento; Redis só se precisar. No ambiente local: Redpanda e contêineres de ClickHouse e MongoDB ([RNF11](../01-requisitos/requisitos.md#rnf11)). O acesso de operação do fornecedor do ClickHouse vai para revisão do jurídico junto da [PA08](#pa08). |
| <a id="pa29"></a>PA29 | Onde o Validador PCM roda em produção: Kubernetes, contêineres gerenciados ou VMs? Junto: qual o provedor de nuvem da conta BYOC do ClickHouse e se o Kafka e o MongoDB ficam na mesma conta. **Pendente de:** time de infra. |
| <a id="pa31"></a>PA31 | A API do Validador PCM aceita só o BFF do back-office: por mTLS interno ou por token de serviço? Quem emite e gira a credencial? **Pendente de:** time de infra. No ambiente local, um token de teste fixo ([API](../02-arquitetura/api.md)). |
| <a id="pa32"></a>PA32 | No ambiente local não há Diretório. De onde vem o cadastro de participantes ([RN81](../01-requisitos/regras-de-negocio.md#rn81))? Proposta: ler as transmissoras do Coletor (`GET /api/v1/transmissoras`), que já tem os bancos do Simulador. **Pendente de:** staff de engenharia. |
| <a id="pa30"></a>PA30 | Que serviços de apoio já existem para usar: cofre de segredos, Prometheus/Grafana, logs e tracing, ferramenta de incidentes? **Pendente de:** time de infra. |
| <a id="pa15"></a>PA15 | ~~Nome do módulo interno?~~ **Respondida:** "Validador PCM" no texto; "PCM oficial" para a plataforma do Open Finance; `pcm` no código. |

## Fontes e regras oficiais

| ID | Pergunta e resposta |
|---|---|
| <a id="pa19"></a>PA19 | ~~Quem produz a telemetria SERVER?~~ **Respondida:** uma biblioteca (middleware) nas APIs que respondem, o mesmo modelo da biblioteca CLIENT nos sistemas que chamam. Um só jeito de medir nos dois lados, fora do caminho da chamada. |
| <a id="pa20"></a>PA20 | ~~Tolerância da meta diária: IN 706 ou FAQ?~~ **Leitura conservadora:** IN 706 (3 dias por mês). **A confirmar** com o Open Finance. |
| <a id="pa21"></a>PA21 | ~~Fuso do corte das 08:00 de D+1?~~ **Leitura conservadora:** GMT. **A confirmar** com o Open Finance. |
| <a id="pa22"></a>PA22 | ~~Item descartado volta como 207 ou 400?~~ **Leitura conservadora:** tratar os dois como descarte. **A confirmar** com o Open Finance. |
| <a id="pa23"></a>PA23 | ~~Método oficial de cálculo de disponibilidade e tempo de resposta?~~ **Decisão:** ler o Manual de APIs vigente antes da spec de indicadores. **A confirmar** a versão vigente. **Leitura de 04/12/2026:** as páginas "Tempo de Resposta das APIs" ([F31](../00-visao-geral/referencias.md#f31), arquivada) e "Desempenho e Disponibilidade" ([F32](../00-visao-geral/referencias.md#f32), rascunho) dão o método usado em [RN51](../01-requisitos/regras-de-negocio.md#rn51) a [RN54](../01-requisitos/regras-de-negocio.md#rn54); falta conferir no Manual vigente, em especial os status do P95 ([contradição](../00-visao-geral/referencias.md#contradicoes)) e como os minutos viram o dia. |
| <a id="pa24"></a>PA24 | ~~Taxa de conversão na primeira versão?~~ **Respondida:** depois, quando a medição SERVER estiver estável ([adiados](../01-requisitos/regras-de-negocio.md#adiados)). |
| <a id="pa25"></a>PA25 | ~~Quem envia o lote e a resposta?~~ **Respondida:** quem envia à PCM oficial é o **fornecedor de Open Finance**. O Validador PCM pede a ele acesso ao lote e à resposta oficial (API, export ou webhook), de preferência antes do envio; sem isso, confere em D+1. O Validador PCM passa a ser **auditoria independente do fornecedor** ([PR09](../00-visao-geral/premissas.md#pr09)). **Pendente de:** fornecedor de Open Finance (forma de acesso e se ele reporta também o lado SERVER). |
| <a id="pa26"></a>PA26 | ~~Antecedência dos alertas de prazo?~~ **Respondida:** 2 h antes das 08:00 (GMT) de D+1 e 24 h antes do 7º dia, configuráveis no back-office. O alerta serve para acionar o fornecedor ([RN23](../01-requisitos/regras-de-negocio.md#rn23)). |
| <a id="pa27"></a>PA27 | ~~A decisão sobre nomes pediu `processTimespan` "até o primeiro byte", mas a definição oficial vigente desde a release 2026D é "até o último byte recebido" no CLIENT ([F19](../00-visao-geral/referencias.md#f19)). Qual vale?~~ **Respondida em 23/11/2026:** vale a regra oficial vigente, conferida nas Release Notes da 2026D: no CLIENT, `processTimespan` vai até o último byte da resposta recebido ([PR01](../00-visao-geral/premissas.md#pr01)). A biblioteca envia `timeToFirstByte` como campo extra ([contrato](../01-requisitos/contrato-de-entrada.md)). Sem ADR de desvio. O Coletor alinha o contrato dele. |

## Volume

| ID | Pergunta e resposta |
|---|---|
| <a id="pa28"></a>PA28 | Quantas chamadas por dia e por papel, e qual o pico por segundo? Dimensiona o ingestor, as partições do Kafka e o ClickHouse. **Pendente de:** levantar no painel do proxy do fornecedor, no gateway ou nos números do reporte. |

## Governança

| ID | Pergunta e resposta |
|---|---|
| <a id="pa16"></a>PA16 | ~~Quem aprova premissas, casos de uso e ADRs?~~ **Respondida:** o staff de engenharia aprova o técnico e as ADRs; conformidade/jurídico aprova o regulatório e a LGPD. |
| <a id="pa17"></a>PA17 | ~~Que regras internas de conformidade e de nomenclatura a documentação precisa seguir?~~ **Respondida em parte:** as regras recebidas estão aplicadas; outras podem vir. |

## <a id="pendencias-por-responsavel"></a>Pendências por responsável

| Responsável | Itens |
|---|---|
| Jurídico/DPO | [PA08](#pa08) retenção; acesso de operação do fornecedor do ClickHouse BYOC ([PA18](#pa18)) |
| Time de infra | [PA29](#pa29) onde roda em produção, provedor da conta BYOC, Kafka e MongoDB na mesma conta; [PA30](#pa30) serviços de apoio existentes; [PA31](#pa31) autenticação do BFF na API |
| Fornecedor de Open Finance | [PA25](#pa25) acesso ao lote e à resposta; se reporta o lado SERVER |
| Open Finance Brasil | [PA20](#pa20), [PA21](#pa21), [PA22](#pa22), [PA23](#pa23) leituras conservadoras |
| Engenharia de Open Finance | [PA28](#pa28) volume |
| Staff de engenharia | [PA32](#pa32) participantes no ambiente local |
