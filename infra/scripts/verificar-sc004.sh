#!/usr/bin/env bash
# SC-004 — verificação de distribuição (T199; ADR 0005 §6, D29).
#
# "Solução e imagem distribuídas" = projetos de backend/src/**, saída de `dotnet publish` de
# App.Api e Platform.Operations e imagens api/operations. Nenhum deles pode conter o módulo
# sintético de teste (Teste.ModuloSintetico*), que só existe sob backend/tests/Modules.
#
# Uso (na raiz do repositório, depois de `dotnet restore backend/Boilerplate.slnx --locked-mode`
# e do `docker build` das duas imagens):
#   infra/scripts/verificar-sc004.sh <imagem-api> <imagem-operations>
#
# Verificação inconclusiva nunca aprova: diretório, saída de publish, imagem ou listagem ausente
# ou sem o assembly esperado do host encerra com falha.
set -euo pipefail

MODULO='Teste.ModuloSintetico'

falhar() {
  echo "::error::SC-004: $*" >&2
  exit 1
}

[ "$#" -eq 2 ] || falhar "uso: $0 <imagem-api> <imagem-operations>"
IMAGEM_API="$1"
IMAGEM_OPERATIONS="$2"

[ -f backend/Boilerplate.slnx ] || falhar "execute na raiz do repositório (backend/Boilerplate.slnx não encontrado)."
[ -d backend/tests/Modules/"$MODULO" ] || falhar "módulo sintético ausente em backend/tests/Modules; verificação inconclusiva."

TEMP_BASE="${RUNNER_TEMP:-${TMPDIR:-/tmp}}"
TRABALHO="$(mktemp -d "$TEMP_BASE/sc004.XXXXXX")"
CONTAINERS=()
limpar() {
  for id in "${CONTAINERS[@]}"; do
    docker rm -f "$id" > /dev/null 2>&1 || true
  done
  rm -rf "$TRABALHO"
}
trap limpar EXIT

# 1. Código-fonte distribuído: nenhuma menção ao módulo em backend/src/** (bin/obj ignorados).
QTD_PROJETOS=$(find backend/src -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' | wc -l)
[ "$QTD_PROJETOS" -ge 1 ] || falhar "nenhum projeto encontrado em backend/src; verificação inconclusiva."
if grep -rIl --exclude-dir=bin --exclude-dir=obj "$MODULO" backend/src; then
  falhar "backend/src contém referência a $MODULO (arquivos acima)."
fi
echo "SC-004 [fontes] OK: $QTD_PROJETOS projetos em backend/src sem referência a $MODULO."

# 2. Saída de dotnet publish dos dois hosts.
verificar_publish() {
  local projeto="$1" assembly="$2" destino="$TRABALHO/publish-$1"
  dotnet publish "backend/src/$projeto/$projeto.csproj" -c Release -o "$destino" --no-restore > "$TRABALHO/publish-$projeto.log" 2>&1 \
    || { cat "$TRABALHO/publish-$projeto.log" >&2; falhar "dotnet publish de $projeto falhou."; }
  [ -f "$destino/$assembly" ] || falhar "publish de $projeto sem $assembly; verificação inconclusiva."
  if find "$destino" -iname "$MODULO*" | grep .; then
    falhar "publish de $projeto contém arquivos de $MODULO (acima)."
  fi
  if grep -rIl "$MODULO" "$destino"; then
    falhar "publish de $projeto menciona $MODULO (acima; ex.: deps.json)."
  fi
  echo "SC-004 [publish] OK: $projeto ($(find "$destino" -type f | wc -l) arquivos) sem $MODULO."
}
verificar_publish App.Api App.Api.dll
verificar_publish Platform.Operations Platform.Operations.dll

# 3. Listagem dos sistemas de arquivos das imagens construídas.
verificar_imagem() {
  local imagem="$1" assembly="$2" listagem="$TRABALHO/imagem-$3.txt" id
  docker image inspect "$imagem" > /dev/null 2>&1 || falhar "imagem $imagem não encontrada; verificação inconclusiva."
  id="$(docker create "$imagem")" || falhar "não foi possível criar container de $imagem."
  CONTAINERS+=("$id")
  docker export "$id" | tar -t > "$listagem" || falhar "não foi possível listar o sistema de arquivos de $imagem."
  grep -qx "app/$assembly" "$listagem" || falhar "imagem $imagem sem app/$assembly; verificação inconclusiva."
  if grep -i "$MODULO" "$listagem"; then
    falhar "imagem $imagem contém arquivos de $MODULO (acima)."
  fi
  # deps.json do host: o grafo de dependências distribuído também não pode citar o módulo.
  local deps="$TRABALHO/deps-$3.json"
  docker cp "$id:/app/${assembly%.dll}.deps.json" - | tar -xO > "$deps" \
    || falhar "imagem $imagem sem /app/${assembly%.dll}.deps.json; verificação inconclusiva."
  [ -s "$deps" ] || falhar "imagem $imagem: ${assembly%.dll}.deps.json vazio; verificação inconclusiva."
  if grep -n "$MODULO" "$deps"; then
    falhar "imagem $imagem: ${assembly%.dll}.deps.json menciona $MODULO."
  fi
  echo "SC-004 [imagem] OK: $imagem ($(wc -l < "$listagem") entradas) sem $MODULO."
}
verificar_imagem "$IMAGEM_API" App.Api.dll api
verificar_imagem "$IMAGEM_OPERATIONS" Platform.Operations.dll operations

echo "SC-004: distribuição verificada (fontes, publish e imagens sem $MODULO)."
