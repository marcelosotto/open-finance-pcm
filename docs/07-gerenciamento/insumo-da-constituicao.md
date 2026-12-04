# Insumo da constituição

Texto para usar no `/speckit-constitution`, depois de aprovar as premissas e as ADRs. A constituição (`.specify/memory/constitution.md`) só é gerada depois dessa aprovação, como no Simulador.

1. **A documentação em `docs/` é a fonte da verdade.** Toda spec, plano e tarefa cita os IDs de origem (RN, VAL, UC, RF, RNF, UI, ADR, PR). Código não cria regra.
2. **Regra oficial por padrão.** Campos, prazos e fórmulas seguem a PCM oficial; meta interna só pode ser mais rígida ([PR01](../00-visao-geral/premissas.md#pr01)). A ordem de conflito é a das [fontes](../00-visao-geral/referencias.md#ordem-das-fontes).
3. **Antecipa, não substitui, não envia.** O Validador PCM calcula antes o que a PCM oficial vai apontar (o desempenho de cada transmissora e a conformidade do reporte), sempre marcado como medição da instituição ou estimativa; nunca envia nem corrige reporte e nunca fala com a PCM oficial; audita o fornecedor de Open Finance contra a medição própria ([PR09](../00-visao-geral/premissas.md#pr09)); vale a PCM oficial quando houver diferença ([PR02](../00-visao-geral/premissas.md#pr02), [PR03](../00-visao-geral/premissas.md#pr03)).
4. **Nunca atrasa o produtor.** Ingestor próprio com `202` depois do log; o broker nunca é exposto ([PR04](../00-visao-geral/premissas.md#pr04)).
5. **Sem dado pessoal em claro.** Nenhum documento, corpo ou credencial ([PR05](../00-visao-geral/premissas.md#pr05)).
6. **Estimativa é estimativa.** Toda previsão sobre a contraparte é marcada ([PR06](../00-visao-geral/premissas.md#pr06)).
7. **Repetível e versionado.** Relógio injetado; toda ocorrência cita validação e versão; reprocessar não apaga histórico ([PR07](../00-visao-geral/premissas.md#pr07)).
8. **Anonimato.** Documentação, exemplos e testes usam só "a instituição", "Instituição A" e nomes fictícios ([PR08](../00-visao-geral/premissas.md#pr08)).
9. **Testes primeiro (inegociável).** Gherkin aprovado antes da implementação, 100% no domínio e 80% no total.
10. **Roda local.** Tudo sobe com docker compose; testes de integração com Testcontainers; sem PCM oficial simulada ([PR10](../00-visao-geral/premissas.md#pr10)).
11. **Simplicidade.** Nenhuma dependência nova sem necessidade demonstrada; trocar item da stack exige ADR.

**Portões de CI:** formatação, análise estática, testes, cobertura, validação contra o OpenAPI oficial fixado e varredura de termos proibidos nos arquivos alterados.
