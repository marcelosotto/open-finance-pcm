#!/bin/bash
# Portões do Validador PCM (constituição, Fluxo e portões): formatação, build com avisos como erro,
# testes com cobertura, portão de cobertura e varredura de anonimato.
#
# Roda num contêiner Linux do SDK, que também serve para máquinas Windows em que o Controle de
# Aplicativo bloqueia as DLLs instrumentadas pelo coverlet. Os testes de integração usam o Docker do
# host pelo socket montado.
#
# A lista de termos proibidos fica fora do repositório (constituição, princípio X):
#   PCM_TERMOS_PROIBIDOS=/caminho/termos.txt bash tools/portoes-no-docker.sh
# Sem a variável, usa ../.termos-proibidos.txt (a pasta dos repositórios).
#
# Uso, na raiz do repositório (Git Bash ou WSL):
#   bash tools/portoes-no-docker.sh
set -euo pipefail

if [ "${1:-}" != "--dentro" ]; then
  raiz="$(pwd)"
  termos="${PCM_TERMOS_PROIBIDOS:-$raiz/../.termos-proibidos.txt}"
  if [ ! -f "$termos" ]; then
    echo "FALHA lista de termos proibidos ausente em $termos (veja a constituição, princípio X)."
    exit 1
  fi

  MSYS_NO_PATHCONV=1 docker run --rm \
    --memory 4g \
    -v "$raiz:/repo:ro" \
    -v "$(cd "$(dirname "$termos")" && pwd)/$(basename "$termos"):/termos.txt:ro" \
    -v pcm-nuget:/root/.nuget/packages \
    -v /var/run/docker.sock:/var/run/docker.sock \
    -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
    -e DOTNET_NOLOGO=1 \
    -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    mcr.microsoft.com/dotnet/sdk:10.0 \
    bash /repo/tools/portoes-no-docker.sh --dentro
  echo "== Portões verdes"
  exit 0
fi

# Dentro do contêiner: copia o código sem bin/ e obj/ do Windows, com fim de linha LF, e roda o pipeline.
git config --global --add safe.directory '*'
mkdir -p /src
cd /repo
tar --exclude='./.git' --exclude='./.claude' --exclude='*/bin' --exclude='*/obj' --exclude='*/TestResults' -cf - . | (cd /src && tar xf -)
cd /src
find . -type f \( -name '*.cs' -o -name '*.csproj' -o -name '*.props' -o -name '*.slnx' \
  -o -name '*.json' -o -name '*.feature' -o -name '*.yaml' -o -name '*.yml' -o -name '.editorconfig' \) \
  -print0 | xargs -0 -r sed -i 's/\r$//'

ferramenta="dotnet run --project tools/Pcm.Ferramentas --no-build --"
echo "== Restaurar"
dotnet restore Pcm.slnx -v q
echo "== Formatação"
dotnet format Pcm.slnx --verify-no-changes --no-restore
echo "== Build e análise estática"
dotnet build Pcm.slnx --no-restore -warnaserror -v q
echo "== Testes"
dotnet test Pcm.slnx --no-build --collect:"XPlat Code Coverage"
echo "== Cobertura"
$ferramenta cobertura conferir --relatorios "tests/**/coverage.cobertura.xml" --filtro-dominio "Pcm.Dominio.*"
echo "== Anonimato"
$ferramenta anonimato varrer --termos /termos.txt --raiz /repo
