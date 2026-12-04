# Termo de Abertura do Projeto

## Problema
Toda participante do Open Finance Brasil reporta à **PCM**, a Plataforma de Coleta de Métricas do ecossistema, as chamadas de API que faz e que recebe. A partir desses reportes, o ecossistema calcula disponibilidade, desempenho e erro de cada participante, e compara o que a receptora diz com o que a transmissora diz sobre a mesma chamada.

Hoje a instituição só descobre uma não conformidade **depois** que a PCM oficial processa os dados: um evento que não foi reportado, um reporte fora do prazo, um campo errado, um indicador abaixo do mínimo ou uma divergência com o que a outra participante reportou. Nesse ponto o dado já foi para o regulador, e corrigir custa mais.

## Objetivo
Detectar **antes** do processamento oficial o que vai aparecer como não conformidade na PCM, tanto no que a própria instituição reporta quanto no que se espera que as outras participantes reportem sobre as mesmas chamadas.

Para isso, o Validador PCM:
1. recebe o que foi **medido** (a telemetria das chamadas, pela biblioteca de medição) e o que foi **reportado** (o lote que o fornecedor de Open Finance envia);
2. valida o reporte contra as regras oficiais de campos e prazos;
3. concilia o medido com o reportado;
4. estima o que a contraparte de cada chamada deveria reportar e aponta onde vai haver divergência;
5. calcula os indicadores como a PCM oficial calcularia e avisa antes de o limite estourar.

Com isso, o Validador PCM é também uma **auditoria independente do fornecedor de Open Finance**: compara a medição da instituição com o que o fornecedor reporta em nome dela ([PR09](premissas.md#pr09)).

## Lugar na plataforma
A plataforma de consumo de Open Finance tem quatro módulos:

| Módulo | Papel |
|---|---|
| Simulador | Instituições simuladas para desenvolvimento e homologação |
| Coletor | Captura e envia: a coleta ativa e a **biblioteca de medição**, que mede cada chamada que a instituição faz às transmissoras (CLIENT), no gateway e na coleta. A medição nas APIs que respondem (SERVER) está adiada |
| Validador MQD | Valida a qualidade dos dados, antes do MQD oficial |
| **Validador PCM** | Valida o que é reportado à Plataforma de Coleta de Métricas (este repositório) |

A biblioteca do Coletor é o produtor da medição. Cada validador tem o **próprio ingestor**: a biblioteca envia ao Validador MQD metadados e corpo, e ao Validador PCM só metadados ([contrato de entrada](../01-requisitos/contrato-de-entrada.md)). Na plataforma, "PCM oficial" e "MQD oficial" são as plataformas do Open Finance; "Validador PCM" e "Validador MQD" são os nossos módulos.

## Stakeholders
| Papel | Descrição |
|---|---|
| Analista de conformidade Open Finance | Responde pelos reportes e pelas divergências perante o ecossistema |
| Fornecedor de Open Finance | Opera o envio dos reportes à PCM oficial em nome da instituição |
| Engenharia de Open Finance | Aciona o fornecedor quando o Validador PCM aponta um problema no reporte |
| Engenharia do Coletor | Mantém a biblioteca de medição que o Validador PCM consome |
| Operação (SRE) | Recebe os alertas de indicador e de prazo |
| Produto Open Finance | Acompanha os indicadores e a relação com as outras participantes |
| Aprovadores | Staff de engenharia (técnico e ADRs); conformidade/jurídico (regulatório e LGPD) ([PA16](../07-gerenciamento/perguntas.md#pa16)) |

## Escopo inicial
- **Desempenho das transmissoras**: disponibilidade, tempo de resposta, erros e limites (429, 423, 529) de cada transmissora e endpoint, pela regra oficial do monitoramento, com zoom até a chamada. Nas APIs de Dados, o tempo de resposta que vale para a PCM oficial é o que a receptora reporta; o Validador PCM calcula a parte da instituição antes ([RN48](../01-requisitos/regras-de-negocio.md#rn48)). É o que o Validador MQD deixa para o Validador PCM (erros, limites e timeout)
- **Ingestão** da medição CLIENT (o SERVER está adiado; biblioteca de medição) e do lote e da resposta do fornecedor, por um ingestor próprio ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md))
- **Validação de campos** do evento contra o contrato oficial de reporte
- **Validação de prazo**: evento reportado dentro do prazo oficial, e evento que vai estourar o prazo
- **Conciliação** entre medido e reportado: evento faltando, sobrando, duplicado ou com campo diferente
- **Estimativa da contraparte**: o que a outra participante deveria reportar sobre a mesma chamada e onde a divergência é provável
- **Indicadores**: disponibilidade, latência e erro calculados como no ecossistema, com metas internas de aviso
- **Tratamento**: cada ocorrência tem dono, situação e histórico
- Famílias: dados, consentimentos, recursos e token, no papel CLIENT (SERVER adiado)
- Menu PCM no back-office comum da plataforma

## Fora de escopo (a definir)
- **Enviar** reportes à PCM oficial. O Validador PCM só valida e avisa; o envio continua com o fornecedor de Open Finance ([PR03](premissas.md#pr03)).
- **Ler** da PCM oficial os reportes ou relatórios de divergência das outras participantes: segunda versão ([PA02](../07-gerenciamento/perguntas.md#pa02)).
- Pagamentos, Pix e demais famílias fora da primeira versão ([PA05](../07-gerenciamento/perguntas.md#pa05)).
- Taxa de conversão: depois que a medição SERVER estiver estável ([PA24](../07-gerenciamento/perguntas.md#pa24)).
- Qualidade do conteúdo das respostas: é papel do Validador MQD.
- Certificação: o Validador PCM não prova conformidade; ele antecipa o que a PCM oficial vai apontar.

## Premissas e restrições
Ver [Premissas do projeto](premissas.md). As regras oficiais citadas foram lidas nas fontes de [referências](referencias.md), mas a interpretação ainda precisa de revisão humana.
