# Perguntas em aberto

Não há POC de PCM. Estas perguntas definem o escopo e foram levantadas **antes** de redigir a documentação, para não inventar regra. Cada resposta vira premissa, regra de negócio ou ADR, e a pergunta é riscada aqui, como no simulador.

**Situação:** PA01 a PA06, PA10 e PA13 respondidas em 22/11/2026. As demais aguardam. Onde há sugestão, ela é só ponto de partida.

## Escopo (bloqueantes)

| ID | Pergunta | Por que importa | Sugestão |
|---|---|---|---|
| <a id="pa01"></a>PA01 | ~~**Papéis.** O PCM valida só o que a instituição reporta como **receptora** (CLIENT, chamadas que o Coletor faz) ou também como **transmissora** (SERVER, chamadas que ela recebe de outras participantes)?~~ **Respondida:** os dois papéis, começando pelo CLIENT. O lado SERVER precisa de uma segunda fonte (o registro das chamadas recebidas), fora do Coletor. | — | — |
| <a id="pa02"></a>PA02 | ~~**"Dados das outras participantes".** A instituição só enxerga o próprio lado de cada chamada. Validar "o que as outras reportam" significa: (a) **estimar** o que a contraparte deveria reportar a partir do nosso registro da mesma chamada; (b) **ler** da PCM oficial os reportes ou relatórios de divergência que ela disponibiliza; ou (c) os dois?~~ **Respondida:** a primeira versão estima o que a contraparte deveria reportar a partir do nosso registro; a leitura do que a PCM oficial disponibiliza entra depois. | — | — |
| <a id="pa03"></a>PA03 | ~~**O que é "o reportado".** O PCM valida: (a) o **lote que o sistema de reporte vai enviar** à PCM, interceptado antes do envio; (b) a **telemetria bruta** do Coletor, calculando o que deveria ser reportado; ou (c) os dois, conciliando um com o outro?~~ **Respondida:** conciliar a telemetria bruta com o lote que o sistema de reporte vai enviar. | — | — |
| <a id="pa04"></a>PA04 | ~~**Quem envia à PCM oficial?** O PCM só valida e avisa, ou também passa a ser o caminho de envio?~~ **Respondida:** o PCM só valida e avisa; o envio continua no sistema atual. | — | — |
| <a id="pa05"></a>PA05 | ~~**Famílias de API.** Só dados (contas, cartões, crédito, investimentos, câmbio, cadastro), como no simulador, ou também consentimentos, recursos, token, DCR, pagamentos e Pix?~~ **Respondida:** tudo o que o Coletor chama (dados, consentimentos, recursos e token); pagamentos e Pix depois. | — | — |
| <a id="pa06"></a>PA06 | ~~**Ambiente de uso.** O PCM roda em produção, sobre tráfego real? Se sim, há dado pessoal (CPF/CNPJ, `consentId`) nos eventos.~~ **Respondida:** produção, sobre tráfego real, com o documento só em HMAC, como na telemetria da POC. | — | — |

## Comportamento

| ID | Pergunta | Sugestão |
|---|---|---|
| <a id="pa07"></a>PA07 | Qual o atraso aceitável entre a chamada e o alerta? Minutos (fluxo contínuo) ou dia seguinte (lote diário)? | Fluxo contínuo para prazo e campos; lote horário para pareamento |
| <a id="pa08"></a>PA08 | Por quanto tempo guardamos os eventos e os resultados das validações? | Eventos 90 dias, divergências e indicadores 13 meses |
| <a id="pa09"></a>PA09 | Para onde vão os alertas: painel, e-mail, chat, ferramenta de incidentes? | Painel e um canal de chat; incidente só no vermelho |
| <a id="pa10"></a>PA10 | ~~O PCM tem tela própria ou entra no mesmo back-office do MQD e do Coletor?~~ **Respondida:** back-office comum da plataforma, com um menu PCM. | — |
| <a id="pa11"></a>PA11 | As metas internas de indicador (por exemplo, p95 e disponibilidade) são as oficiais ou mais rígidas, para avisar antes? | Oficiais como limite vermelho e uma margem configurável como amarelo |
| <a id="pa12"></a>PA12 | O Simulador deve ganhar uma "PCM simulada" para testes de ponta a ponta? No simulador, isso ficou para depois da primeira versão. | Não no PCM; o PCM testa com lotes de eventos de exemplo |

