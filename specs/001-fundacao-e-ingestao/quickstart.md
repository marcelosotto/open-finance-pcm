# Quickstart: Fundação e ingestão

## 1. Portões (sempre antes do commit)
Na raiz do repositório, no Git Bash:

```bash
bash tools/portoes-no-docker.sh
```

Esperado: "== Portões verdes", com a cobertura de 100% no domínio e de pelo menos 80% no total.

## 2. O Validador PCM sozinho
```bash
docker compose up -d --build
```

Envie um lote de exemplo:
```bash
gzip -c tests/Compartilhado/exemplos/lote-banco-alfa.json | curl -s -X POST \
  -H 'Authorization: Bearer token-de-servico-local' -H 'Content-Encoding: gzip' -H 'Content-Type: application/json' \
  --data-binary @- http://127.0.0.1:18100/ingestao/v1/chamada.capturada
```

Esperado: `202 {"rejected":[]}`.

Depois, consulte por `consentId`:
```bash
curl -s -H 'Authorization: Bearer token-de-servico-local' -H 'Content-Type: application/json' \
  -d '{"consentId":"urn:bancoalfa:C1DD33123","de":"2026-12-01T00:00:00.000Z","ate":"2026-12-08T00:00:00.000Z"}' \
  http://127.0.0.1:18105/api/v1/chamadas/consultas
```

Esperado: os eventos do lote, com só o prefixo dos hashes.

## 3. No ambiente local do back-office
```bash
cd ../open-finance-backoffice && bash tools/ambiente.sh
```

Esperado:
- O `of-pcm` sobe `pcm-ingestor`, `pcm-worker` e `pcm-api` no lugar do dublê.
- Depois de alguns minutos de coleta, a busca do atendimento do portal mostra as chamadas que o Coletor fez ao Simulador, com o nome dos bancos.
- `GET http://pcm:8080/api/v1/participantes`, de dentro da rede, lista as transmissoras do Coletor e a Instituição A.

## 4. Consumidor parado não atrasa o produtor
```bash
docker compose stop worker
```

Envie 10 lotes: todos recebem `202`, e `pcm.consumidor.atraso` sobe.

Depois, `docker compose start worker`: os eventos aparecem na consulta.

## 5. Medição no ambiente local (T049)
Medido em 04/12/2026 no ambiente local do back-office, perfil leve, de um contêiner na rede `open-finance-local`:
- `POST /ingestao/v1/chamada.capturada` com lotes de 100 eventos, 300 envios: p50 14 ms, p95 26 ms, **p99 35 ms** (meta RNF02: 50 ms).
- `POST /api/v1/chamadas/consultas` por `consentId` numa janela de 89 dias, 100 consultas: p50 16 ms, **p95 30 ms** (meta RNF13: 1 s), com poucos milhares de linhas.

O volume de produção ainda não foi testado: o teste de carga com k6 espera a PA28.
