# Catálogo de validações

Cada validação é uma regra executável com identificador e versão (`VAL-xx@n`). Toda ocorrência cita a validação e a versão que a gerou ([ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)). Este catálogo é a versão 1 de todas.

Relacionados: [regras de negócio](regras-de-negocio.md) · [campos obrigatórios](campos-obrigatorios.md) · [cenários Gherkin](gherkin/)

**Colunas:** *Sobre* diz o que a validação lê: `R` é o lote de reporte, `M` é a medição (telemetria), `R×M` é a conciliação e `Est` é a estimativa da contraparte. *Efeito oficial* é o que a PCM oficial faria: **descarte**, **notificação** (ticket) ou **nenhum** (só risco).

## <a id="campo"></a>Campos (descarte oficial)
Espelham as regras de descarte da PCM oficial. A mensagem segue o formato oficial `<tipo>: <detalhe>`, para o engenheiro reconhecer a mesma falha nos dois lugares ([F14](../00-visao-geral/referencias.md#f14)).

| ID | Validação | Sobre | Efeito oficial | Regra |
|---|---|---|---|---|
| <a id="val01"></a>VAL-01 | Campo obrigatório ausente, por papel | R | Descarte | [RN10](regras-de-negocio.md#rn10) |
| <a id="val02"></a>VAL-02 | Tipo de campo errado | R | Descarte | [RN10](regras-de-negocio.md#rn10) |
| <a id="val03"></a>VAL-03 | Propriedade não prevista no contrato, inclusive em `additionalInfo` | R | Descarte | [RN19](regras-de-negocio.md#rn19) |
| <a id="val04"></a>VAL-04 | `fapiInteractionId` ausente, fora do formato UUID ou zerado | R | Descarte | [RN11](regras-de-negocio.md#rn11) |
| <a id="val05"></a>VAL-05 | `endpoint` vazio ou fora da lista de endpoints aceitos vigente | R | Descarte | [RN05](regras-de-negocio.md#rn05), [RN12](regras-de-negocio.md#rn12) |
| <a id="val06"></a>VAL-06 | `endpoint` com caminho real em vez do template (identificador no lugar de `{accountId}`) | R | Descarte (fora da lista) | [RN12](regras-de-negocio.md#rn12) |
| <a id="val07"></a>VAL-07 | `statusCode` fora de 200 a 599 | R | Descarte | [RN13](regras-de-negocio.md#rn13) |
| <a id="val08"></a>VAL-08 | `httpMethod` fora de GET, POST, PUT, DELETE e PATCH | R | Descarte | [RN14](regras-de-negocio.md#rn14) |
| <a id="val09"></a>VAL-09 | `timestamp` fora do formato UTC com milissegundos | R | Descarte | [RN15](regras-de-negocio.md#rn15) |
| <a id="val10"></a>VAL-10 | `timestamp` com mais de 7 dias na hora prevista do envio | R | Descarte | [RN22](regras-de-negocio.md#rn22) |
| <a id="val11"></a>VAL-11 | `processTimespan` ausente, não numérico ou menor ou igual a zero | R | Descarte | [RN16](regras-de-negocio.md#rn16) |
| <a id="val12"></a>VAL-12 | `clientOrgId` ou `serverOrgId` fora do Diretório | R | Descarte | [RN17](regras-de-negocio.md#rn17) |
| <a id="val13"></a>VAL-13 | Organização de quem reporta diferente do campo do papel (`clientOrgId` no CLIENT, `serverOrgId` no SERVER) | R | Descarte | [RN17](regras-de-negocio.md#rn17) |
| <a id="val14"></a>VAL-14 | `clientSSId` ausente no CLIENT, fora do formato ou fora da combinação de organizações | R | Descarte | [RN17](regras-de-negocio.md#rn17) |
| <a id="val15"></a>VAL-15 | `endpointUriPrefix` ausente no CLIENT, acima de 200 caracteres ou fora do padrão | R | Descarte | [RN18](regras-de-negocio.md#rn18) |
| <a id="val16"></a>VAL-16 | `additionalInfo` ausente no CLIENT | R | Descarte | [RN19](regras-de-negocio.md#rn19) |
| <a id="val17"></a>VAL-17 | `correlationId` acima de 100 caracteres | R | Descarte | [RN10](regras-de-negocio.md#rn10) |
| <a id="val18"></a>VAL-18 | `role` fora de CLIENT e SERVER | R | Descarte | [RN10](regras-de-negocio.md#rn10) |
| <a id="val19"></a>VAL-19 | Lote acima de 5.000 itens ou fora do formato de array | R | Recusa do lote inteiro | [RN32](regras-de-negocio.md#rn32) |

## <a id="qualidade"></a>Qualidade do `additionalInfo` (notificação oficial)
| ID | Validação | Sobre | Efeito oficial | Regra |
|---|---|---|---|---|
| <a id="val20"></a>VAL-20 | Propriedade de `additionalInfo` exigida para o endpoint, método e status, pela matriz vigente, está ausente | R | Notificação | [RN19](regras-de-negocio.md#rn19), [RN31](regras-de-negocio.md#rn31) |
| <a id="val21"></a>VAL-21 | `consentId` fora do formato URN | R | Notificação | [RN19](regras-de-negocio.md#rn19) |
| <a id="val22"></a>VAL-22 | `errorCodes` ausente em 4xx ou 5xx, ou diferente do `code` medido no corpo do erro | R×M | Notificação | [RN19](regras-de-negocio.md#rn19) |
| <a id="val23"></a>VAL-23 | Regras condicionais de Segurança: `POST /token` do CLIENT, status fora de 4xx e 5xx, `grantType` de código ou renovação, sem `consentId` nem `enrollmentId` | R | Notificação | [RN31](regras-de-negocio.md#rn31) |

## <a id="prazo"></a>Prazo de envio
| ID | Validação | Sobre | Efeito oficial | Regra |
|---|---|---|---|---|
| <a id="val30"></a>VAL-30 | Evento medido ainda sem envio, a menos da antecedência configurada das 08:00 de D+1 | M×R | Pesa no SLA D+1 | [RN23](regras-de-negocio.md#rn23) |
| <a id="val31"></a>VAL-31 | Evento medido ainda sem envio, a menos da antecedência configurada do 7º dia | M×R | Pesa no SLA de 7 dias e vira descarte | [RN22](regras-de-negocio.md#rn22), [RN23](regras-de-negocio.md#rn23) |
| <a id="val32"></a>VAL-32 | Projeção do SLA D+1 de um endpoint e método abaixo da meta interna ou oficial | M×R | Notificação se abaixo de 95% | [RN21](regras-de-negocio.md#rn21), [RN24](regras-de-negocio.md#rn24) |
| <a id="val33"></a>VAL-33 | Dias do mês com meta diária perdida perto do limite tolerado | M×R | Desconformidade | [RN25](regras-de-negocio.md#rn25) |
| <a id="val34"></a>VAL-34 | Item descartado sem reenvio corrigido | R | Pesa nos SLAs | [RN35](regras-de-negocio.md#rn35) |

## <a id="conciliacao"></a>Conciliação entre medido e reportado
| ID | Validação | Sobre | Efeito oficial | Regra |
|---|---|---|---|---|
| <a id="val40"></a>VAL-40 | Faltando no reporte: medido e não reportado depois do fechamento da janela | R×M | Faltante (SLA e pareamento) | [RN37](regras-de-negocio.md#rn37) |
| <a id="val41"></a>VAL-41 | Sem medição: reportado sem chamada medida correspondente | R×M | Pode virar UNPAIRED na contraparte | [RN37](regras-de-negocio.md#rn37) |
| <a id="val42"></a>VAL-42 | Duplicado: mesma chave `fapiInteractionId` + `role` em mais de um item enviado | R | Indefinido na fonte oficial | [RN37](regras-de-negocio.md#rn37) |
| <a id="val43"></a>VAL-43 | Campo de comparação oficial diferente da medição (`endpoint`, `httpMethod`, `statusCode`, organizações) | R×M | PAIRED_INCONSISTENT provável | [RN38](regras-de-negocio.md#rn38) |
| <a id="val44"></a>VAL-44 | `timestamp` ou `processTimespan` fora da tolerância em relação à medição | R×M | Nenhum hoje; risco de indicador errado | [RN38](regras-de-negocio.md#rn38) |
| <a id="val45"></a>VAL-45 | Chamada sem resposta medida e não reportada, ou reportada sem 408 depois de 15 s de espera | R×M | Faltante ou inconsistência | [RN39](regras-de-negocio.md#rn39) |
| <a id="val46"></a>VAL-46 | Item aceito pelo Validador PCM e descartado pela PCM oficial | R | — (defeito do Validador PCM) | [RN34](regras-de-negocio.md#rn34) |

## <a id="pareamento"></a>Estimativa da contraparte
Todas são estimativas ([RN42](regras-de-negocio.md#rn42)); o resultado diz o status que a PCM oficial provavelmente vai dar.

| ID | Validação | Sobre | Previsão | Regra |
|---|---|---|---|---|
| <a id="val50"></a>VAL-50 | CLIENT reportou 408 por timeout | Est | PAIRED_INCONSISTENT, tolerado no SLA de 7 dias se `processTimespan` ≥ 15.000 ms | [RN43](regras-de-negocio.md#rn43)(a), [RN44](regras-de-negocio.md#rn44) |
| <a id="val51"></a>VAL-51 | CLIENT reportou 408 com `processTimespan` abaixo de 15.000 ms | Est | PAIRED_INCONSISTENT não tolerado | [RN43](regras-de-negocio.md#rn43)(b) |
| <a id="val52"></a>VAL-52 | Falha de conexão sem resposta: a contraparte pode não ter recebido | Est | UNPAIRED do lado da instituição; contraparte faltante | [RN43](regras-de-negocio.md#rn43)(c) |
| <a id="val53"></a>VAL-53 | `fapiInteractionId` repetido entre tentativas ou chamadas diferentes | M | PAIRED_INCONSISTENT ou par errado | [RN43](regras-de-negocio.md#rn43)(d) |
| <a id="val54"></a>VAL-54 | SERVER gerou o `fapiInteractionId` porque o CLIENT não enviou | M | UNPAIRED se o CLIENT não reportar o valor gerado | [RN43](regras-de-negocio.md#rn43)(e) |
| <a id="val55"></a>VAL-55 | Template ou versão de `endpoint` diferente do publicado pela contraparte | Est | PAIRED_INCONSISTENT | [RN43](regras-de-negocio.md#rn43)(f) |
| <a id="val56"></a>VAL-56 | Organização da contraparte diferente da do Diretório para o endereço chamado | Est | PAIRED_INCONSISTENT | [RN43](regras-de-negocio.md#rn43)(g) |
| <a id="val57"></a>VAL-57 | Status produzido por intermediário da instituição (proxy, gateway, WAF), sem o cabeçalho de resposta da contraparte | M | PAIRED_INCONSISTENT ou UNPAIRED | [RN43](regras-de-negocio.md#rn43)(h) |
| <a id="val58"></a>VAL-58 | No papel SERVER, chamada medida pela biblioteca SERVER e fora do lote do fornecedor | R×M | Instituição faltante | [RN45](regras-de-negocio.md#rn45) |

## <a id="indicadores"></a>Indicadores
| ID | Validação | Regra |
|---|---|---|
| <a id="val60"></a>VAL-60 | Indicador abaixo da meta interna (amarelo) | [RN61](regras-de-negocio.md#rn61) |
| <a id="val61"></a>VAL-61 | Indicador abaixo da meta oficial (vermelho) | [RN61](regras-de-negocio.md#rn61) |
| <a id="val62"></a>VAL-62 | Percentual de pareamento estimado abaixo de 95% | [RN45](regras-de-negocio.md#rn45), [RN46](regras-de-negocio.md#rn46) |
| <a id="val63"></a>VAL-63 | UNPAIRED previstos acima de 5% ou UNPAIRED + PAIRED_INCONSISTENT acima de 1% das chamadas de uma API | [RN46](regras-de-negocio.md#rn46) |
| <a id="val64"></a>VAL-64 | p95 diário do papel SERVER acima do SLA da classe | [RN62](regras-de-negocio.md#rn62) |
| <a id="val65"></a>VAL-65 | Dia não conforme no tempo de resposta de uma transmissora: P95 acima do SLA × 1,2 | [RN53](regras-de-negocio.md#rn53), [RN54](regras-de-negocio.md#rn54) |
| <a id="val66"></a>VAL-66 | Mês em risco no tempo de resposta: os dias dentro da tolerância já passam de 10% dos dias com chamadas | [RN54](regras-de-negocio.md#rn54) |
| <a id="val67"></a>VAL-67 | Disponibilidade diária de uma transmissora abaixo de 95% | [RN51](regras-de-negocio.md#rn51), [RN52](regras-de-negocio.md#rn52) |
| <a id="val68"></a>VAL-68 | Disponibilidade longa (90 dias) de uma transmissora abaixo de 99,5% | [RN52](regras-de-negocio.md#rn52) |
| <a id="val69"></a>VAL-69 | Limites recebidos (429, 423 ou 529) de uma transmissora acima da meta interna no dia | [RN55](regras-de-negocio.md#rn55) |
