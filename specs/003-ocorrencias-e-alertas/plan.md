# Implementation Plan: Ocorrências e alertas

**Date**: 2026-12-04 · **Spec**: [spec.md](spec.md)

## Summary
O domínio ganha `Ocorrencias/`: a chave, a agregação das falhas, a máquina de estados, a severidade e o nível. O worker avalia as falhas de desempenho a cada minuto (`AvaliacaoDasOcorrencias`), grava no MongoDB e chama o notificador por webhook. A API expõe P-06.

## Constitution Check
| Princípio | Como | Situação |
|---|---|---|
| I, II | RN70 a RN73; a chave e a severidade ficaram nas clarificações | OK |
| III | O alerta vai só a destinos internos configurados; nada vai à PCM oficial | OK |
| V | A ocorrência guarda só `fapiInteractionId`, nunca hash ou documento | OK |
| VII | Relógio injetado; a avaliação é repetível (mesmas falhas, mesmas ocorrências) | OK |
| VIII | Cenários do `.feature` no Reqnroll; domínio com 100% | OK |
| XI | MongoDB que já existe; webhook simples, sem dependência nova | OK |

## Estrutura
```text
src/Pcm.Dominio/Ocorrencias/         Ocorrencia, Falha, EstadoDaOcorrencia, Severidade, Nivel, Transicoes, Agregador
src/Pcm.Servico/Ocorrencias/         RepositorioDeOcorrencias (Mongo e memória), FalhasDoDesempenho, AvaliacaoDasOcorrencias, Notificador, RotasDasOcorrencias
tests/...                            domínio, rotas, aceitação (alertas-e-tratamento.feature) e integração com MongoDB
```

## Decisões
- **ETag**: `"v{versao}"`, a versão inteira da ocorrência, que sobe a cada mudança.
- **Evidência**: VAL-65, as 5 mais lentas do dia; VAL-67, as 5 falhas (erro) mais recentes; VAL-66 e VAL-68 são agregadas, sem evidência.
- **Contrato**: `Ocorrencia` ganha `apiVersion`, `descricao`, `primeiroDia`, `dias` (dia e contagem) e `alertas` (quando e destinos).
