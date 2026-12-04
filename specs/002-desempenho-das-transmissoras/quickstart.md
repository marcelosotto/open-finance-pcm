# Quickstart: Desempenho das transmissoras

1. **Portões:** `bash tools/portoes-no-docker.sh`. Os cenários de `desempenho-das-transmissoras.feature` rodam no Reqnroll.
2. **Ambiente do back-office** (perfil `coletor`):
   - suba o projeto do PCM com `PROJETOS="pcm" bash tools/ambiente.sh up`;
   - se o Coletor estiver parado, rode `CARGA_CLIENTES=20 CARGA_MAIS=1 bash tools/carga-local.sh` para gerar coleta.
3. **Leitura pela API:** em até 2 minutos, a lista do mês aparece em:
   ```bash
   curl -s -H 'Authorization: Bearer token-de-servico-local' 'http://127.0.0.1:8105/api/v1/desempenho/transmissoras'
   ```
   Esperado: uma linha por banco do Simulador, com `base: medicao-da-instituicao`.
4. **Zoom pelo Simulador:** no T41 do portal, passe um banco do Simulador para o perfil `lento` ou `instavel`. Na rodada seguinte, os endpoints dele mostram dias dentro da tolerância ou não conformes, e `/desempenho/erros` mostra os 5XX com "ainda acontecendo".
