# Glossário

Relacionados: [regras de negócio](regras-de-negocio.md) · [modelo de domínio](../03-design/classes/modelo-de-dominio.md)

| Termo | Definição |
|---|---|
| **PCM oficial** | Plataforma de Coleta de Métricas do Open Finance Brasil, no perímetro central do ecossistema. Recebe os reportes das participantes e calcula métricas e indicadores. |
| **PCM (módulo)** | Este sistema. Valida antes o que vai ser reportado à PCM oficial e prevê o que ela vai apontar. |
| **Instituição** | A dona da plataforma, também chamada de "Instituição A" nos exemplos. |
| **Participante** | Instituição do ecossistema, identificada pelo `organisationId` do Diretório. |
| **Contraparte** | O outro lado de uma chamada: a transmissora quando a instituição é CLIENT, a receptora quando ela é SERVER. |
| **CLIENT** | Papel de quem solicita os dados (receptora). |
| **SERVER** | Papel de quem devolve os dados (transmissora). |
| **Reporte** | Item enviado à PCM oficial descrevendo uma chamada, num dos papéis. |
| **Lote de reporte** | Array de até 5.000 reportes enviado de uma vez. |
| **Medição** | Registro de uma chamada feito por quem chamou ou recebeu: a telemetria do Coletor (CLIENT) ou do gateway (SERVER). |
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
| **Meta oficial / meta interna** | Limite da norma (vermelho) e limite de aviso da instituição, igual ou mais rígido (amarelo). |
| **SLA D+1** | Meta de 95% dos reportes de um dia recebidos até as 08:00 do dia seguinte. |
| **SLA de 7 dias** | Meta de 99% dos reportes recebidos em até 7 dias da chamada. |
| **`fapiInteractionId`** | Identificador único da chamada, do cabeçalho `x-fapi-interaction-id`; chave do pareamento. |
| **`processTimespan`** | Duração da chamada reportada, em ms; a definição muda por papel e por release. |
| **Lista de endpoints aceitos** | Enum de templates de rota que a PCM oficial aceita, atualizado a cada quinze dias. |
| **Matriz de `additionalInfo`** | Propriedades exigidas em `additionalInfo` por endpoint, método e status. |
| **Endpoint de ingestão** | Porta HTTP do PCM pela qual os produtores entregam eventos. |
