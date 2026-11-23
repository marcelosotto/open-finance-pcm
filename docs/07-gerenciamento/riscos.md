# Riscos

| ID | Risco | Efeito | Resposta |
|---|---|---|---|
| R01 | Interpretação errada de uma regra oficial | O Validador PCM aprova o que a PCM oficial descarta, ou alarma à toa | Revisão humana de cada RN; [VAL-46](../01-requisitos/catalogo-de-validacoes.md#val46) mede o acerto em produção |
| R02 | Releases frequentes da PCM oficial (quatro por ano, lista de endpoints quinzenal) | Regras envelhecem | Regras versionadas sem deploy ([RN80](../01-requisitos/regras-de-negocio.md#rn80)) e revisão a cada release |
| R03 | Fontes oficiais contraditórias | Escolha silenciosa errada | [Contradições](../00-visao-geral/referencias.md#contradicoes) viram pergunta; vale a mais restritiva até resposta |
| R04 | Estimativa da contraparte tomada como fato | Discussão errada com outra participante | Toda estimativa marcada como tal ([PR06](../00-visao-geral/premissas.md#pr06)); leitura do status oficial na segunda versão |
| R05 | Biblioteca SERVER não instalada em todas as APIs que respondem | Parte do escopo SERVER sem dado | A mesma biblioteca nos dois papéis ([PA19](perguntas.md#pa19)); cobertura por API no painel; spec do SERVER depois da CLIENT |
| R06 | Fornecedor de Open Finance não dá acesso ao lote e à resposta, ou só depois do envio | Sem conciliação antes do corte, ou sem conciliação nenhuma | Pedir API, export ou webhook ([PA25](perguntas.md#pa25)); o importador isola a forma de acesso; sem acesso prévio, conferir em D+1 |
| R07 | Biblioteca descarta medição com buffer cheio | Falso "faltando no reporte", que pode virar acusação injusta ao fornecedor | Recomendação no [contrato de entrada](../01-requisitos/contrato-de-entrada.md); métrica de descarte da biblioteca |
| R08 | Volume maior que o previsto (ainda desconhecido, [PA28](perguntas.md#pa28)) | Atraso do consumidor e do alerta | Log absorve o pico ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)); teste de carga com k6 |
| R09 | Dado pessoal em evento | Exposição indevida | Recusa na ingestão ([RN33](../01-requisitos/regras-de-negocio.md#rn33)) e pseudonimização ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)) |
| R10 | Alertas demais | O time ignora o crítico | Agrupamento, sem repetição e três níveis, com incidente só no vermelho ([RN70](../01-requisitos/regras-de-negocio.md#rn70), [RN73](../01-requisitos/regras-de-negocio.md#rn73)) |
| R11 | Contrato de entrada divergente do que a biblioteca do Coletor documentar | Retrabalho nos dois módulos | Nomes oficiais nos três módulos; alinhamento campo a campo antes da spec 002 ([contrato](../01-requisitos/contrato-de-entrada.md#pontos-a-alinhar)) |
| R12 | Cluster Kafka compartilhado: um módulo afeta outro (pico, retenção, acesso) | Atraso ou leitura indevida entre módulos | Tópicos separados por módulo, com ACL e retenção próprias ([PA18](perguntas.md#pa18)); atraso do consumidor monitorado por tópico |
| R15 | Fornecedor do ClickHouse gerenciado (BYOC) tem acesso de operação | Exposição de dados ou bloqueio regulatório | Dados, discos e rede na conta da instituição e operação só pelo plano de controle; revisão do jurídico junto da [PA08](perguntas.md#pa08) |
| R16 | Ambiente de produção e serviços de apoio ainda indefinidos | Atraso no primeiro deploy | O desenvolvimento roda 100% local ([RNF11](../01-requisitos/requisitos.md#rnf11)); definir com o time de infra ([PA29](perguntas.md#pa29), [PA30](perguntas.md#pa30)) |
| R13 | Fornecedor não reporta o lado SERVER | Instituição faltante em todo o tráfego SERVER | Confirmar com o fornecedor ([PA25](perguntas.md#pa25)); o percentual SERVER estimado ([RN45](../01-requisitos/regras-de-negocio.md#rn45)) mostra o tamanho |
| R14 | Definição de `processTimespan` diferente entre a biblioteca e a regra oficial | Campo diferente na conciliação e indicador de tempo errado | Decidido: definição oficial por data e `timeToFirstByte` à parte ([PA27](perguntas.md#pa27)); o Coletor alinha o contrato dele |
