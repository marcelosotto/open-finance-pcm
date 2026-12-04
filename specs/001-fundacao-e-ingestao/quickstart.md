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
