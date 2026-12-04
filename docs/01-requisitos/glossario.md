# Glossário

Relacionados: [regras de negócio](regras-de-negocio.md) · [modelo de domínio](../03-design/classes/modelo-de-dominio.md)

| Termo | Definição |
|---|---|
| **PCM oficial** | Plataforma de Coleta de Métricas do Open Finance Brasil, no perímetro central do ecossistema. Recebe os reportes das participantes e calcula métricas e indicadores. |
| **Validador PCM** | Este sistema (`pcm` no código). Valida antes o que vai ser reportado à PCM oficial, audita o fornecedor de Open Finance e prevê o que a PCM oficial vai apontar. |
| **MQD oficial / Validador MQD** | O Motor de Qualidade de Dados do Open Finance e o módulo da plataforma que valida a qualidade antes dele. |
| **Fornecedor de Open Finance** | Empresa que opera o proxy das chamadas da instituição e envia os reportes à PCM oficial em nome dela. |
| **Biblioteca de medição** | Parte do Coletor que mede cada chamada fora do caminho dela e a envia ao Validador PCM: hoje no gateway da instituição (`source` = `trafego`) e na coleta ativa (`source` = `coleta`), só no papel CLIENT. A medição nas APIs que respondem (SERVER) está adiada. |
| **Importador do fornecedor** | Parte do Validador PCM que traz o lote e a resposta oficial na forma que o fornecedor oferecer e os publica no ingestor. |
| **Auditoria independente do fornecedor** | Conferência do que o fornecedor reporta contra a medição da própria instituição ([PR09](../00-visao-geral/premissas.md#pr09)). |
| **Instituição** | A dona da plataforma, também chamada de "Instituição A" nos exemplos. |
| **Participante** | Instituição do ecossistema, identificada pelo `organisationId` do Diretório. |
| **Contraparte** | O outro lado de uma chamada: a transmissora quando a instituição é CLIENT, a receptora quando ela é SERVER. |
| **CLIENT** | Papel de quem solicita os dados (receptora). |
| **SERVER** | Papel de quem devolve os dados (transmissora). |
| **Reporte** | Item enviado à PCM oficial descrevendo uma chamada, num dos papéis. |
| **Lote de reporte** | Array de até 5.000 reportes enviado de uma vez. |
| **Medição** | Registro de uma chamada feito pela biblioteca de medição, com `role` CLIENT (SERVER adiado), no evento `chamada.capturada`. |
| **Transmissora** | Participante que devolve os dados; no papel CLIENT, é a contraparte (`serverOrgId`). |
| **Disponibilidade pontual, diária e longa** | Fração de chamadas válidas com sucesso num minuto; a média dos minutos de um dia; a média móvel dos dias em 90 dias ([RN51](regras-de-negocio.md#rn51), [RN52](regras-de-negocio.md#rn52)). |
| **P95** | Tempo de resposta abaixo do qual ficam 95% das chamadas do dia ([RN53](regras-de-negocio.md#rn53)). |
| **Conforme, dentro da tolerância, não conforme** | Situação de um dia de um endpoint pelo P95 contra o SLA (até o SLA, até 20% acima, acima disso); no mês, só conforme ou não conforme ([RN54](regras-de-negocio.md#rn54)). |
| **Limites** | Respostas 429 (chamadas por minuto), 423 (limite operacional do mês) e 529 (transmissora sobrecarregada), contadas à parte e fora da disponibilidade e do tempo de resposta ([RN55](regras-de-negocio.md#rn55)). |
| **Conciliação** | Comparação entre a medição e o reporte do mesmo lado. |
| **Pareamento** | Comparação entre os reportes dos dois lados da mesma chamada, pela PCM oficial. |
| **PAIRED / PAIRED_INCONSISTENT / UNPAIRED / SINGLE** | Status de pareamento da PCM oficial: par coerente, par com campo diferente, sem par, sem possibilidade de par. |
| **ACCEPTED / DISCARDED** | Resultado da validação de formato da PCM oficial por item. |
| **Faltante** | Organização contra a qual outra reportou e que não enviou o seu lado. |
| **Estimativa da contraparte** | Previsão do que a contraparte vai reportar, feita a partir da medição da instituição. |
| **Janela** | Intervalo de uma hora pela hora do evento, unidade de fechamento do pareamento e dos indicadores. |
| **Marca d'água** | Instante a partir do qual uma janela fecha: fim da janela mais prazo oficial mais margem. |
| **Provisório / fechado** | Situação de um resultado antes e depois da marca d'água. |
| **Validação** | Regra executável com identificador e versão (`VAL-xx@n`). |
| **Ocorrência** | Resultado de uma validação que falhou, agrupado por janela, com evidência e tratamento. |
| **Meta oficial / meta interna** | Limite da norma (vermelho) e margem configurável antes dele (amarelo), nunca mais frouxa. |
| **Níveis de alerta** | Informativo (só painel), amarelo (painel e chat do time) e vermelho (também incidente e, com impacto regulatório, conformidade). |
| **SLA D+1** | Meta de 95% dos reportes de um dia recebidos até as 08:00 do dia seguinte. |
| **SLA de 7 dias** | Meta de 99% dos reportes recebidos em até 7 dias da chamada. |
| **`fapiInteractionId`** | Identificador único da chamada, do cabeçalho `x-fapi-interaction-id`; chave do pareamento. |
| **`processTimespan`** | Duração da chamada reportada, em ms; a definição muda por papel e por release ([PA27](../07-gerenciamento/perguntas.md#pa27)). |
| **Lista de endpoints aceitos** | Enum de templates de rota que a PCM oficial aceita, atualizado a cada quinze dias. |
| **Matriz de `additionalInfo`** | Propriedades exigidas em `additionalInfo` por endpoint, método e status. |
| **BFF do back-office** | Back-end único do portal interno, na frente da API de cada módulo; autoriza por perfil (atendimento e engenharia) e conduz a aprovação das mudanças. |
| **`ETag` / `If-Match`** | Versão de um item devolvida na leitura e exigida na escrita, para que a mudança aprovada valha sobre o valor que foi aprovado. |
| **`source`** | Origem do evento da biblioteca: `trafego`, `coleta` ou `carga` ([RN09](regras-de-negocio.md#rn09)). |
| **Ingestor** | Porta HTTP própria do Validador PCM pela qual os produtores entregam eventos; cada módulo tem o seu. |
