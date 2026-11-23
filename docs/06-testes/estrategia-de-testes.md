# Estratégia de Testes

- **Meta:** 100% no domínio e 80% no total ([RNF09](../01-requisitos/requisitos.md#rnf09)). O CI quebra abaixo disso.
- **Testes primeiro:** o teste nasce falhando antes do código.

| Camada | Ferramenta | O que prova |
|---|---|---|
| Domínio | xUnit | Cada validação do [catálogo](../01-requisitos/catalogo-de-validacoes.md) sozinha, conciliação, estimativa, máquina de estados da ocorrência |
| Janelas | xUnit com relógio fixo | Marca d'água, fechamento, reabertura por dado atrasado, versão da janela |
| Prazos | xUnit com relógio fixo | Corte das 08:00, sétimo dia, tolerância do mês, projeção do SLA |
| Integração | Testcontainers (ClickHouse, MongoDB e Redpanda) | Ingestor até o ClickHouse, desduplicação, offset só depois do insert, consultas de par, histórico na mesma transação |
| Contrato oficial | Validação contra o OpenAPI oficial da PCM fixado por versão | Todo item que o Validador PCM prevê `ACCEPTED` valida no schema oficial; todo exemplo de descarte da documentação oficial é previsto `DISCARDED` |
| Contrato de entrada | Testes de contrato com a biblioteca de medição | A biblioteca produz o que o [contrato de entrada](../01-requisitos/contrato-de-entrada.md) diz, depois de alinhado |
| Importador do fornecedor | Arquivos de exemplo de lote e de resposta | O importador transforma cada forma de acesso (API, export, webhook) nos mesmos eventos `reporte.*`; o Validador PCM nunca fala com a PCM oficial nem com o fornecedor em teste ([PA12](../07-gerenciamento/perguntas.md#pa12)) |
| Aceitação | Reqnroll com os `.feature` ([ADR-007](../05-adr/ADR-007-gherkin-reqnroll.md)) | Regras em linguagem de negócio |
| Reprocessamento | Teste de propriedade | O mesmo conjunto de eventos com a mesma versão dá o mesmo resultado em qualquer ordem de chegada ([PR07](../00-visao-geral/premissas.md#pr07)) |
| Carga | k6 contra o ingestor | [RNF01](../01-requisitos/requisitos.md#rnf01) e [RNF02](../01-requisitos/requisitos.md#rnf02), com o consumidor parado e ligado |
| Ponta a ponta | Simulador + biblioteca de medição + Validador PCM no docker compose | Um banco simulado lento (timeout) produz a previsão de [VAL-50](../01-requisitos/catalogo-de-validacoes.md#val50) |

## Regras específicas
- **Local:** tudo roda com docker compose na máquina do desenvolvedor ([RNF11](../01-requisitos/requisitos.md#rnf11)); sem PCM oficial simulada.
- **Tempo:** relógio injetado; nenhum teste espera horas ou dias de verdade.
- **Ordem:** os testes de janela embaralham a ordem de chegada dos eventos.
- **Dados:** só participantes fictícios ([PR08](../00-visao-geral/premissas.md#pr08)) e documentos já em hash, com a chave HMAC falsa e fixa do ambiente local; nenhum dado de produção em teste.
- **Acerto contra a PCM oficial:** em produção, a taxa de [VAL-46](../01-requisitos/catalogo-de-validacoes.md#val46) é o teste contínuo do Validador PCM. Uma alta depois de uma release oficial é o sinal para atualizar a matriz.
- **Releases oficiais:** a cada release da PCM oficial (ciclos A a D), a lista de endpoints, a matriz e os exemplos de descarte são revistos antes da vigência ([F28](../00-visao-geral/referencias.md#f28)).
