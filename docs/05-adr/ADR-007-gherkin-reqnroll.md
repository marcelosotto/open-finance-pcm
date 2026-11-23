# ADR-007: Cenários Gherkin executados com Reqnroll

**Status:** Proposto
**Data:** 2026-11-22

## Contexto
As regras do Validador PCM são de negócio e de conformidade, e precisam ser lidas por quem não programa. O Simulador já executa os `.feature` de `docs/` com Reqnroll.

## Decisão
Os arquivos de [`docs/01-requisitos/gherkin/`](../01-requisitos/gherkin/) são os testes de aceitação, executados com Reqnroll no CI, sem cópia em outra pasta. Cada cenário cita as regras (RN) que prova.

## Consequências
Mudar uma regra exige mudar o cenário no mesmo PR. Cenário sem passo implementado quebra o CI.
