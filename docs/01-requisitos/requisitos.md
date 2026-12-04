# Requisitos

Documentos relacionados: [Regras de negócio](regras-de-negocio.md) · [Casos de uso](casos-de-uso/README.md) · [Cenários Gherkin](gherkin/) · [Glossário](glossario.md)

## Funcionais
| ID | Descrição | Caso de uso |
|---|---|---|
| <a id="rf01"></a>RF01 | A biblioteca de medição entrega medições, e o importador do fornecedor entrega lotes e respostas, pelo ingestor do Validador PCM | [UC01](casos-de-uso/README.md#uc01) |
| <a id="rf02"></a>RF02 | O Validador PCM valida cada item do lote de reporte com as regras de descarte oficiais | [UC02](casos-de-uso/README.md#uc02) |
| <a id="rf03"></a>RF03 | O Validador PCM valida a matriz de `additionalInfo` por endpoint, método e status | [UC02](casos-de-uso/README.md#uc02) |
| <a id="rf04"></a>RF04 | O Validador PCM avisa sobre eventos medidos que vão estourar o prazo de envio | [UC03](casos-de-uso/README.md#uc03) |
| <a id="rf05"></a>RF05 | O Validador PCM projeta o SLA D+1 e o de 7 dias por endpoint e método | [UC03](casos-de-uso/README.md#uc03) |
| <a id="rf06"></a>RF06 | O Validador PCM concilia medição e reporte de cada papel | [UC04](casos-de-uso/README.md#uc04) |
| <a id="rf07"></a>RF07 | O Validador PCM estima o reporte da contraparte e prevê o status de pareamento | [UC05](casos-de-uso/README.md#uc05) |
| <a id="rf08"></a>RF08 | O Validador PCM compara a própria previsão com a resposta da PCM oficial a cada lote | [UC06](casos-de-uso/README.md#uc06) |
| <a id="rf09"></a>RF09 | O Validador PCM calcula indicadores com meta oficial e meta interna | [UC07](casos-de-uso/README.md#uc07) |
| <a id="rf10"></a>RF10 | Analista trata ocorrências, com histórico | [UC08](casos-de-uso/README.md#uc08) |
| <a id="rf11"></a>RF11 | O Validador PCM envia alertas pelos canais configurados | [UC09](casos-de-uso/README.md#uc09) |
| <a id="rf12"></a>RF12 | Administrador mantém lista de endpoints, matriz de `additionalInfo`, metas e tolerâncias, com versão | [UC10](casos-de-uso/README.md#uc10) |
| <a id="rf13"></a>RF13 | Administrador reprocessa um período com uma versão nova de regra | [UC11](casos-de-uso/README.md#uc11) |
| <a id="rf15"></a>RF15 | O Validador PCM expõe ao BFF do back-office uma API de consulta, painéis, configuração e operação, em OpenAPI 3.1 ([API](../02-arquitetura/api.md)) | [UC07](casos-de-uso/README.md#uc07), [UC08](casos-de-uso/README.md#uc08), [UC10](casos-de-uso/README.md#uc10) a [UC12](casos-de-uso/README.md#uc12) |
| <a id="rf16"></a>RF16 | O Validador PCM calcula a disponibilidade, o tempo de resposta, os erros e os limites de cada transmissora e endpoint pela regra oficial, com zoom até a chamada ([RN48](regras-de-negocio.md#rn48) a [RN59](regras-de-negocio.md#rn59)) | [UC13](casos-de-uso/README.md#uc13) |
| <a id="rf14"></a>RF14 | Analista investiga uma chamada pelo `fapiInteractionId`, vendo medição, reporte, previsão e ocorrências | [UC12](casos-de-uso/README.md#uc12) |

## Não funcionais
| ID | Descrição |
|---|---|
| <a id="rnf01"></a>RNF01 | **Vazão:** a ingestão aceita pelo menos 20.000 eventos por segundo por instância em pico, escalando na horizontal. A meta final depende do volume real ([PA28](../07-gerenciamento/perguntas.md#pa28)). |
| <a id="rnf02"></a>RNF02 | **Latência da ingestão:** p99 de 50 ms no `202`, medido no endpoint, com o log saudável. |
| <a id="rnf03"></a>RNF03 | **Atraso até o alerta:** prazo em risco e quebra de regra de campo em minutos (meta: 2 minutos depois da chegada do evento); pareamento e tendência em até 1 hora ([PA07](../07-gerenciamento/perguntas.md#pa07)). |
| <a id="rnf04"></a>RNF04 | **Durabilidade:** evento com `202` não se perde com a queda de um nó ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)). |
| <a id="rnf05"></a>RNF05 | **Isolamento:** o Validador PCM fora do ar não atrasa nem derruba nenhum produtor ([PR04](../00-visao-geral/premissas.md#pr04)). |
| <a id="rnf06"></a>RNF06 | **Repetibilidade:** os mesmos eventos com a mesma versão de regra dão o mesmo resultado ([PR07](../00-visao-geral/premissas.md#pr07)). |
| <a id="rnf07"></a>RNF07 | **Privacidade:** nenhum documento em claro, nenhum corpo e nenhuma credencial ([PR05](../00-visao-geral/premissas.md#pr05)). |
| <a id="rnf08"></a>RNF08 | **Retenção (pendente do jurídico):** log de ingestão por 30 dias, só metadados; eventos e resultados por item por 90 dias; divergências, ocorrências e indicadores por 13 meses ([PA08](../07-gerenciamento/perguntas.md#pa08)). |
| <a id="rnf09"></a>RNF09 | **Testes:** 100% no domínio e 80% no total, com os cenários Gherkin no CI. |
| <a id="rnf10"></a>RNF10 | **Observabilidade:** logs, métricas e traces em OpenTelemetry, com atraso do consumidor, eventos recusados e idade da janela aberta mais antiga. |
| <a id="rnf11"></a>RNF11 | **Execução local:** o Validador PCM inteiro roda 100% local com docker compose (ingestor, Redpanda, ClickHouse, MongoDB), com eventos e arquivos de exemplo de lote e de resposta; os testes de integração usam Testcontainers ([PR10](../00-visao-geral/premissas.md#pr10)). |
| <a id="rnf13"></a>RNF13 | **Consulta da API:** busca por pseudônimo, `consentId` ou `fapiInteractionId`, numa janela de até 90 dias, em até 1 s no p95, medida com k6 ([ADR-008](../05-adr/ADR-008-api-atras-do-bff.md)). |
| <a id="rnf14"></a>RNF14 | **Acesso à API:** só o BFF, por mTLS interno ou token de serviço ([PA31](../07-gerenciamento/perguntas.md#pa31)); pseudônimo só no corpo de `POST`, nunca em URL nem em log; histórico de toda escrita com usuário, aprovador, proposta e motivo. |
| <a id="rnf12"></a>RNF12 | **Atualização de regra sem deploy:** lista de endpoints, matriz, metas e tolerâncias mudam por cadastro versionado ([RN80](regras-de-negocio.md#rn80)). |
