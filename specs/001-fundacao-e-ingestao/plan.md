# Implementation Plan: Fundação e ingestão

**Branch**: `main` | **Date**: 2026-12-04 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-fundacao-e-ingestao/spec.md`

## Summary

Criar o código do Validador PCM, que até aqui era só documentação. O caminho é o mesmo do Validador MQD, que
já roda no ambiente local com o Coletor e o back-office:

- **Ingestor próprio:** `POST /ingestao/v1/chamada.capturada`, com um array JSON em gzip. Ele confere cada
  evento contra o contrato 0.5.0, grava os aceitos no tópico `pcm.chamada.capturada` do Redpanda e responde
  `202 {"rejected":[...]}`.
- **Consumidor em lote:** lê o tópico e grava em `eventos_medicao` no ClickHouse (`ReplacingMergeTree`,
  idempotente pelo `eventId`).
- **API mínima para o BFF:** `GET /api/v1/participantes[/{id}]` e `POST /api/v1/chamadas/consultas`, como já
  descritas em `openapi/validador-pcm.yaml`. O cadastro de participantes no MongoDB vem da lista de
  transmissoras do Coletor (PA32).
- **Uma imagem só,** com o papel escolhido por `Pcm__Papeis` (`ingestor`, `worker`, `api`). O compose do
  repositório e o perfil `coletor` do back-office trocam o dublê pelo PCM real.
- **Script de portões no contêiner do SDK,** como o do MQD.

## Technical Context

**Language/Version**: C# / .NET 10 (SDK 10.0.100, `rollForward: latestFeature`), como o Coletor e o MQD (ADR-001).

**Primary Dependencies**:
- ASP.NET Core minimal APIs.
- Confluent.Kafka 2.12.0.
- MongoDB.Driver 3.13.0.
- ClickHouse pela interface HTTP, com `HttpClient`, como o `ClienteClickHouse` do MQD; sem driver novo.
- Swashbuckle.AspNetCore.SwaggerUI 9.0.6, só a interface do Swagger.

Todas são as mesmas versões do MQD (`Directory.Packages.props`). Nenhuma dependência é nova no ecossistema.

**Storage**:
- Redpanda: o log durável do ingestor.
- ClickHouse: `eventos_medicao`.
- MongoDB: `participantes`.

**Testing**:
- xUnit v3 e Reqnroll 3.3.4 (cenários de `recebimento-de-eventos.feature`).
- Testcontainers (Redpanda, ClickHouse, MongoDB).
- NetArchTest (fronteiras dos módulos).
- coverlet, com o portão de cobertura em `tools/Pcm.Ferramentas`.

**Target Platform**: contêiner Linux (`mcr.microsoft.com/dotnet/aspnet:10.0`), com `docker compose` local.

**Project Type**: web service (monólito modular com ingestor, worker e API na mesma imagem; ADR-006).

**Performance Goals**:
- `202` em até 50 ms no p99 com o log saudável (RNF02).
- 20 mil eventos/s por instância é a meta de produção (RNF01). No local, basta o volume do Simulador.
- Consulta em até 1 s no p95 (RNF13).

**Constraints**:
- Nenhum dado pessoal em claro, nem corpo ou credencial (V).
- O hash nunca aparece em URL nem em log, e a resposta traz só o prefixo de 8 caracteres.
- O produtor nunca espera validação (IV).
- Relógio injetado (`TimeProvider`) (VII).

**Scale/Scope**:
- Um produtor (o Coletor).
- Um fluxo (`chamada.capturada`).
- 3 rotas de API e 2 de saúde.
- 1 tabela ClickHouse e 1 coleção MongoDB.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Como o plano cumpre | Situação |
|---|---|---|
| I. Docs como fonte | Cada FR cita RN, RNF, ADR e P-xx. O OpenAPI do repositório é o contrato; a mudança no contrato de entrada vem da doc já revisada | OK |
| II. Regra oficial | Nomes oficiais no evento e na API. O 408 do timeout segue RN13 | OK |
| III. Antecipa, não envia | Nada fala com a PCM oficial | OK |
| IV. Nunca atrasa o produtor | `202` logo depois do ack do Redpanda (`acks=all`). Com o consumidor parado, o `202` segue igual (teste de aceitação). O broker fica na rede interna, sem porta publicada | OK |
| V. Sem dado pessoal | Esquema fechado: campo desconhecido é recusado, o que barra corpo e credencial. Detector de CPF e CNPJ nos textos. Hash só em `POST` e nunca em log; prefixo de 8 na resposta | OK |
| VI. Etiquetas | Não se aplica: esta spec não calcula desempenho nem estimativa | N/A |
| VII. Repetível | `TimeProvider` injetado. Gravação idempotente por `eventId` | OK |
| VIII. Testes primeiro | Cenários Reqnroll do `.feature` antes do código. Cobertura de 100% no domínio e 80% no total, no portão | OK |
| IX. Tudo local | `docker-compose.yml` do repositório e perfil `coletor` do back-office. Testcontainers | OK |
| X. Anonimato | Varredura de termos no portão. Exemplos usam Banco Alfa e Instituição A | OK |
| XI. Simplicidade | Sem Redis: a idempotência fica no `ReplacingMergeTree` (o MQD precisou do Redis por causa da cota de amostras, que o PCM não tem). Sem driver ClickHouse novo | OK |

## Project Structure

### Documentation (this feature)

```text
specs/001-fundacao-e-ingestao/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── ingestao.md          # POST /ingestao/v1/chamada.capturada
│   └── api.md               # recorte do openapi/validador-pcm.yaml usado nesta spec
└── checklists/requirements.md
```

### Source Code (repository root)

```text
Pcm.slnx
global.json · Directory.Build.props · Directory.Packages.props · .editorconfig   # cópia dos do MQD
Dockerfile · docker-compose.yml
src/
├── Pcm.Dominio/              # puro, 100% de cobertura
│   ├── Ingestao/             # ConferenciaDoEvento (contrato 0.5.0), DetectorDeDocumento, LimiteDeTaxa, Recusa
│   ├── Consulta/             # CriterioDaConsulta (um critério, janela ≤ 90 dias, limite ≤ 500), PrefixoDoHash
│   └── Participantes/        # Participante, papéis
├── Pcm.Servico/              # adaptadores
│   ├── Ingestor/             # RotasDoIngestor, LogDeEventos (Kafka)
│   ├── Ingestao/             # ConsumidorDeMedicoes (lote → ClickHouse)
│   ├── Armazenamento/        # ClienteClickHouse, Migracoes
│   ├── Participantes/        # SincronizadorDoColetor, RepositorioDeParticipantes (MongoDB)
│   ├── Api/                  # Portaria (token), RotasDosParticipantes, RotasDasChamadas, Saude
│   ├── Opcoes.cs · Problemas.cs · Composicao.cs
└── Pcm.Host/                 # Program.cs (papéis, --verificar)
tests/
├── Compartilhado/            # EventosDeTeste (Banco Alfa, Instituição A), fakes em memória
├── Pcm.Testes.Unidade/
├── Pcm.Testes.Aceitacao/     # Reqnroll: Features/recebimento-de-eventos.feature (cópia da doc, sem os @adiado)
├── Pcm.Testes.Integracao/    # Testcontainers: Redpanda, ClickHouse, MongoDB
└── Pcm.Testes.Arquitetura/   # Dominio não referencia Servico nem pacotes de infraestrutura
tools/
├── Pcm.Ferramentas/          # cobertura conferir, anonimato varrer (copiadas do MQD)
└── portoes-no-docker.sh
openapi/validador-pcm.yaml    # já existe; embutido no assembly e servido em /swagger
```

No back-office, em `../open-finance-backoffice`:
- `compose/pcm.yml`: o perfil `coletor` sobe `pcm-redpanda`, `pcm-clickhouse`, `pcm-mongo`, `pcm-ingestor`,
  `pcm-worker` e `pcm-api` (alias `pcm`), no molde do `compose/mqd.yml`; sai o `pcm-local` e o
  `coletor-ingestor-pcm`.
- `compose/coleta.yml`: `ValidadorPcm__Url` passa a `http://pcm-ingestor:8080`, com a credencial
  `token-de-servico-local`.
- `compose/perfis/{leve,carga}.env`: os recursos dos serviços novos.
- `dubles/contratos/validador-pcm.yaml`: cópia atualizada do OpenAPI.
- `docs` de execução local: a nota do PCM real.

**Structure Decision**: a mesma divisão do MQD (`Dominio` puro, `Servico` com os adaptadores, `Host` fino), sem
os projetos que só o MQD precisa (`Regua`, `Validacao`). Os módulos internos que o PCM vai ter (Desempenho,
Conciliação, Ocorrências) entram como pastas de `Pcm.Dominio` e `Pcm.Servico` nas specs seguintes, e o teste de
arquitetura guarda as fronteiras (ADR-006).

## Complexity Tracking

Nenhuma violação da constituição a justificar.
