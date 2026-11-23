# ADR-006: Monólito modular com ingestão separada

**Status:** Proposto
**Data:** 2026-11-22

## Contexto
O Validador PCM tem um caminho quente, a ingestão, e um caminho de análise, com validação, pareamento, indicadores e tratamento. O Simulador adotou monólito modular, e isso funciona bem para um time pequeno.

## Decisão
- **Ingestor** é um processo próprio, sem estado, escalado sozinho pelo volume, e só do Validador PCM ([ADR-002](ADR-002-ingestao-por-endpoint-e-log-duravel.md)).
- O **importador do fornecedor** é um módulo do worker: lê o lote e a resposta na forma que o fornecedor oferecer e publica no ingestor, como qualquer produtor.
- **Validação, pareamento, indicadores, tratamento e administração** ficam num monólito modular, com módulos que não se referenciam e conversam por portas ([C3](../02-arquitetura/c4/C3-componentes.md)).
- Os trabalhos periódicos (fechamento de janela, indicadores, reprocessamento) rodam num **worker** que usa os mesmos módulos.

## Alternativas consideradas
- **Microsserviços por validação:** mais peças para um time pequeno, sem ganho de escala além da ingestão.
- **Tudo num processo:** o pico de ingestão disputaria recursos com as consultas pesadas.

## Consequências
Quatro executáveis (ingestor, consumidor, API e worker) a partir de uma solução. Separar um módulo depois é possível, porque as fronteiras já são portas.
