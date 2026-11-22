# Riscos

| ID | Risco | Efeito | Resposta |
|---|---|---|---|
| R01 | Interpretação errada de uma regra oficial | O PCM aprova o que a PCM oficial descarta, ou alarma à toa | Revisão humana de cada RN; [VAL-46](../01-requisitos/catalogo-de-validacoes.md#val46) mede o acerto em produção |
| R02 | Releases frequentes da PCM oficial (quatro por ano, lista de endpoints quinzenal) | Regras envelhecem | Regras versionadas sem deploy ([RN80](../01-requisitos/regras-de-negocio.md#rn80)) e revisão a cada release |
| R03 | Fontes oficiais contraditórias | Escolha silenciosa errada | [Contradições](../00-visao-geral/referencias.md#contradicoes) viram pergunta; vale a mais restritiva até resposta |
| R04 | Estimativa da contraparte tomada como fato | Discussão errada com outra participante | Toda estimativa marcada como tal ([PR06](../00-visao-geral/premissas.md#pr06)); leitura do status oficial na segunda versão |
| R05 | Fonte SERVER não existe ou não tem os campos | Metade do escopo sem dado | [PA19](perguntas.md#pa19) cedo; spec do SERVER depois da CLIENT |
| R06 | Sistema de reporte não envia cópia do lote nem a resposta | Sem conciliação nem medida de acerto | [PA25](perguntas.md#pa25); sem isso, o PCM fica só com medição e previsão |
| R07 | Produtor descarta medição com buffer cheio | Falso "faltando no reporte" | Recomendação no [contrato de entrada](../01-requisitos/contrato-de-entrada.md); métrica de descarte do produtor |
| R08 | Volume maior que o previsto | Atraso do consumidor e do alerta | Log absorve o pico ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)); teste de carga |
| R09 | Dado pessoal em evento | Exposição indevida | Recusa na ingestão ([RN33](../01-requisitos/regras-de-negocio.md#rn33)) e pseudonimização ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)) |
| R10 | Alertas demais | O time ignora o crítico | Agrupamento, sem repetição e resumo diário ([RN70](../01-requisitos/regras-de-negocio.md#rn70), [RN73](../01-requisitos/regras-de-negocio.md#rn73)) |
| R11 | Contrato de entrada divergente do que o Coletor documentar | Retrabalho nos dois módulos | Alinhamento antes da spec 002 ([contrato](../01-requisitos/contrato-de-entrada.md#pontos-a-alinhar)) |
| R12 | Broker diferente entre os módulos | Duas peças para operar | Mesma decisão do ADR-002 no MQD e no Coletor |
