# Regras de Negócio

> Valem as [premissas](../00-visao-geral/premissas.md), em especial [PR01](../00-visao-geral/premissas.md#pr01): a regra oficial da PCM é o padrão. Todas as regras estão em **rascunho**.

Relacionados: [casos de uso](casos-de-uso/README.md) · [requisitos](requisitos.md) · [catálogo de validações](catalogo-de-validacoes.md) · [contrato de entrada](contrato-de-entrada.md) · [glossário](glossario.md)

**Coluna Origem:** `Oficial` cita a [fonte](../00-visao-geral/referencias.md) da regra; `Produto` é decisão deste projeto e pode ser mudada pela equipe. Neste documento, **PCM oficial** é a plataforma do ecossistema e **PCM** é este módulo.

## <a id="escopo"></a>Escopo e papéis
| ID | Regra | Origem |
|---|---|---|
| <a id="rn01"></a>RN01 | Toda chamada entre participantes tem dois lados. **CLIENT** é quem solicita os dados (a receptora); **SERVER** é quem os devolve (a transmissora). O critério é o tráfego dos dados, não quem iniciou a conexão. | Oficial [F12](../00-visao-geral/referencias.md#f12) |
| <a id="rn02"></a>RN02 | Os dois lados reportam a mesma chamada à PCM oficial, **inclusive quando ela falha** (4xx e 5xx). O reporte é obrigatório para a instituição participante. | Oficial [F04](../00-visao-geral/referencias.md#f04), [F20](../00-visao-geral/referencias.md#f20) §2.4 |
| <a id="rn03"></a>RN03 | O PCM valida os **dois papéis** da instituição: como CLIENT, as chamadas que o Coletor faz; como SERVER, as chamadas que ela recebe ([PA01](../07-gerenciamento/perguntas.md#pa01)). | Produto |
| <a id="rn04"></a>RN04 | Entram na primeira versão os endpoints privados das famílias que o Coletor chama: dados de cliente (fase 2), Consentimentos, Recursos e Segurança (`/token`, `/register`). Ficam [adiados](#adiados) pagamentos, Pix Automático, Open Data, Portabilidade de Crédito, Hybrid Flow, CIBA, estados de pagamento e estoque de consentimentos ([PA05](../07-gerenciamento/perguntas.md#pa05)). | Oficial [F07](../00-visao-geral/referencias.md#f07) + Produto |
| <a id="rn05"></a>RN05 | Um endpoint só é reportável se estiver na **lista de endpoints aceitos** da PCM oficial, que muda a cada quinze dias. O PCM guarda essa lista com versão e data, e a atualiza por um processo revisado, nunca sozinho em produção. | Oficial [F10](../00-visao-geral/referencias.md#f10) + Produto |
| <a id="rn06"></a>RN06 | Versões depreciadas de API continuam reportáveis, exceto a v1 da fase 2. | Oficial [F07](../00-visao-geral/referencias.md#f07) |
| <a id="rn07"></a>RN07 | A PCM oficial trabalha por **organização** (`organisationId` do Diretório), não por marca. Um conglomerado pode reportar por organizações filhas. O PCM agrupa tudo por organização. | Oficial [F07](../00-visao-geral/referencias.md#f07), [F19](../00-visao-geral/referencias.md#f19) |
| <a id="rn08"></a>RN08 | O PCM **não envia** nada à PCM oficial: nem reporte, nem correção ([PR03](../00-visao-geral/premissas.md#pr03)). | Produto |

## <a id="campos"></a>Campos do reporte privado
| ID | Regra | Origem |
|---|---|---|
| <a id="rn10"></a>RN10 | Campos do reporte, com obrigatoriedade por papel: `fapiInteractionId`, `endpoint`, `statusCode`, `httpMethod`, `timestamp`, `processTimespan`, `clientOrgId`, `serverOrgId` e `role` nos dois papéis; `clientSSId`, `endpointUriPrefix` e `additionalInfo` só no CLIENT; `correlationId` opcional. A tabela completa, com tipo e formato, está em [campos obrigatórios](campos-obrigatorios.md#reporte). | Oficial [F09](../00-visao-geral/referencias.md#f09), [F01](../00-visao-geral/referencias.md#f01) |
| <a id="rn11"></a>RN11 | `fapiInteractionId` é um UUID, vem do cabeçalho `x-fapi-interaction-id` e é **o mesmo** nos dois lados. Se o CLIENT não envia, o SERVER gera e devolve, e os dois reportam o valor gerado. O valor zerado (`00000000-0000-0000-0000-000000000000`) é descartado. Deve ser único por chamada; reutilizar compromete a conciliação. | Oficial [F04](../00-visao-geral/referencias.md#f04), [F13](../00-visao-geral/referencias.md#f13) |
| <a id="rn12"></a>RN12 | `endpoint` é o **template** da rota, como `/open-banking/accounts/v2/accounts/{accountId}/balances`, e não o caminho chamado. Precisa estar na lista de [RN05](#rn05). | Oficial [F09](../00-visao-geral/referencias.md#f09), [F10](../00-visao-geral/referencias.md#f10) |
| <a id="rn13"></a>RN13 | `statusCode` vai de 200 a 599. Quando o CLIENT encerra a espera depois de **15 segundos**, reporta **408**. O SERVER que encerra por não receber a requisição completa também reporta 408. | Oficial [F09](../00-visao-geral/referencias.md#f09), [F30](../00-visao-geral/referencias.md#f30) |
| <a id="rn14"></a>RN14 | `httpMethod` é GET, POST, PUT, DELETE ou PATCH. Outros métodos são descartados. | Oficial [F01](../00-visao-geral/referencias.md#f01) |
| <a id="rn15"></a>RN15 | `timestamp` é UTC, ISO 8601 com milissegundos (`AAAA-MM-DDTHH:mm:ss.sssZ`). No CLIENT, é o instante imediatamente antes do primeiro byte enviado; no SERVER, o instante em que a chamada foi recebida ([contradição](../00-visao-geral/referencias.md#contradicoes)). | Oficial [F09](../00-visao-geral/referencias.md#f09), [F01](../00-visao-geral/referencias.md#f01) |
| <a id="rn16"></a>RN16 | `processTimespan` é um número maior que zero, em milissegundos. Desde a release 2026D: no CLIENT, do instante antes da requisição até o último byte da resposta recebido; no SERVER, da chegada ao gateway até o último byte da resposta enviado. O PCM guarda a definição vigente por data, porque eventos antigos seguem a anterior. | Oficial [F09](../00-visao-geral/referencias.md#f09), [F19](../00-visao-geral/referencias.md#f19) |
| <a id="rn17"></a>RN17 | `clientOrgId` e `serverOrgId` são UUIDs de organizações do Diretório. No papel CLIENT, `clientOrgId` é a organização de quem reporta; no SERVER, `serverOrgId` é. `clientSSId` é o software statement do CLIENT e precisa pertencer à combinação de organizações. | Oficial [F09](../00-visao-geral/referencias.md#f09), [F13](../00-visao-geral/referencias.md#f13) |
| <a id="rn18"></a>RN18 | `endpointUriPrefix` (só CLIENT) é `https://{host}/{prefixo antes de /open-banking}`, com até 200 caracteres no padrão `^[- /:_.',0-9a-zA-Z]{0,200}$`. Em `/token` e `/register`, é a URL inteira descoberta no `.well-known`. | Oficial [F09](../00-visao-geral/referencias.md#f09) |
| <a id="rn19"></a>RN19 | `additionalInfo` é obrigatório no CLIENT (`{}` quando não há o que informar). As propriedades exigidas dependem do endpoint, do método e do status, pelas páginas de regras de obrigatoriedade de cada família. Exemplos: `consentId` (URN) nas chamadas com consentimento; `personType` (PF ou PJ); `errorCodes` com o `code` do erro em 4xx e 5xx; `grantType` e `tokenId` em `/token`; `statusSummary` em Recursos com 200. Propriedade fora do contrato é descartada. O PCM mantém essa matriz como dado versionado ([ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)). | Oficial [F01](../00-visao-geral/referencias.md#f01), [F02](../00-visao-geral/referencias.md#f02), [F20](../00-visao-geral/referencias.md#f20) |

## <a id="prazos"></a>Prazos de envio
| ID | Regra | Origem |
|---|---|---|
| <a id="rn20"></a>RN20 | **SLA de envio:** pelo menos **95%** dos reportes de um dia chegam à PCM oficial até as **08:00 do dia seguinte**, e pelo menos **99%** chegam em até **7 dias** da data e hora da chamada. A meta diária pode falhar em até **3 dias por mês**, desde que esses dias atinjam 99% em 7 dias. Falha da própria PCM oficial dispensa a meta diária, não a de 7 dias. | Oficial [F20](../00-visao-geral/referencias.md#f20) §2.4 |
| <a id="rn21"></a>RN21 | O SLA diário é calculado por organização, endpoint e método: `1 − faltantes ÷ (recebidos até 08:00 de D+1 + faltantes)`. Qualquer combinação abaixo de 95% gera notificação. O corte das 08:00 é tratado em GMT até a resposta de [PA21](../07-gerenciamento/perguntas.md#pa21). | Oficial [F22](../00-visao-geral/referencias.md#f22) |
| <a id="rn22"></a>RN22 | Reporte com `timestamp` de mais de **7 dias** é descartado ("Report is too old"). Depois da janela de 7 dias não há reenvio nem revisão. | Oficial [F13](../00-visao-geral/referencias.md#f13), [F04](../00-visao-geral/referencias.md#f04) |
| <a id="rn23"></a>RN23 | O PCM avisa **antes** do corte: um evento medido que não está em nenhum lote enviado vira alerta "vai estourar o prazo" quando faltar menos que a antecedência configurada para as 08:00 de D+1 (padrão: 2 horas) e, de novo, antes do 7º dia (padrão: 24 horas). | Produto |
| <a id="rn24"></a>RN24 | O PCM projeta, durante o dia, o SLA diário de cada endpoint e método pelo que já foi enviado e pelo que falta enviar, e avisa quando a projeção fica abaixo da meta interna ([RN61](#rn61)). | Produto |
| <a id="rn25"></a>RN25 | O PCM conta os dias do mês em que a meta diária falhou e avisa quando a tolerância de [RN20](#rn20) está perto de acabar. | Oficial [F20](../00-visao-geral/referencias.md#f20) + Produto |

## <a id="validacao"></a>Validação do reporte
| ID | Regra | Origem |
|---|---|---|
| <a id="rn30"></a>RN30 | O PCM valida cada item do lote de reporte **antes do envio** com as mesmas regras de descarte da PCM oficial: campo ausente, tipo errado, valor fora do enum, endpoint fora da lista, propriedade adicional, UUID inválido ou zerado, `processTimespan` não positivo, `statusCode` fora de 200 a 599, `timestamp` inválido ou com mais de 7 dias, organização fora do Diretório e organização que não confere com o papel. Cada motivo é uma validação do [catálogo](catalogo-de-validacoes.md). | Oficial [F13](../00-visao-geral/referencias.md#f13), [F14](../00-visao-geral/referencias.md#f14) |
| <a id="rn31"></a>RN31 | O PCM também valida as **regras de qualidade** que não descartam mas geram notificação, como as condicionais de `additionalInfo` por papel, endpoint, método e status. Exemplo: CLIENT, `POST /token`, status fora de 4xx e 5xx, `grantType` `AUTHORIZATION_CODE` ou `REFRESH_TOKEN` exige `consentId` ou `enrollmentId`. A conformidade do `additionalInfo` é exigida pela norma para todo reporte não descartado. | Oficial [F25](../00-visao-geral/referencias.md#f25), [F20](../00-visao-geral/referencias.md#f20) |
| <a id="rn32"></a>RN32 | Um lote tem no máximo **5.000** itens e é sempre um array JSON. O PCM avisa sobre lote acima do limite, que a PCM oficial recusaria inteiro (413). | Oficial [F01](../00-visao-geral/referencias.md#f01) |
| <a id="rn33"></a>RN33 | Nenhum evento entra com documento de cliente em claro: o PCM recusa na ingestão o evento que traga CPF ou CNPJ fora do formato de pseudônimo ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)). Corpos de requisição e resposta não são aceitos. | Produto |
| <a id="rn34"></a>RN34 | Quando o sistema de reporte informa a **resposta da PCM oficial** a um lote (200, ou 207 com `ACCEPTED` e `DISCARDED` por item, na mesma ordem do envio), o PCM compara com a própria previsão. Item que o PCM aceitou e a PCM oficial descartou é **defeito de regra do PCM** e gera ocorrência própria ([PR02](../00-visao-geral/premissas.md#pr02)). A resposta 400 também é tratada como descarte ([PA22](../07-gerenciamento/perguntas.md#pa22)). | Oficial [F01](../00-visao-geral/referencias.md#f01) + Produto |
| <a id="rn35"></a>RN35 | Reporte descartado não é alterado: é corrigido e enviado de novo como item novo, dentro da janela de 7 dias. O PCM acompanha se o item corrigido foi reenviado. | Oficial [F01](../00-visao-geral/referencias.md#f01) |

## <a id="conciliacao"></a>Conciliação entre medido e reportado
| ID | Regra | Origem |
|---|---|---|
| <a id="rn36"></a>RN36 | Para cada papel, o PCM concilia o que foi **medido** (telemetria do Coletor ou do gateway) com o que foi **reportado** (lote de reporte), pela chave `fapiInteractionId` + `role` ([PA03](../07-gerenciamento/perguntas.md#pa03)). | Produto |
| <a id="rn37"></a>RN37 | Resultados da conciliação: **coerente**; **faltando no reporte** (medido e não reportado); **sem medição** (reportado e não medido); **duplicado** (mesma chave em mais de um item enviado); **campo diferente** (o reporte diz uma coisa e a medição outra). | Produto |
| <a id="rn38"></a>RN38 | "Campo diferente" compara `endpoint`, `httpMethod`, `statusCode`, `clientOrgId` e `serverOrgId` por igualdade, e `timestamp` e `processTimespan` por tolerância configurável (padrão: 1 segundo e 10%). Os cinco primeiros são os que a PCM oficial compara entre os dois lados ([RN41](#rn41)); um erro neles vira divergência com a contraparte. | Oficial [F05](../00-visao-geral/referencias.md#f05) + Produto |
| <a id="rn39"></a>RN39 | Chamada que a medição mostra como enviada mas sem resposta (falha de rede ou timeout) precisa estar no reporte do CLIENT ([RN02](#rn02)): com 408 se a espera passou de 15 s, ou com o status que houver. Chamada que nunca saiu da instituição (recusada pelo próprio cliente HTTP antes do envio) não é reportável. | Oficial [F04](../00-visao-geral/referencias.md#f04), [F09](../00-visao-geral/referencias.md#f09) + Produto |

## <a id="pareamento"></a>Pareamento e contraparte
| ID | Regra | Origem |
|---|---|---|
| <a id="rn40"></a>RN40 | A PCM oficial pareia os dois lados de uma chamada pelo `fapiInteractionId`. O PCM usa a mesma chave, junto com o papel e a contraparte, e fecha o resultado por janela com marca d'água ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)). | Oficial [F05](../00-visao-geral/referencias.md#f05) + Produto |
| <a id="rn41"></a>RN41 | Com par, a PCM oficial compara `clientOrgId`, `serverOrgId`, `statusCode`, `httpMethod` e `endpoint`: iguais dão **PAIRED**; diferentes, **PAIRED_INCONSISTENT**. Sem par, **UNPAIRED**. Reporte sem possibilidade de par (como o timeout em que o identificador seria gerado pelo SERVER) termina **SINGLE**. | Oficial [F05](../00-visao-geral/referencias.md#f05), [F11](../00-visao-geral/referencias.md#f11) |
| <a id="rn42"></a>RN42 | A instituição só vê o próprio lado. Na primeira versão, o PCM **estima** o reporte da contraparte a partir da própria medição da mesma chamada e prevê o status de pareamento que a PCM oficial vai dar ([PA02](../07-gerenciamento/perguntas.md#pa02)). A previsão é sempre marcada como estimativa ([PR06](../00-visao-geral/premissas.md#pr06)). | Produto |
| <a id="rn43"></a>RN43 | **Riscos de divergência previstos** (cada um é uma validação do [catálogo](catalogo-de-validacoes.md#pareamento)): (a) CLIENT reporta 408 por timeout e a contraparte provavelmente reporta o status que conseguiu enviar; (b) CLIENT reporta 408 com `processTimespan` abaixo de 15.000 ms; (c) chamada sem resposta que talvez não tenha chegado à contraparte, que vai aparecer como faltante dela; (d) `fapiInteractionId` reutilizado em nova tentativa; (e) `fapiInteractionId` gerado pelo SERVER e não recebido pelo CLIENT; (f) template de `endpoint` ou versão que a medição resolveu diferente da rota que a contraparte publica; (g) organização da contraparte diferente da que o Diretório atribui ao endereço chamado; (h) status alterado por um intermediário da instituição (proxy, gateway, WAF) que a contraparte não viu. | Oficial [F05](../00-visao-geral/referencias.md#f05), [F22](../00-visao-geral/referencias.md#f22) + Produto |
| <a id="rn44"></a>RN44 | No SLA de 99% em 7 dias, um PAIRED_INCONSISTENT com papel CLIENT, status 408 e `processTimespan` de pelo menos 15.000 ms conta como enviado. O PCM aplica a mesma exceção nas projeções. | Oficial [F22](../00-visao-geral/referencias.md#f22) |
| <a id="rn45"></a>RN45 | **Faltante** é a organização contra a qual outra reportou e que não enviou o seu lado. O percentual de pareamento de uma organização é `1 − faltantes ÷ reportes enviados contra ela`, com mínimo de **95%** desde 01/07/2025. No papel SERVER, o PCM estima o próprio percentual: chamadas recebidas e medidas pelo gateway que não estão no lote de reporte. | Oficial [F08](../00-visao-geral/referencias.md#f08) + Produto |
| <a id="rn46"></a>RN46 | Pela norma, os UNPAIRED não podem passar de 5% das chamadas de cada API (meta de 95%), e UNPAIRED mais PAIRED_INCONSISTENT não podem passar de 1% (meta de 99%). | Oficial [F20](../00-visao-geral/referencias.md#f20) |
| <a id="rn47"></a>RN47 | Na segunda versão, o PCM **lê** o status oficial dos reportes em que a instituição é parte (`GET /report-api/v1/private/report/{fapiInteractionId}`, por amostragem e com consistência eventual) e compara com a própria previsão. Divergência entre previsão e status oficial é defeito de regra do PCM ([PR02](../00-visao-geral/premissas.md#pr02)). | Oficial [F01](../00-visao-geral/referencias.md#f01) + Produto |

## <a id="indicadores"></a>Indicadores
| ID | Regra | Origem |
|---|---|---|
| <a id="rn60"></a>RN60 | O PCM calcula, por dia, organização, endpoint e método: SLA de envio D+1 e de 7 dias ([RN20](#rn20)), percentual de pareamento estimado ([RN45](#rn45)), taxa de descarte prevista e real ([RN30](#rn30), [RN34](#rn34)), percentual de conformidade do `additionalInfo` ([RN31](#rn31)), volume de chamadas, percentual de sucesso, erros por status e volume de 529. Esses números são publicados pelo ecossistema de forma nominal. | Oficial [F20](../00-visao-geral/referencias.md#f20) §2.1, §4.1 + Produto |
| <a id="rn61"></a>RN61 | Cada indicador tem **meta oficial** e **meta interna**. A meta interna é igual ou mais rígida que a oficial ([PR01](../00-visao-geral/premissas.md#pr01)) e é o limite de aviso (amarelo); a oficial é o limite crítico (vermelho). Ex.: SLA D+1 com meta interna de 98% e oficial de 95%. | Produto |
| <a id="rn62"></a>RN62 | No papel SERVER, o PCM calcula também o tempo de resposta (p95 diário por classe de frequência), contra o SLA oficial de 1.500 ms (alta e média-alta), 2.000 ms (média) e 4.000 ms (baixa). A disponibilidade segue o método do Manual de APIs, ainda não lido ([PA23](../07-gerenciamento/perguntas.md#pa23)). | Oficial [F30](../00-visao-geral/referencias.md#f30) |
| <a id="rn63"></a>RN63 | A **taxa de conversão** (consentimentos com token gerado ÷ consentimentos criados) é um indicador regulatório do papel SERVER. O PCM só a calcula quando a fonte SERVER trouxer os dois eventos ([PA24](../07-gerenciamento/perguntas.md#pa24)). | Oficial [F20](../00-visao-geral/referencias.md#f20) §2.6.2 |
| <a id="rn64"></a>RN64 | Todo indicador mostra se está **provisório** (janela aberta) ou **fechado** ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md)). | Produto |

## <a id="ocorrencias"></a>Ocorrências, alertas e tratamento
| ID | Regra | Origem |
|---|---|---|
| <a id="rn70"></a>RN70 | Toda falha de validação, conciliação, pareamento ou indicador vira uma **ocorrência**, com a validação e a versão que a geraram, a evidência (até 5 `fapiInteractionId` de exemplo, como nos tickets oficiais), a contagem e a janela. Ocorrências iguais na mesma janela se agrupam: uma ocorrência por validação, organização, endpoint, método e dia, com a contagem. | Oficial [F08](../00-visao-geral/referencias.md#f08) + Produto |
| <a id="rn71"></a>RN71 | Severidade: **crítica** quando a previsão é de descumprir uma meta oficial ou de descarte pela PCM oficial; **alta** quando passa da meta interna; **média** para divergência prevista com contraparte; **baixa** para o resto. | Produto |
| <a id="rn72"></a>RN72 | Estados da ocorrência: `ABERTA` → `EM_TRATAMENTO` → `RESOLVIDA` ou `ACEITA` (risco aceito, com justificativa) ou `FALSO_POSITIVO`. O sistema encerra sozinho como `RESOLVIDA_POR_DADO_ATRASADO` ou `SUPERADA_POR_NOVA_VERSAO` ([ADR-003](../05-adr/ADR-003-pareamento-por-janela-e-marca-dagua.md), [ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)). Ocorrência que volta a acontecer depois de resolvida reabre. Toda mudança fica no histórico com autor, data e motivo. | Produto |
| <a id="rn73"></a>RN73 | Ocorrência crítica gera alerta imediato no canal configurado; as demais aparecem no painel e num resumo diário ([PA09](../07-gerenciamento/perguntas.md#pa09)). Um mesmo alerta não se repete enquanto a ocorrência estiver aberta. | Produto |
| <a id="rn74"></a>RN74 | Uma ocorrência que envolve a contraparte mostra os dois lados: o que a instituição mediu e reportou e o que se estima que a contraparte reporte, com a regra oficial e a evidência ([PR06](../00-visao-geral/premissas.md#pr06)). | Produto |

## <a id="administracao"></a>Administração
| ID | Regra | Origem |
|---|---|---|
| <a id="rn80"></a>RN80 | São cadastros versionados, com histórico de autor, data, antes e depois: a lista de endpoints aceitos ([RN05](#rn05)), a matriz de `additionalInfo` ([RN19](#rn19)), as validações do catálogo, as metas internas ([RN61](#rn61)), as tolerâncias ([RN38](#rn38)), a margem da marca d'água e os canais de alerta. | Produto |
| <a id="rn81"></a>RN81 | O participante é identificado pelo `organisationId`, com nome e papel vindos de um cadastro de participantes atualizado a partir do Diretório. Telas e exemplos nunca usam nome de participante fora desse cadastro. | Produto |
| <a id="rn82"></a>RN82 | Reprocessar um período com uma versão nova de regra exige período e motivo e fica no histórico ([ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)). | Produto |

## <a id="adiados"></a>Adiados
Fora desta versão. Voltam como novos casos de uso, quando fizerem falta.

- **Leitura da PCM oficial** ([RN47](#rn47)) e acompanhamento dos tickets oficiais.
- **Pagamentos, Pix Automático e estados de pagamento**, com os prazos próprios de D+1 ([F23](../00-visao-geral/referencias.md#f23)).
- **Estoque diário de consentimentos** (`/consents/stock`), com a regra de PF e PJ únicos.
- **Open Data, Portabilidade de Crédito, Hybrid Flow e CIBA.**
- **Comparação de tempos entre os dois lados:** a "inconsistência lógica" (por exemplo, `timestamp` do SERVER anterior ao do CLIENT) aparece na documentação oficial só como conceito, fora dos cinco campos da conciliação ([F06](../00-visao-geral/referencias.md#f06)).

## Perguntas em aberto
Estão em [perguntas](../07-gerenciamento/perguntas.md).
