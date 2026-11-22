# Termo de Abertura do Projeto

## Problema
Toda participante do Open Finance Brasil reporta à **PCM**, a Plataforma de Coleta de Métricas do ecossistema, as chamadas de API que faz e que recebe. A partir desses reportes, o ecossistema calcula disponibilidade, desempenho e erro de cada participante, e compara o que a receptora diz com o que a transmissora diz sobre a mesma chamada.

Hoje a instituição só descobre uma não conformidade **depois** que a PCM oficial processa os dados: um evento que não foi reportado, um reporte fora do prazo, um campo errado, um indicador abaixo do mínimo ou uma divergência com o que a outra participante reportou. Nesse ponto o dado já foi para o regulador, e corrigir custa mais.

## Objetivo
Detectar **antes** do processamento oficial o que vai aparecer como não conformidade na PCM, tanto no que a própria instituição reporta quanto no que se espera que as outras participantes reportem sobre as mesmas chamadas.

Para isso, o módulo PCM:
1. recebe o que foi **medido** (a telemetria das chamadas) e o que vai ser **reportado** (o lote de reporte);
2. valida o reporte contra as regras oficiais de campos e prazos;
3. concilia o medido com o reportado;
4. estima o que a contraparte de cada chamada deveria reportar e aponta onde vai haver divergência;
5. calcula os indicadores como a PCM oficial calcularia e avisa antes de o limite estourar.

## Lugar na plataforma
A plataforma de consumo de Open Finance tem quatro módulos:

| Módulo | Papel |
|---|---|
| Simulador | Instituições simuladas para desenvolvimento e homologação |
| Coletor | Chama as transmissoras e **produz** a telemetria de cada chamada |
| MQD | Valida a qualidade dos dados recebidos (Motor de Qualidade de Dados) |
| **PCM** | Valida o que é reportado à Plataforma de Coleta de Métricas (este repositório) |

O Coletor é o produtor; MQD e PCM consomem o que ele produz ([contrato de entrada](../01-requisitos/contrato-de-entrada.md)).

## Stakeholders
| Papel | Descrição |
|---|---|
| Analista de conformidade Open Finance | Responde pelos reportes e pelas divergências perante o ecossistema |
| Engenharia do reporte | Mantém o sistema que envia os reportes à PCM oficial |
| Engenharia do Coletor e da transmissora | Produzem a telemetria que o PCM consome |
| Operação (SRE) | Recebe os alertas de indicador e de prazo |
| Produto Open Finance | Acompanha os indicadores e a relação com as outras participantes |
| Revisores | Negócio, conformidade, segurança da informação e arquitetura |

## Escopo inicial
- **Ingestão** da telemetria CLIENT (Coletor), da telemetria SERVER (chamadas recebidas) e do lote de reporte, por um endpoint próprio ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md))
- **Validação de campos** do evento contra o contrato oficial de reporte
- **Validação de prazo**: evento reportado dentro do prazo oficial, e evento que vai estourar o prazo
- **Conciliação** entre medido e reportado: evento faltando, sobrando, duplicado ou com campo diferente
- **Estimativa da contraparte**: o que a outra participante deveria reportar sobre a mesma chamada e onde a divergência é provável
- **Indicadores**: disponibilidade, latência e erro calculados como no ecossistema, com metas internas de aviso
- **Tratamento**: cada ocorrência tem dono, situação e histórico
- Famílias: tudo o que o Coletor chama (dados, consentimentos, recursos e token) e o que a instituição recebe como transmissora nessas mesmas famílias
- Menu PCM no back-office comum da plataforma

## Fora de escopo (a definir)
- **Enviar** reportes à PCM oficial. O PCM só valida e avisa; o envio continua no sistema atual ([PR03](premissas.md#pr03)).
- **Ler** da PCM oficial os reportes ou relatórios de divergência das outras participantes: segunda versão ([PA02](../07-gerenciamento/perguntas.md#pa02)).
- Pagamentos, Pix e demais famílias que o Coletor não chama ([PA05](../07-gerenciamento/perguntas.md#pa05)).
- Qualidade do conteúdo das respostas: é papel do MQD.
- Certificação: o PCM não prova conformidade; ele antecipa o que a PCM oficial vai apontar.

## Premissas e restrições
Ver [Premissas do projeto](premissas.md). As regras oficiais citadas foram lidas nas fontes de [referências](referencias.md), mas a interpretação ainda precisa de revisão humana.
