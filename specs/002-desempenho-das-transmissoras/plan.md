# Implementation Plan: Desempenho das transmissoras

**Branch**: `main` | **Date**: 2026-12-04 | **Spec**: [spec.md](spec.md)

## Summary

O worker recalcula `desempenho_dia` a partir de `eventos_medicao FINAL`, nos dias tocados ([research R1, R4](research.md)). Ele grava uma linha por endpoint e uma linha por transmissora em cada dia.

As regras ficam em `Pcm.Dominio/Desempenho` ([R2](research.md#r2-uma-regra-um-lugar)):
- a classificação do status;
- a disponibilidade;
- a posição do P95;
- o SLA;
- a situação do dia e do mês;
- as VAL.

A API P-11 lê `desempenho_dia` e monta as visões de mês, endpoint e dia. As horas, os erros, as evidências e a investigação da chamada leem `eventos_medicao` direto, num recorte pequeno: um dia ou uma janela de uma transmissora.

## Technical Context

- **Stack:** a mesma da spec 001, sem dependência nova.
- **Storage:** nova tabela ClickHouse `desempenho_dia` (`ReplacingMergeTree(calculado_em)`).
- **Testing:**
  - Reqnroll com os cenários de `desempenho-das-transmissoras.feature`, no domínio;
  - unidade para as rotas, com a leitura em memória;
  - integração com o ClickHouse, que confere o SQL contra o domínio.
- **Performance Goals:**
  - SC-002: até 2 min até o número aparecer;
  - SC-003: a lista do mês em até 1 s no local.

## Constitution Check

| Princípio | Como | Situação |
|---|---|---|
| I. Docs | FR citam RN48 a RN59, VAL-65 a VAL-68 e UI10 a UI14. A mudança no modelo de dados (sem `desempenho_minuto`) vai para `docs/04-dados` | OK |
| II. Regra oficial | A fórmula segue RN51 a RN54. A confirmação fica na PA23, registrada nas Assumptions. O erro de conexão contado como erro é regra interna mais rígida (PR01) | OK |
| III. Não envia | Só leitura e cálculo | OK |
| IV. Produtor | O ingestor não muda | OK |
| V. Dado pessoal | Evidência e investigação não trazem hash inteiro (só o prefixo) | OK |
| VI. Etiqueta | `base: "medicao-da-instituicao"` e a contagem em toda resposta (FR-018) | OK |
| VII. Repetível | O recálculo vem do `FINAL`; o relógio é injetado para "provisório" e "ainda acontecendo" | OK |
| VIII. Testes | `.feature` no Reqnroll, domínio com 100% de cobertura | OK |
| IX. Local | Roda no compose da spec 001 | OK |
| X. Anonimato | Exemplos com Banco Alfa | OK |
| XI. Simplicidade | Sem MV e sem tabela por minuto ([R1](research.md#r1-sem-a-tabela-por-minuto-alimentada-por-mv)) | OK |

## Project Structure

```text
src/Pcm.Dominio/Desempenho/
  Classificacao.cs      # ClasseDaChamada, regra do status (R7) e recorte (RN48)
  Percentil.cs          # posição do P95 (R3) e P95 de uma lista
  Sla.cs                # SLA por classe de frequência
  Disponibilidade.cs    # minuto, dia e longa
  Situacao.cs           # dia, mês, em risco, validações
  Agregacao.cs          # ContagemDoMinuto → DiaDeDesempenho; Endpoint/Transmissora do mês
src/Pcm.Servico/Desempenho/
  Migracao (em Armazenamento/Migracoes.cs)  # desempenho_dia
  CalculoDoDesempenho.cs   # BackgroundService do worker (R4)
  LeituraDoDesempenho.cs   # ClickHouse: dias do mês, horas, erros, evidências, chamada
  RotasDoDesempenho.cs     # P-11 e GET /chamadas/{fapiInteractionId}
tests/Pcm.Testes.Aceitacao/Passos/DesempenhoPassos.cs
tests/Pcm.Testes.Unidade/Desempenho/*.cs
tests/Pcm.Testes.Integracao/DesempenhoTests.cs
```

## Complexity Tracking

Nenhuma violação. O desvio do modelo de dados (o modelo era proposta) fica registrado na research R1 e corrigido em `docs/04-dados/modelo-de-dados.md`.
