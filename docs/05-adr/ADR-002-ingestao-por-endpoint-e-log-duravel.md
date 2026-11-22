# ADR-002: Ingestão por endpoint próprio e log durável

**Status:** Proposto
**Data:** 2026-11-22

Relacionados: [C2](../02-arquitetura/c4/C2-conteineres.md) · [contrato de entrada](../01-requisitos/contrato-de-entrada.md) · [ADR-003](ADR-003-pareamento-por-janela-e-marca-dagua.md) · [ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)

## Contexto
O PCM recebe três fluxos de eventos ([contrato de entrada](../01-requisitos/contrato-de-entrada.md)):

1. a **telemetria CLIENT**, produzida pelo Coletor a cada chamada que a instituição faz como receptora;
2. a **telemetria SERVER**, com as chamadas que a instituição recebe como transmissora;
3. o **lote de reporte**, isto é, o que o sistema de reporte vai enviar à PCM oficial.

O volume acompanha todo o tráfego Open Finance da instituição, com picos no início da coleta diária e na carga inicial de recursos. Os produtores são de outros times e não podem depender da disponibilidade nem do formato interno do PCM.

O PCM tem uma particularidade que o MQD e o Coletor não têm. Ele **cruza** fluxos diferentes da mesma chamada: o que a receptora e a transmissora reportam, e o que foi medido contra o que vai ser reportado. Os dois lados chegam em momentos diferentes, e o reporte oficial tem prazo próprio ([RN20](../01-requisitos/regras-de-negocio.md#rn20)). Por isso o cruzamento só fecha depois de uma janela de tempo, e eventos atrasados precisam reabrir o resultado. Uma mudança de regra também exige **reprocessar** o passado ([ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)).

**Hipótese levantada na concepção (não é decisão):** um endpoint que aceite muito throughput, enfileire num RabbitMQ, junte em lotes maiores, valide e grave no ClickHouse, sem expor o broker aos produtores. Este ADR compara essa hipótese com as alternativas, sem partir dela.

## Ponto fixo, em qualquer opção
**O broker nunca é exposto aos produtores.** Quem produz fala com um **endpoint de ingestão** do PCM, com contrato versionado, autenticação por produtor e resposta `202` só depois de o lote estar durável. Assim:
- o PCM pode trocar o broker sem mudar os produtores;
- cada produtor tem cota e identidade próprias, e um produtor ruidoso não derruba os outros;
- o contrato é validado na porta: lote malformado volta `400` ao produtor, e não vira lixo na fila.

## Critérios
| Critério | O que se pergunta |
|---|---|
| Throughput | Aguenta o pico sem crescer a latência do produtor? |
| Latência | Quanto tempo do evento até o alerta? A meta é minutos ([PA07](../07-gerenciamento/perguntas.md#pa07)). |
| Durabilidade | O `202` garante que o evento não se perde se um nó cair? |
| Replay e reprocessamento | Dá para reler o passado depois de mudar uma regra ou corrigir um defeito? |
| Backpressure | O que acontece quando o ClickHouse ou o validador ficam lentos? |
| Isolamento dos produtores | Um produtor ruim afeta os outros? |
| Escrita no ClickHouse | O ClickHouse recebe poucos inserts grandes, como prefere? |
| Janelas e atraso | Como a opção ajuda a fechar o cruzamento CLIENT × SERVER e reporte × telemetria? |
| Custo operacional | Quantas peças novas para operar, monitorar e atualizar? |

## Opções

### (a) Endpoint + RabbitMQ + batcher + ClickHouse
O endpoint publica cada lote numa fila. Um consumidor junta lotes maiores, valida e insere no ClickHouse.
- **Filas clássicas ou quorum:** a mensagem some quando é confirmada. Não há replay; reprocessar exige guardar o bruto em outro lugar. Com fila longa, o desempenho cai, e o broker sofre justamente no pico, quando o ClickHouse atrasa.
- **RabbitMQ Streams:** log com retenção e leitura por offset, como o Kafka. Resolve o replay dentro da retenção e aguenta throughput alto. O ecossistema de consumidores em lote e de observabilidade é menor que o do Kafka, e o ClickHouse não tem integração nativa madura com Streams.
- **Janelas e atraso:** o broker não ajuda; o cruzamento fica no ClickHouse, como em todas as opções.
- **Custo:** baixo se a instituição já opera RabbitMQ; senão, uma peça nova.

### (b) Endpoint + Kafka ou Redpanda + consumidor em lote
O endpoint publica no tópico, particionado pela chave de pareamento (`fapiInteractionId`). Um consumidor em lote valida e insere no ClickHouse. Alternativa: o motor Kafka do ClickHouse lê o tópico direto.
- **Replay:** nativo, por offset e por tempo, dentro da retenção. Reprocessar é criar um grupo de consumo novo.
- **Throughput e backpressure:** o log absorve o pico em disco, sem perder desempenho com atraso do consumidor. O atraso do consumidor é uma métrica padrão.
- **Escrita no ClickHouse:** o consumidor controla o tamanho do lote. O motor Kafka do ClickHouse economiza um serviço, mas tira a validação do .NET e esconde erros de parse dentro do banco; por isso não é a forma preferida aqui.
- **Janelas e atraso:** a partição pela chave de pareamento deixa os dois lados da mesma chamada no mesmo consumidor, o que permite um pré-pareamento em memória. O fechamento definitivo continua no ClickHouse.
- **Custo:** alto se for um cluster novo; Redpanda reduz peças (sem ZooKeeper nem JVM). Baixo se a instituição já opera Kafka.

### (c) Endpoint gravando direto no ClickHouse (`async_insert` ou tabela Buffer)
O endpoint valida e insere; o ClickHouse junta os inserts pequenos.
- **Menos peças:** nenhuma fila nova.
- **Durabilidade:** com `wait_for_async_insert=1` o `202` só sai depois da gravação, mas a latência do produtor passa a ser a do ClickHouse. A tabela Buffer perde dados se o servidor cair.
- **Backpressure:** o ClickHouse lento ou fora devolve o problema direto ao produtor, que precisa de fila própria. Isso quebra o isolamento.
- **Replay:** a tabela bruta no ClickHouse **é** o replay, dentro do TTL. Funciona bem para reprocessar regra, mas não protege contra um defeito na própria gravação.
- **Medido na POC:** o `async_insert` cerca de triplicou a latência de lotes de 20 mil linhas, e por isso a POC inseria de forma síncrona em lotes grandes.

### (d) Landing em object storage + carga em lote
O endpoint grava arquivos (Parquet ou JSON comprimido) num bucket; uma carga periódica insere no ClickHouse.
- **Durabilidade e replay:** as melhores e as mais baratas; o bucket guarda o bruto por anos.
- **Latência:** minutos a dezenas de minutos, pelo ciclo da carga. Atende o pareamento, que já espera a janela, mas atrasa o alerta de campo e de prazo.
- **Custo:** baixo em operação; exige controle de arquivos já carregados para não duplicar.

## Comparação
| Critério | (a) RabbitMQ clássico | (a) RabbitMQ Streams | (b) Kafka/Redpanda | (c) Direto no ClickHouse | (d) Object storage |
|---|---|---|---|---|---|
| Throughput no pico | Médio | Alto | Alto | Médio, preso ao ClickHouse | Alto |
| Latência até o alerta | Segundos | Segundos | Segundos | Segundos | Minutos |
| Durabilidade do `202` | Boa (quorum) | Boa | Boa | Boa só com espera síncrona | Ótima |
| Replay | Não | Sim, na retenção | Sim, na retenção | Pela tabela bruta | Sim, longo prazo |
| Backpressure | Fraca com fila longa | Boa | Boa | Volta ao produtor | Boa |
| Isolamento dos produtores | Bom | Bom | Bom | Fraco | Bom |
| Escrita eficiente no ClickHouse | Sim, pelo batcher | Sim, pelo batcher | Sim, pelo consumidor | Depende do `async_insert` | Sim, cargas grandes |
| Ajuda no pareamento por janela | Não | Pouco | Sim, pela partição por chave | Não | Não |
| Peças novas | 1 (se não existir) | 1 (se não existir) | 1 (se não existir) | 0 | 1 bucket + agendador |

**Em todas as opções**, o cruzamento por janela e o tratamento de dado atrasado ficam no ClickHouse, sobre a tabela bruta, com marca d'água ([ADR-003](ADR-003-pareamento-por-janela-e-marca-dagua.md)). Nenhum broker fecha uma janela de horas com eventos atrasados de forma mais simples que uma consulta sobre a tabela bruta. A escolha do broker muda durabilidade, replay e pico, e não a lógica do pareamento.

## Decisão (proposta)
1. **Endpoint de ingestão próprio** (HTTP/2 com lotes JSON comprimidos; gRPC como opção do mesmo contrato), que responde `202` só depois de o lote estar no log. O broker nunca é exposto.
2. **Log durável com replay** entre o endpoint e o ClickHouse: **Kafka ou Redpanda**, particionado por `fapiInteractionId`, com retenção mínima igual ao maior prazo de reporte mais a margem de atraso ([RN20](../01-requisitos/regras-de-negocio.md#rn20)). **RabbitMQ Streams é equivalente aceitável** se a instituição já operar RabbitMQ e não Kafka: o critério de desempate é a peça que já se opera ([PA18](../07-gerenciamento/perguntas.md#pa18)). Fila clássica sem replay fica descartada.
3. **Consumidor em lote em .NET**, que valida o evento, insere em lotes grandes e síncronos no ClickHouse e só então confirma o offset. Sem o motor Kafka do ClickHouse.
4. **Tabela bruta no ClickHouse** como fonte do pareamento, das janelas e do reprocessamento de curto prazo. Object storage fica como cópia de longo prazo, se a retenção pedida passar do TTL da tabela ([PA08](../07-gerenciamento/perguntas.md#pa08)).

**Por que não (c):** é a mais simples, mas devolve ao produtor a lentidão do ClickHouse, e isso quebra o isolamento justamente no pico. **Por que não (d) sozinha:** a latência atrasa os alertas de campo e prazo, que são o motivo do PCM.

## Consequências
- Uma peça nova se a instituição não operar nenhum dos brokers; mitigável pela escolha de [PA18](../07-gerenciamento/perguntas.md#pa18).
- O contrato com os produtores fica estável mesmo se o broker mudar.
- Reprocessar uma regra nova é reler a tabela bruta; refazer a própria ingestão é reler o log dentro da retenção.
- O mesmo padrão pode servir ao MQD e ao Coletor. A decisão final deve ser a mesma para os três módulos, para a plataforma operar um broker só.