## Técnica

| ID | Pergunta | Sugestão |
|---|---|---|
| <a id="pa13"></a>PA13 | ~~A stack segue a do simulador (.NET 10, MongoDB, Redis) mais o ClickHouse da POC para o volume de eventos?~~ **Respondida:** .NET 10, ClickHouse para eventos e agregados, MongoDB para cadastro e tratamento; Redis só se precisar. | — |
| <a id="pa14"></a>PA14 | Como o Coletor entrega os eventos: fila/stream, tabela compartilhada ou API? Ver [contrato de entrada](../01-requisitos/contrato-de-entrada.md). | Stream com entrega pelo menos uma vez e chave `fapiInteractionId` |
| <a id="pa18"></a>PA18 | Qual broker a instituição já opera em produção: Kafka, Redpanda, RabbitMQ (com Streams) ou nenhum? É o desempate do [ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md). | Kafka ou Redpanda; RabbitMQ Streams se for o que já existe |
| <a id="pa15"></a>PA15 | O nome "PCM" é o da plataforma oficial. Usamos outro nome para o módulo interno, para não confundir em conversa e em log? | "Validador PCM" no texto; `pcm` no código |

## Fontes e regras oficiais (levantadas na pesquisa)

| ID | Pergunta | Sugestão |
|---|---|---|
| <a id="pa19"></a>PA19 | Quem produz a **telemetria SERVER** (chamadas que a instituição recebe como transmissora)? O Coletor não vê esse tráfego. É o gateway de APIs, o próprio sistema de reporte ou outro? | O gateway, pelo mesmo endpoint de ingestão e o mesmo contrato do Coletor |
| <a id="pa20"></a>PA20 | A tolerância da meta diária é "3 dias por mês" (IN 706) ou "4 em 30 dias e 10 em 90 dias" (FAQ)? | IN 706, que é a norma |
| <a id="pa21"></a>PA21 | O corte das 08:00 de D+1 é em horário de Brasília (FAQ) ou GMT (páginas de SLA)? | GMT, que é o mais cedo, até confirmação |
| <a id="pa22"></a>PA22 | Item descartado volta como 207 (OpenAPI) ou 400 (exemplos do manual)? O sistema de reporte vê qual? | Tratar os dois como descarte |
| <a id="pa23"></a>PA23 | Qual o método oficial de cálculo de disponibilidade e tempo de resposta (Manual de APIs) usado sobre os dados da PCM? | Ler o Manual de APIs vigente antes da spec de indicadores |
| <a id="pa24"></a>PA24 | A taxa de conversão (consentimentos com token ÷ consentimentos criados) entra na primeira versão? Depende da fonte SERVER. | Depois da fonte SERVER estar estável |
| <a id="pa25"></a>PA25 | O sistema de reporte consegue enviar ao PCM uma cópia de cada lote **antes** do envio e a resposta da PCM oficial **depois**? | Sim, pelo mesmo endpoint de ingestão |
| <a id="pa26"></a>PA26 | Qual a antecedência dos alertas de prazo (padrão sugerido: 2 h antes das 08:00 de D+1 e 24 h antes do 7º dia)? | Os padrões sugeridos |

## Governança

| ID | Pergunta |
|---|---|
| <a id="pa16"></a>PA16 | Quem aprova as premissas, os casos de uso e as ADRs? |
| <a id="pa17"></a>PA17 | ~~Que regras internas de conformidade e de nomenclatura a documentação precisa seguir?~~ **Respondida em parte:** as regras recebidas já estão aplicadas; outras podem vir. |
