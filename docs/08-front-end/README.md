# Guia de front-end

O Validador PCM não tem front-end próprio: as telas são um **menu PCM** no back-office comum da plataforma ([PA10](../07-gerenciamento/perguntas.md#pa10)). Tecnologia, arquitetura e testes de tela são os do repositório do portal (React, rota no hash `#Txx?…`, gráficos em SVG próprio, portões em `tools/portoes-no-docker.sh`) e do BFF do back-office (contrato `openapi/bff.yaml`, catálogo de telas, perfis atendimento e engenharia). Este guia guarda só o que é próprio do Validador PCM.

## Telas do menu PCM
O comportamento de cada tela está em [interface.md](../01-requisitos/interface.md).

| Tela | Para que serve | Comportamento |
|---|---|---|
| T27 Desempenho das transmissoras | Conformidade de cada transmissora com a regra oficial, com zoom até a chamada | [UI10](../01-requisitos/interface.md#ui10) a [UI14](../01-requisitos/interface.md#ui14) |
| T20 Visão geral | Indicadores do dia com meta interna e oficial | [UI01](../01-requisitos/interface.md#ui01) |
| T21 Prazo de hoje | O que falta enviar antes do corte | [UI02](../01-requisitos/interface.md#ui02) |
| T22 Ocorrências | Tratar o que o Validador PCM achou | [UI03](../01-requisitos/interface.md#ui03), [UI04](../01-requisitos/interface.md#ui04) |
| T23 Investigar chamada | Tudo sobre um `fapiInteractionId` | [UI05](../01-requisitos/interface.md#ui05) |
| T24 Contrapartes | Divergências por participante | [UI06](../01-requisitos/interface.md#ui06) |
| T25 Regras e metas | Cadastros versionados | [UI07](../01-requisitos/interface.md#ui07) |
| T26 Reprocessar | Aplicar uma versão nova ao passado | [UI08](../01-requisitos/interface.md#ui08) |

## O que é próprio do Validador PCM
- Todo número estimado leva a etiqueta "estimativa" e todo resultado de janela aberta, "provisório" ([UI09](../01-requisitos/interface.md#ui09)).
- O documento do cliente aparece só como prefixo do hash.
- No desempenho (T27), a cor é a situação oficial: verde conforme, amarelo dentro da tolerância, vermelho não conforme, cinza sem chamada ([RN54](../01-requisitos/regras-de-negocio.md#rn54)). Nos indicadores de reporte (T20), a cor segue as metas: verde dentro da meta interna, amarelo entre a interna e a oficial, vermelho abaixo da oficial.
- Os números do desempenho levam a etiqueta "pela medição da instituição" ([RN49](../01-requisitos/regras-de-negocio.md#rn49)).
- Os códigos T20 a T27 são os do catálogo de telas do BFF do back-office.
