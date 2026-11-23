# Registro de Campos Obrigatórios

## <a id="reporte"></a>Reporte privado à PCM oficial
Fonte: [F09](../00-visao-geral/referencias.md#f09) e [F01](../00-visao-geral/referencias.md#f01), lidas em 22/11/2026. Mudanças de release entram por versão da matriz ([RN80](regras-de-negocio.md#rn80)).

| Campo | Tipo e formato | CLIENT | SERVER | Observação |
|---|---|---|---|---|
| `fapiInteractionId` | UUID, 36 caracteres | Obrigatório | Obrigatório | Zerado é descartado ([RN11](regras-de-negocio.md#rn11)) |
| `endpoint` | Texto, da lista de endpoints aceitos | Obrigatório | Obrigatório | Template, não o caminho ([RN12](regras-de-negocio.md#rn12)) |
| `statusCode` | Inteiro, 200 a 599 | Obrigatório | Obrigatório | 408 em timeout de 15 s ([RN13](regras-de-negocio.md#rn13)) |
| `httpMethod` | GET, POST, PUT, DELETE, PATCH | Obrigatório | Obrigatório | |
| `timestamp` | Data e hora UTC com milissegundos, até 28 caracteres | Obrigatório | Obrigatório | Momento muda por papel ([RN15](regras-de-negocio.md#rn15)) |
| `processTimespan` | Número maior que zero (ms) | Obrigatório | Obrigatório | Definição de 2026D ([RN16](regras-de-negocio.md#rn16)) |
| `clientOrgId` | UUID | Obrigatório | Obrigatório | Igual à de quem reporta no CLIENT |
| `serverOrgId` | UUID | Obrigatório | Obrigatório | Igual à de quem reporta no SERVER |
| `clientSSId` | UUID | Obrigatório | — | Software statement |
| `endpointUriPrefix` | Texto, até 200 caracteres | Obrigatório | — | Padrão de [RN18](regras-de-negocio.md#rn18) |
| `role` | CLIENT ou SERVER | Obrigatório | Obrigatório | |
| `additionalInfo` | Objeto | Obrigatório (`{}` se vazio) | Por regra da família | Matriz por endpoint ([RN19](regras-de-negocio.md#rn19)) |
| `correlationId` | Texto, até 100 caracteres | Opcional | Não usado | Liga chamadas da mesma jornada |

## Cadastros do Validador PCM
Nos cadastros, tudo tem valor padrão. Um campo só é obrigatório quando não existe padrão que faça sentido.

| Cadastro | Campo | Por que é obrigatório |
|---|---|---|
| Meta interna | Indicador e valor | Sem isso, não há limite de aviso. |
| Validação | Identificador, versão e efeito oficial | Toda ocorrência cita a validação ([ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)). |
| Tratamento de ocorrência | Motivo, ao aceitar o risco ou marcar falso positivo | O histórico precisa explicar a decisão. |
| Reprocessamento | Período e motivo | [RN82](regras-de-negocio.md#rn82). |
| Canal de alerta | Destino e severidade mínima | Sem isso, o alerta não sai. |
