# Tasks: Fundação e ingestão

**Input**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: obrigatórios (constituição VIII). Em cada história, os testes vêm antes do código e precisam falhar primeiro.

**Molde**: o Validador MQD, em `../open-finance-mqd`, nos arquivos citados na [research R1](research.md#r1-base-do-código-o-molde-do-validador-mqd). Copiar e adaptar; nunca referenciar o outro repositório.

## Phase 1: Setup

- [x] T001 Copiar do MQD `global.json`, `Directory.Build.props`, `.editorconfig` e `tests/Directory.Build.props` para a raiz e para `tests/`; criar `Directory.Packages.props` só com os pacotes do plano (sem Redis, JsonSchema.Net nem Microsoft.OpenApi)
- [x] T002 Criar `Pcm.slnx` com `src/Pcm.Dominio`, `src/Pcm.Servico`, `src/Pcm.Host`, `tests/Pcm.Testes.Unidade`, `tests/Pcm.Testes.Aceitacao`, `tests/Pcm.Testes.Integracao`, `tests/Pcm.Testes.Arquitetura` e `tools/Pcm.Ferramentas` (csproj de cada um)
- [x] T003 [P] Copiar `tools/Mqd.Ferramentas` como `tools/Pcm.Ferramentas`, só com os comandos `cobertura conferir` e `anonimato varrer`
- [x] T004 [P] Criar `tools/portoes-no-docker.sh` a partir do do MQD: variável `PCM_TERMOS_PROIBIDOS`, volume `pcm-nuget`, sem as etapas de specs e régua, com filtro de domínio `Pcm.Dominio.*`
- [x] T005 [P] Criar `.gitignore` (bin, obj, TestResults) e `.dockerignore`

## Phase 2: Foundational

- [x] T006 Criar `src/Pcm.Servico/Opcoes.cs`: `Pcm__Papeis`, `TokenDeServico`, `Ambiente`, `Kafka` (Servidores, Particoes = 3, RetencaoEmDias = 30), `ClickHouse` (Url, Usuario, Senha, Banco = `pcm`, RetencaoEmDias = 90), `Mongo` (Conexao, Banco = `pcm`), `Ingestor` (EventosPorSegundo, Rajada), `Coletor` (Url, Token, Intervalo = 5 min), `Participantes:InstituicaoPropria` (OrganisationId, Nome)
- [x] T007 Criar `src/Pcm.Servico/Problemas.cs`: `application/problem+json` com `X-Correlation-Id` (molde MQD)
- [x] T008 Criar `src/Pcm.Servico/Composicao.cs` e `src/Pcm.Host/Program.cs`: papéis `ingestor`, `worker` e `api`, `TimeProvider.System`, `--verificar` e `GET /saude/vivo`
- [x] T009 [P] Criar `src/Pcm.Servico/Armazenamento/ClienteClickHouse.cs` (HTTP, molde MQD) e `Migracoes.cs`, com `eventos_medicao` exatamente como no [data-model](data-model.md#clickhouse-eventos_medicao): `ReplacingMergeTree(received_at)`, `PARTITION BY toYYYYMM(timestamp)`, `ORDER BY (role, server_org_id, toStartOfHour(timestamp), fapi_interaction_id, event_id)`, TTL de 90 dias, `consent_id` e `error_codes` MATERIALIZED e bloom filter em `fapi_interaction_id`, `consent_id`, `document_hash` e `account_hash`
- [x] T010 [P] Criar `tests/Compartilhado/EventosDeTeste.cs`: um construtor de `chamada.capturada` válido (Banco Alfa `bbbbbbbb-0000-4000-8000-00000000000b`, Instituição A `aaaaaaaa-0000-4000-8000-00000000000a`), com gzip
- [x] T011 [P] Criar `tests/Pcm.Testes.Arquitetura/FronteirasTests.cs`: `Pcm.Dominio` não referencia `Pcm.Servico`, ASP.NET, Kafka nem MongoDB
- [x] T012 Criar `Dockerfile` (molde MQD, `Pcm.Host.dll`, com o `openapi/` embutido) e `docker-compose.yml`, com `redpanda`, `clickhouse` (usuário `pcm`), `mongo`, `ingestor` (127.0.0.1:18080), `worker` e `api` (127.0.0.1:18085)

**Checkpoint**: `dotnet build` verde e o portão passando com os projetos vazios.

## Phase 3: User Story 1 — Ingestão (P1) 🎯 MVP

**Goal**: o Coletor entrega os lotes, recebe `202 + rejected` (index a partir de 0) e os aceitos chegam a `eventos_medicao`.

**Independent Test**: os cenários de `recebimento-de-eventos.feature` (sem os `@adiado` e sem o do importador) verdes, e o quickstart §2.

### Testes primeiro
- [x] T013 [P] [US1] Copiar `docs/01-requisitos/gherkin/recebimento-de-eventos.feature` para `tests/Pcm.Testes.Aceitacao/Funcionalidades/`, marcando com `@fora-da-spec-001` o cenário do importador do fornecedor; o Reqnroll ignora `@adiado` e `@fora-da-spec-001`
- [x] T014 [P] [US1] Testes de unidade da conferência, em `tests/Pcm.Testes.Unidade/Ingestao/ConferenciaDoEventoTests.cs`: cada regra da [research R3](research.md#r3-validação-na-porta-esquema-fechado), com um caso válido e um inválido, conferindo o motivo
- [x] T015 [P] [US1] Testes de unidade, em `tests/Pcm.Testes.Unidade/Ingestao/DetectorDeDocumentoTests.cs`: CPF e CNPJ com máscara, CPF de 11 dígitos válido, número de 11 dígitos com dígito verificador inválido (passa) e UUID ou hash (ignorados)
- [x] T016 [P] [US1] Testes de unidade de `LimiteDeTaxa`, em `tests/Pcm.Testes.Unidade/Ingestao/LimiteDeTaxaTests.cs`, com `FakeTimeProvider`
- [x] T017 [US1] Passos Reqnroll em `tests/Pcm.Testes.Aceitacao/Passos/RecebimentoPassos.cs`, com o ingestor via `WebApplicationFactory` e o log e a gravação em memória (`tests/Compartilhado/LogEmMemoria.cs`, `GravacaoEmMemoria.cs`)

### Implementação
- [x] T018 [P] [US1] `src/Pcm.Dominio/Ingestao/Recusa.cs` e `ConferenciaDoEvento.cs`: esquema fechado do contrato 0.5.0, com envelope e `chamada.capturada`, e os motivos em português. O 0 dá "o timeout de 15 segundos é 408; falha sem status deixa statusCode vazio"; o `consentId` fora do objeto dá "consentId vai dentro de additionalInfo"
- [x] T019 [P] [US1] `src/Pcm.Dominio/Ingestao/DetectorDeDocumento.cs`
- [x] T020 [P] [US1] `src/Pcm.Dominio/Ingestao/LimiteDeTaxa.cs` (molde MQD)
- [x] T021 [US1] `src/Pcm.Servico/Ingestor/LogDeEventos.cs`: produtor Kafka idempotente, `acks=all`, chave `serverOrgId`, tópico `pcm.chamada.capturada` criado na partida com 3 partições e 30 dias
- [x] T022 [US1] `src/Pcm.Servico/Ingestor/RotasDoIngestor.cs`: 401, 403, 404, 400, 413, 429 com `Retry-After`, 503 e 202 `{"rejected":[...]}` (lista vazia quando tudo entra), com `receivedAt` acrescentado e as métricas `pcm.ingestor.eventos` e `pcm.ingestor.lotes`
- [x] T023 [US1] `src/Pcm.Servico/Ingestao/ConsumidorDeMedicoes.cs`: lote de até 5.000 mensagens ou 1 s, `INSERT ... FORMAT JSONEachRow`, commit do offset só depois do insert, `atrasado` quando `received_at - timestamp` passa de 7 dias e a métrica `pcm.consumidor.atraso`
- [x] T024 [US1] Teste de integração em `tests/Pcm.Testes.Integracao/IngestaoPontaAPontaTests.cs`, com Testcontainers Redpanda e ClickHouse: 500 eventos aceitos ficam gravados, o reenvio não duplica (`FINAL`) e derrubar o consumidor no meio não perde nada (SC-001, SC-004)
- [x] T025 [US1] Teste em `tests/Pcm.Testes.Integracao/ProdutorNaoEsperaTests.cs`: com o consumidor parado, 10 lotes recebem 202 (PR04)

**Checkpoint**: a US1 está completa e o MVP é entregável.

## Phase 4: User Story 2 — API para o BFF (P2)

**Goal**: `participantes` e `chamadas/consultas` respondem como o BFF espera.

**Independent Test**: os testes de contrato e de integração abaixo, e o quickstart §2 (a consulta).

### Testes primeiro
- [x] T026 [P] [US2] Testes de unidade em `tests/Pcm.Testes.Unidade/Consulta/CriterioDaConsultaTests.cs`: exatamente um critério, janela de até 90 dias, `limite` de até 500 (padrão 100), `de` menor que `ate`; cada violação vira `errors[]`
- [x] T027 [P] [US2] Testes de unidade em `tests/Pcm.Testes.Unidade/Consulta/PrefixoDoHashTests.cs` e `CursorTests.cs`
- [x] T028 [P] [US2] Teste de contrato em `tests/Pcm.Testes.Integracao/ContratoDaApiTests.cs`: as respostas de `participantes` e `chamadas/consultas` validam contra `openapi/validador-pcm.yaml` e trazem os campos que o BFF lê ([contracts/api.md](contracts/api.md))
- [x] T029 [P] [US2] Testes da `Portaria` em `tests/Pcm.Testes.Unidade/Api/PortariaTests.cs`: 401, 403 e o `X-Correlation-Id` devolvido

### Implementação
- [x] T030 [P] [US2] `src/Pcm.Dominio/Consulta/CriterioDaConsulta.cs`, `PrefixoDoHash.cs` e `Cursor.cs` (base64url de `timestamp` e `event_id`)
- [x] T031 [P] [US2] `src/Pcm.Dominio/Participantes/Participante.cs`
- [x] T032 [US2] `src/Pcm.Servico/Api/Portaria.cs`: token em tempo constante, `X-Correlation-Id`, `X-Usuario` e `X-Perfil`, e nenhum corpo de consulta em log
- [x] T033 [US2] `src/Pcm.Servico/Participantes/RepositorioDeParticipantes.cs` (MongoDB, coleção `participantes`, upsert por `_id`) e `src/Pcm.Servico/Api/RotasDosParticipantes.cs` (lista por cursor e `404`)
- [x] T034 [US2] `src/Pcm.Servico/Participantes/SincronizadorDoColetor.cs`: `BackgroundService` no papel worker. A cada `Coletor:Intervalo`, pagina `GET /api/v1/transmissoras` e faz o upsert com papel `transmissora`; grava a Instituição A da configuração com papel `receptora`; mantém o cadastro quando o Coletor falha e registra a métrica `pcm.participantes.sincronizacao`
- [x] T035 [US2] `src/Pcm.Servico/Api/RotasDasChamadas.cs`: a consulta com `FINAL`, os nomes oficiais, `documentHashPrefixo` e `accountHashPrefixo` e o `422` com `errors[]`
- [x] T036 [US2] `src/Pcm.Servico/Api/Saude.cs`: `GET /saude/pronto` por papel; as demais rotas `/api/v1/*` do OpenAPI respondem `501` e o `/swagger` é servido
- [x] T037 [US2] Atualizar `openapi/validador-pcm.yaml` (esquema `Medicao`, conforme [contracts/api.md](contracts/api.md#mudança-no-openapi-nesta-spec))
- [x] T038 [US2] Teste de integração em `tests/Pcm.Testes.Integracao/ParticipantesTests.cs`, com MongoDB em Testcontainers e o Coletor falso (`HttpMessageHandler`): sincroniza, pagina e sobrevive ao Coletor fora do ar

## Phase 5: User Story 3 — PCM real no ambiente local do back-office (P3)

**Goal**: o perfil `coletor` do back-office usa o PCM real; o BFF e o portal não mudam.

**Independent Test**: o quickstart §3.

- [x] T039 [US3] Em `../open-finance-backoffice/compose/pcm.yml`, trocar `pcm-local` e `coletor-ingestor-pcm` por `pcm-redpanda`, `pcm-clickhouse`, `pcm-mongo`, `pcm-ingestor`, `pcm-worker` e `pcm-api` (alias `pcm`), no molde de `compose/mqd.yml`, com `Pcm__Coletor__Url: http://coletor:8080` e a Instituição A de `INSTITUICAO_PROPRIA_ORG`
- [x] T040 [US3] Em `../open-finance-backoffice/compose/coleta.yml`, apontar `ValidadorPcm__Url` para `http://pcm-ingestor:8080`, com a `Credencial` `token-de-servico-local`
- [x] T041 [P] [US3] Em `../open-finance-backoffice/compose/perfis/leve.env` e `carga.env`, pôr memória e CPU dos serviços novos do `of-pcm`
- [x] T042 [P] [US3] Atualizar `../open-finance-backoffice/dubles/contratos/validador-pcm.yaml` a partir do `openapi/validador-pcm.yaml` e a nota do PCM na documentação de execução local do back-office
- [x] T043 [US3] Subir o ambiente (sem derrubar o que já roda sem avisar) e conferir o quickstart §3: chamadas do Simulador na busca do atendimento e nomes dos bancos vindos do PCM
- [x] T044 [US3] Commit no `main` local do back-office, separado, com varredura de termos e sem push

## Phase 6: User Story 4 — Portões (P3)

**Goal**: o portão falha com a causa certa.

**Independent Test**: os testes da ferramenta, que provam que o portão pega cada falha.

- [x] T045 [P] [US4] Testes em `tests/Pcm.Testes.Unidade/Ferramentas/AnonimatoTests.cs` e `CoberturaTests.cs`: um termo proibido aponta o arquivo e a linha; cobertura abaixo da meta falha
- [x] T046 [US4] Rodar `bash tools/portoes-no-docker.sh` com a árvore completa e corrigir até ficar verde

## Phase 7: Polish

- [x] T047 [P] Atualizar `README.md` (o que roda e como subir), `docs/07-gerenciamento/sequencia-de-specs.md` (001 feita) e `docs/01-requisitos/contrato-de-entrada.md` (`index` a partir de 0)
- [x] T048 Rodar o quickstart §4 (consumidor parado) e marcar o checklist da spec
- [x] T049 Medir no ambiente local o p99 do `202` (SC-002) e o p95 da consulta por `consentId` (SC-005), com o volume do Simulador, e anotar o resultado em `quickstart.md`. O teste de carga com k6 em volume de produção fica para a PA28
- [x] T050 Commit no `main` local do PCM, com varredura de termos e sem push

## Dependencies

- Setup → Foundational → US1. A US2 depende da tabela da US1 para `chamadas/consultas`; os participantes são independentes.
- A US3 depende da US1 e da US2, porque a imagem precisa estar completa. A US4 pode andar junto, a partir do Setup.
- Dentro de cada história: testes, depois domínio, depois serviço, depois integração.

## Parallel Examples

- **US1:** T014, T015 e T016 juntas; depois, T018, T019 e T020 juntas.
- **US2:** T026, T027, T028 e T029 juntas; depois, T030 e T031.
- **US3:** T041 e T042 juntas.

## Implementation Strategy

1. **MVP:** Phase 1 + Phase 2 + US1. Os eventos do Coletor ficam guardados, e a spec 002 já pode começar.
2. **Depois:** US2, para o BFF ter dado real; em seguida US3, para o ambiente local completo; a US4 fecha os portões.
3. **Commits:** um commit por fase verde, todos no `main` local.

## Notas da implementação (04/12/2026)

- **T013:** o `.feature` não foi copiado; o projeto de aceitação lê o arquivo de `docs/` direto, para não ter duas versões. Dois cenários foram marcados `@pendente-pa25` na doc: o do importador e o de "fora de ordem", que depende do reporte. Junto com o `@adiado` do SERVER, eles aparecem como pulados, com o motivo, e nunca em silêncio.
- **T028:** o teste de integração confere os campos que o BFF lê e o prefixo dos hashes. A validação completa contra o esquema do OpenAPI não foi feita: o MQD usa `JsonSchema.Net` para isso, e trazer o pacote fica para quando a API crescer (spec 002).
- **T041:** além dos recursos, o perfil de carga ganhou as variáveis do Redpanda, do ClickHouse e do MongoDB do `of-pcm`.
- **T045:** os testes da ferramenta ficam em `tests/Pcm.Testes.Unidade/Ferramentas/FerramentasTests.cs`.
- **Portas do compose do repositório:** 18100 (ingestor) e 18105 (API). A 18080 já é do Simulador.
