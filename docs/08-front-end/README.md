# Guia de front-end

O Validador PCM não tem front-end próprio: as telas são um **menu PCM** no back-office comum da plataforma ([PA10](../07-gerenciamento/perguntas.md#pa10)). A tecnologia, a arquitetura e os testes de tela seguem o guia de front-end desse back-office, que ainda está sendo definido junto com o MQD e o Coletor. Quando ele existir, este guia passa a apontar para ele e a guardar só o que é próprio do Validador PCM.

## Telas do menu PCM
O comportamento de cada tela está em [interface.md](../01-requisitos/interface.md).

| Tela | Para que serve | Comportamento |
|---|---|---|
| Visão geral | Indicadores do dia com meta interna e oficial | [UI01](../01-requisitos/interface.md#ui01) |
| Prazo de hoje | O que falta enviar antes do corte | [UI02](../01-requisitos/interface.md#ui02) |
| Ocorrências | Tratar o que o Validador PCM achou | [UI03](../01-requisitos/interface.md#ui03), [UI04](../01-requisitos/interface.md#ui04) |
| Investigar chamada | Tudo sobre um `fapiInteractionId` | [UI05](../01-requisitos/interface.md#ui05) |
| Contrapartes | Divergências por participante | [UI06](../01-requisitos/interface.md#ui06) |
| Regras | Cadastros versionados | [UI07](../01-requisitos/interface.md#ui07) |
| Reprocessar | Aplicar uma versão nova ao passado | [UI08](../01-requisitos/interface.md#ui08) |

## O que é próprio do Validador PCM
- Todo número estimado leva a etiqueta "estimativa" e todo resultado de janela aberta, "provisório" ([UI09](../01-requisitos/interface.md#ui09)).
- O documento do cliente aparece só como prefixo do hash.
- As cores seguem as metas: verde dentro da meta interna, amarelo entre a interna e a oficial, vermelho abaixo da oficial.
