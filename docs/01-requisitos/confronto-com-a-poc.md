# Confronto com a POC

**Não há POC de PCM.** O repositório OpenToken (commit `d3fe839`) tem uma POC de **telemetria** das chamadas externas, com Coletor, MQD e uma transmissora simulada, mas nada sobre o reporte à PCM oficial. Este documento registra o que foi reaproveitado dessa telemetria e o que é novo no Validador PCM. A comparação foi feita pela leitura do código e da documentação, sem executar a POC.

**Resumo:** onde a POC diverge da regra oficial, vale a oficial ([divergências](#divergencias)). A POC já mede quase tudo de que o Validador PCM precisa do lado CLIENT: identificador da chamada, endpoint por template, método, status, duração, consentimento e cliente pseudonimizado, com um caminho de ingestão em lote para o ClickHouse que nunca atrasa a chamada. Faltam o papel SERVER, o formato oficial do reporte, as organizações, a distinção entre tipos de falha, o lote de reporte e tudo o que é conciliação, prazo e pareamento.

| Situação | O que significa |
|---|---|
| ♻️ Reaproveitado | A ideia ou o desenho da POC entra no Validador PCM |
| ⚠️ Adaptado | Entra, com mudança |
| 🆕 Novo | Não existe na POC |
| 🚫 Não entra | A POC faz, e o Validador PCM não deve fazer |

## Medição da chamada (`OpenFinance.Telemetry.Ingestion`)
| Tema | POC | PCM | Situação |
|---|---|---|---|
| Ponto de medição | `TelemetryHandler`, um `DelegatingHandler` no cliente HTTP de quem chama | A biblioteca de medição do Coletor mede do mesmo jeito, também como middleware no lado SERVER, e envia ao ingestor do Validador PCM ([contrato](contrato-de-entrada.md)) | ♻️ |
| Identificador da chamada | `trace_id` = `x-fapi-interaction-id`, gerado se faltar | `fapiInteractionId`, chave da conciliação e do pareamento | ♻️ |
| Valor devolvido pela transmissora | Lido só para o MQD (`ReceivedInteractionId`) | `receivedFapiInteractionId`, para [VAL-53](catalogo-de-validacoes.md#val53) e [VAL-54](catalogo-de-validacoes.md#val54) | ⚠️ |
| Endpoint por template | Casado com o cadastro (`FullRoute`); fora do cadastro, caminho normalizado | Template conferido contra a lista de endpoints aceitos da PCM oficial ([RN05](regras-de-negocio.md#rn05)) | ⚠️ A lista oficial não é o cadastro do Coletor |
| Instante | `event_time` = `DateTime.UtcNow` antes do envio | `timestamp` do CLIENT: antes do primeiro byte ([RN15](regras-de-negocio.md#rn15)) | ♻️ |
| Duração | `duration_ms`, com o corpo bufferizado | `processTimespan` até o último byte (2026D) ([RN16](regras-de-negocio.md#rn16)) | ♻️ O buffer já mede até o último byte |
| Status sem resposta | `status_code = 0` e `outcome = error` | `outcome` separa timeout, falha de conexão e cancelamento; timeout de 15 s é `statusCode` 408 já na medição; sem status, o campo fica vazio, nunca 0 ([RN13](regras-de-negocio.md#rn13)) | ⚠️ |
| Desfecho | `outcome` com 429, 423 e 529 separados | Mantido para indicadores; o reporte usa o `statusCode` | ♻️ |
| Tentativas | Repetição de página sem contador no evento | `attempt` no evento ([VAL-53](catalogo-de-validacoes.md#val53)) | 🆕 |
| Status de intermediário | Duração do proxy (`x-proxy-duration-ms`) | `statusOrigin` ([VAL-57](catalogo-de-validacoes.md#val57)) | ⚠️ |
| Organizações | `institution` = host ou nome da transmissora | `clientOrgId`, `clientSSId` e `serverOrgId` do Diretório | 🆕 |
| Cliente | `client_id` = HMAC-SHA256 do documento normalizado (`ClientIdHasher`) | Igual ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)) | ♻️ |
| Corpos e `curl` | Gravados, com amostragem de sucesso | Não entram no Validador PCM ([RN33](regras-de-negocio.md#rn33)) | 🚫 |
| Coleta desligada | `skipped`: a chamada não é enviada | Não é reportável: não saiu da instituição ([RN39](regras-de-negocio.md#rn39)) | ♻️ |

## Caminho de ingestão
| Tema | POC | PCM | Situação |
|---|---|---|---|
| Buffer no produtor | `TelemetryChannel` limitado, que descarta e conta quando cheio | A biblioteca mantém o buffer; o Validador PCM recomenda **não** descartar medição, porque evento perdido vira falso "faltando" | ⚠️ |
| Escrita em lote | `ClickHouseBatchWriter`, lotes de 20 mil ou 2 s, insert síncrono (o `async_insert` triplicou a latência) | Consumidor em lote do log, com a mesma lição sobre `async_insert` ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)) | ♻️ |
| Ligação produtor → banco | O produtor escreve direto no ClickHouse | Ingestor próprio do Validador PCM e Kafka entre os dois; o banco não é exposto ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)) | ⚠️ |
| Monitor da ingestão | `IngestionMonitor` e `IngestionMetrics` (enfileirados e descartados) | Mesmas métricas, mais atraso do consumidor ([RNF10](requisitos.md#rnf10)) | ♻️ |

## Modelo no ClickHouse
| Tema | POC | PCM | Situação |
|---|---|---|---|
| Tabela crua | `of_telemetry.calls`, partição por dia, TTL de 30 dias | `eventos_medicao` e `eventos_reporte`, com TTL de [RNF08](requisitos.md#rnf08) | ⚠️ |
| Agregado por minuto | `calls_1m` com p95 | Agregados por janela de uma hora e por dia, alinhados ao SLA oficial | ⚠️ |
| Índices de busca | Bloom filter em `trace_id`, `client_id` e `consent_id` | Igual em `fapi_interaction_id` | ♻️ |

## <a id="divergencias"></a>Onde a POC diverge da regra oficial
Em toda divergência vale a documentação oficial ([ordem das fontes](../00-visao-geral/referencias.md#ordem-das-fontes)). A POC não foi feita para reportar à PCM oficial, então estas divergências não são defeitos dela; são pontos em que o Validador PCM não pode copiá-la.

| Tema | POC | Regra oficial | Situação | Regra |
|---|---|---|---|---|
| Chamada sem resposta | `status_code = 0` | `statusCode` de 200 a 599; timeout de 15 s reportado como 408 | ❌ Diverge | [RN13](regras-de-negocio.md#rn13) |
| Nome e formato dos campos | `trace_id`, `institution`, `duration_ms`, `event_time`, `http_method` | `fapiInteractionId`, `clientOrgId`/`serverOrgId`, `processTimespan`, `timestamp`, `httpMethod` | ❌ Diverge; o Validador PCM usa os nomes oficiais | [RN10](regras-de-negocio.md#rn10) |
| Identificação da contraparte | Host ou nome da transmissora | `organisationId` do Diretório, por organização e não por marca | ❌ Diverge | [RN07](regras-de-negocio.md#rn07), [RN17](regras-de-negocio.md#rn17) |
| Lista de endpoints | Cadastro interno de rotas e versões | Lista de endpoints aceitos pela PCM oficial, atualizada a cada quinze dias | ❌ Diverge | [RN05](regras-de-negocio.md#rn05) |
| URL fora do cadastro | Gravada com o caminho normalizado e marcada como desconhecida | Endpoint fora da lista é descartado | ❌ Diverge | [VAL-05](catalogo-de-validacoes.md#val05) |
| Momento da duração | Do envio até o fim do download do corpo | Igual para o CLIENT desde 2026D: até o último byte recebido | ✅ Conforme | [RN16](regras-de-negocio.md#rn16) |
| Papel SERVER | Não existe | Os dois lados reportam | ➖ Ausente | [RN02](regras-de-negocio.md#rn02) |
| Valor zerado do identificador | Gera um UUID se faltar; não trata o zerado | Zerado é descartado | ⚠️ Parcial | [RN11](regras-de-negocio.md#rn11) |
| Perda de evento | Descarta com o buffer cheio | Todo reporte precisa chegar em 7 dias (99%) | ❌ Diverge | [RN20](regras-de-negocio.md#rn20) |

## O que é novo no Validador PCM
- Formato oficial do reporte e as regras de descarte ([catálogo](catalogo-de-validacoes.md#campo)).
- Matriz de `additionalInfo` e regras de qualidade.
- Papel SERVER e a segunda fonte de medição.
- Lote de reporte e resposta da PCM oficial.
- Conciliação, prazos D+1 e de 7 dias, e projeção do SLA.
- Estimativa da contraparte e previsão de pareamento.
- Janela com marca d'água e dado atrasado ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)).
- Ocorrências com tratamento e regras versionadas com reprocessamento.

## O que a telemetria faz e o Validador PCM não deve fazer
- Guardar corpos e `curl`: é papel do Validador MQD e da investigação do Coletor, não do Validador PCM.
- Descartar medição em silêncio com o buffer cheio: no Validador PCM, isso vira falso "faltando".
- Usar o cadastro interno de endpoints como verdade: no Validador PCM, a verdade é a lista oficial.
