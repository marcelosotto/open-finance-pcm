# Constituição do Validador PCM

## Princípios Fundamentais

### I. A documentação em docs/ é a fonte da verdade
- Toda especificação, plano e tarefa MUST partir de `docs/` e citar os IDs de origem: RN, VAL, UC,
  RF, RNF, UI, ADR e PR.
- O código MUST NOT criar regra. Comportamento novo entra primeiro em `docs/`.

### II. Regra oficial por padrão
- Campos, prazos, fórmulas de indicador, SLAs e validações MUST seguir a documentação pública e
  vigente do Open Finance Brasil e do Banco Central, com a fonte citada em
  `docs/00-visao-geral/referencias.md`. Conflito entre fontes segue a ordem das fontes.
- Meta interna MAY ser mais rígida que a oficial, nunca mais frouxa (PR01).
- Desvio da regra oficial MUST ter ADR com o motivo.

### III. Antecipa, não substitui, não envia
- O Validador PCM calcula antes o que a PCM oficial vai apontar: o desempenho de cada transmissora e
  a conformidade do reporte.
- Ele MUST NOT enviar, corrigir nem retificar reporte, e MUST NOT falar com a PCM oficial (PR03).
- Ele audita o fornecedor de Open Finance contra a medição própria (PR09). Quando a PCM oficial
  discordar, vale a oficial, e a diferença é defeito do Validador PCM (PR02).

### IV. Nunca atrasa o produtor
- O ingestor MUST responder `202` só depois de o lote estar no log, sem esperar validação.
- O broker MUST NOT ser exposto aos produtores (PR04, ADR-002).
- Nenhum evento com `202` se perde com a queda de um nó (RNF04).

### V. Sem dado pessoal em claro
- Nenhum documento, número de conta, corpo de requisição ou resposta, nem credencial entra no
  Validador PCM; documento e conta chegam só como pseudônimo HMAC (PR05, ADR-004).
- Pseudônimo MUST NOT aparecer em URL nem em log; resposta mostra só o prefixo.

### VI. Medição da instituição e estimativa são marcadas
- Todo número de desempenho MUST trazer a etiqueta "pela medição da instituição" e a quantidade de
  chamadas em que se baseia (RN49).
- Toda previsão sobre a contraparte MUST vir marcada como estimativa (PR06).

### VII. Repetível e versionado
- O relógio MUST ser injetado; os mesmos eventos com a mesma versão de regra dão o mesmo resultado
  (PR07).
- Toda ocorrência MUST citar a validação e a versão que a geraram; reprocessar não apaga histórico.

### VIII. Testes primeiro (INEGOCIÁVEL)
- Cenários Gherkin aprovados MUST existir antes da implementação e rodar no CI, com Reqnroll
  (ADR-007).
- Cobertura MUST ser de 100% no domínio e de 80% no total.
- Nenhum teste é pulado em silêncio por falta de infraestrutura.

### IX. Tudo roda local
- O Validador PCM inteiro MUST subir com `docker compose` (ingestor, Redpanda, ClickHouse, MongoDB),
  e os testes de integração MUST usar Testcontainers.
- Nenhum teste depende da PCM oficial nem do fornecedor: usam eventos e arquivos de exemplo (PR10).

### X. Anonimato
- Documentação, exemplos, dados de teste, código e commits MUST usar só "a instituição",
  "Instituição A" e nomes fictícios (PR08). O fornecedor aparece só como "fornecedor de Open
  Finance".

### XI. Simplicidade
- Nenhuma dependência nova sem necessidade demonstrada. Trocar item da stack exige ADR.

## Restrições de tecnologia

- .NET 10, monólito modular com o ingestor em processo separado (ADR-001, ADR-006).
- Ingestor próprio por HTTP, lotes JSON gzip, aceite parcial com `202` e `rejected`; Kafka atrás do
  ingestor (Redpanda no local), consumidor em lote com insert síncrono no ClickHouse (ADR-002).
- ClickHouse para eventos e agregados (gerenciado BYOC em produção), MongoDB para regras,
  ocorrências e histórico.
- API só para o BFF do back-office, em OpenAPI 3.1 (ADR-008). Nomes da API em português; `Pcm` no
  código.

## Fluxo de desenvolvimento e portões

- Cada spec segue a [sequência de specs](../../docs/07-gerenciamento/sequencia-de-specs.md):
  specify, clarify, plan, tasks, analyze e implement.
- Todo plano MUST passar pelo Constitution Check antes das tarefas.
- Os portões rodam no contêiner do SDK .NET (`tools/portoes-no-docker.sh`): restore, build com
  avisos como erro, formatação, testes com cobertura e varredura de termos proibidos nos arquivos
  alterados e na mensagem de commit.

## Governança

- Esta constituição prevalece sobre qualquer outra prática do repositório.
- Emendas MUST ser registradas aqui com versão SemVer: MAJOR para remover ou redefinir princípio,
  MINOR para princípio ou seção nova, PATCH para redação.
- O staff de engenharia aprova o técnico e as ADRs; conformidade e jurídico aprovam o regulatório e
  o tratamento de dado pessoal.

**Version**: 1.0.0 | **Ratified**: 2026-12-04 | **Last Amended**: —

Gerada a partir do [insumo da constituição](../../docs/07-gerenciamento/insumo-da-constituicao.md),
revisado em 04/12/2026.
