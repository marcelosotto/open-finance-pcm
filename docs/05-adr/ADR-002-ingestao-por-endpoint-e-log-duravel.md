# ADR-002: Ingestor próprio do Validador PCM e log durável

**Status:** Aceito. O Kafka foi confirmado pelo time de infra em 23/11/2026 ([PA18](../07-gerenciamento/perguntas.md#pa18)).
**Data:** 2026-11-22, revisado em 2026-11-23

Relacionados: [C2](../02-arquitetura/c4/C2-conteineres.md) · [contrato de entrada](../01-requisitos/contrato-de-entrada.md) · [ADR-003](ADR-003-pareamento-por-janela-e-marca-dagua.md) · [ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)

## Contexto
O Validador PCM recebe três fluxos de eventos ([contrato de entrada](../01-requisitos/contrato-de-entrada.md)):

1. a **medição**, um registro por chamada com `role` CLIENT (o SERVER está adiado, [RN03](../01-requisitos/regras-de-negocio.md#rn03)), produzida pela biblioteca de medição do Coletor; o desenho também valeria para a medição nas APIs que respondem ([PA19](../07-gerenciamento/perguntas.md#pa19));
2. o **lote de reporte**, isto é, o que o fornecedor de Open Finance envia à PCM oficial;
3. a **resposta oficial** a cada lote, também vinda do fornecedor ([PA25](../07-gerenciamento/perguntas.md#pa25)).

O volume acompanha todo o tráfego Open Finance da instituição, nos dois papéis, com picos no início da coleta diária e na carga inicial de recursos. O número exato ainda não é conhecido ([PA28](../07-gerenciamento/perguntas.md#pa28)). Os produtores são de outros times ou de fora da instituição e não podem depender da disponibilidade nem do formato interno do Validador PCM.

O Validador PCM tem uma particularidade que o Validador MQD não tem. Ele **cruza** fluxos diferentes da mesma chamada: o que a receptora e a transmissora reportam, e o que foi medido contra o que foi reportado. Os dois lados chegam em momentos diferentes, e o reporte oficial tem prazo próprio ([RN20](../01-requisitos/regras-de-negocio.md#rn20)). Por isso o cruzamento só fecha depois de uma janela de tempo, e eventos atrasados precisam reabrir o resultado. Uma mudança de regra também exige **reprocessar** o passado ([ADR-005](ADR-005-regras-versionadas-e-reprocessamento.md)).

Na concepção houve duas hipóteses. A primeira era um endpoint que enfileirasse num RabbitMQ, juntasse lotes, validasse e gravasse no ClickHouse. A segunda era uma API de ingestão única da plataforma, distribuindo para Validador MQD e Validador PCM. A decisão de 22/11/2026 é **um ingestor por módulo** ([PA14](../07-gerenciamento/perguntas.md#pa14)). A comparação abaixo foi feita sem partir de nenhuma das duas. Ela fica como registro: depois dela, o time de infra confirmou o Kafka, que a instituição já opera, e o RabbitMQ deixou de ser alternativa ([PA18](../07-gerenciamento/perguntas.md#pa18)).

## Ponto fixo, em qualquer opção
**O broker nunca é exposto aos produtores.** Quem produz fala com o **ingestor** do Validador PCM, com contrato versionado, autenticação por produtor e resposta `202` só depois de o lote estar durável. Assim:
- o Validador PCM pode trocar o broker sem mudar os produtores;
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

## Decisão
1. **Um ingestor por módulo.** O Validador PCM tem o próprio ingestor, os próprios tópicos no Kafka, o próprio validador e o próprio banco no ClickHouse. O Validador MQD tem os dele. A biblioteca de medição envia aos dois: ao Validador MQD, metadados e corpo; ao Validador PCM, **só metadados**. O Validador PCM nunca recebe o corpo ([ADR-004](ADR-004-pseudonimizacao-do-documento.md)).
2. **Transporte:** HTTP com lotes JSON comprimidos com gzip. O ingestor responde `202` só depois de o lote estar no log, e o broker nunca é exposto. gRPC fica como evolução do mesmo contrato, se o teste de carga (k6) pedir ([PA14](../07-gerenciamento/perguntas.md#pa14)).
3. **Log durável com replay:** **Kafka**, particionado por `fapiInteractionId`, com releitura de 30 dias, sempre atrás do ingestor. Essa retenção cobre o prazo de 7 dias do reporte, a margem de atraso e o reenvio pela releitura ([RN20](../01-requisitos/regras-de-negocio.md#rn20), [PA08](../07-gerenciamento/perguntas.md#pa08)). É o Kafka que a instituição já opera, confirmado pelo time de infra ([PA18](../07-gerenciamento/perguntas.md#pa18)): **um cluster compartilhado pela plataforma, com tópicos separados por módulo** (Validador MQD, Validador PCM, Coletor), cada um com **ACL e retenção próprias**. Só o ingestor do Validador PCM escreve nos tópicos dele, e só o consumidor do Validador PCM lê. RabbitMQ, clássico ou Streams, não é alternativa.
4. **Consumidor em lote em .NET**, que valida o evento, insere em lotes grandes e síncronos no ClickHouse e só então confirma o offset. Sem o motor Kafka do ClickHouse.
5. **Tabela bruta no ClickHouse** (o banco do Validador PCM no ClickHouse gerenciado BYOC, [ADR-001](ADR-001-stack-dotnet-clickhouse-mongodb.md)) como fonte do pareamento, das janelas e do reprocessamento de curto prazo, com eventos por 90 dias. Divergências e indicadores ficam por 13 meses. A retenção está pendente do jurídico ([PA08](../07-gerenciamento/perguntas.md#pa08)).
6. **Importador do fornecedor.** O lote e a resposta oficial chegam do fornecedor de Open Finance por API, export ou webhook, a definir com ele ([PA25](../07-gerenciamento/perguntas.md#pa25)). Um importador do Validador PCM adapta a forma do fornecedor aos fluxos `reporte.lote` e `reporte.resposta` e publica no mesmo ingestor. O resto do Validador PCM não muda quando a forma de acesso muda.
7. **Tudo roda 100% local com docker compose:** ingestor, Redpanda no lugar do Kafka (mesmo protocolo, menos peças), ClickHouse e MongoDB. Os testes de integração usam Testcontainers ([RNF11](../01-requisitos/requisitos.md#rnf11), [PR10](../00-visao-geral/premissas.md#pr10)).

**Por que não (c):** é a mais simples, mas devolve ao produtor a lentidão do ClickHouse, e isso quebra o isolamento justamente no pico. **Por que não (d) sozinha:** a latência atrasa os alertas de campo e de prazo, que precisam sair em minutos ([PA07](../07-gerenciamento/perguntas.md#pa07)). **Por que não uma ingestão única da plataforma:** ela acopla o Validador MQD e o Validador PCM no mesmo caminho quente e na mesma retenção, e o Validador PCM nunca deve ver o corpo que passa pelo Validador MQD.

## Consequências
- Cada módulo opera um ingestor e tópicos próprios, num cluster Kafka compartilhado que o time de infra já opera; não há peça nova por módulo. A ACL por tópico impede que um módulo leia ou escreva nos tópicos de outro.
- A biblioteca envia duas vezes cada chamada, uma por módulo. O envio é em segundo plano e não atrasa a chamada ([PR04](../00-visao-geral/premissas.md#pr04)); a biblioteca mantém um buffer por destino, e a queda de um validador não afeta o outro.
- O contrato com os produtores fica estável mesmo se o broker mudar.
- Reprocessar uma regra nova é reler a tabela bruta; refazer a própria ingestão é reler o log dentro dos 30 dias. O Coletor não guarda eventos depois do aceite: o reenvio é sempre pela releitura do log.
- O número de partições dos tópicos do Validador PCM depende do volume ([PA28](../07-gerenciamento/perguntas.md#pa28)).
- Onde o ingestor, o consumidor e o worker rodam em produção ainda depende do time de infra ([PA29](../07-gerenciamento/perguntas.md#pa29)); o desenho não muda com a escolha.
