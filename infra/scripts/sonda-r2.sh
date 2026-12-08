#!/usr/bin/env bash
# Sonda do token R2 de uma empresa (preparacao-ambiente.md §6.3; D48).
#
# O botão Test da Destination do Dokploy só LISTA o bucket. Esta sonda prova o resto, com o token
# da empresa:
#   1. grava, lista e apaga um arquivo de teste no bucket PRÓPRIO (a retenção do Dokploy apaga);
#   2. é NEGADA (403) ao listar o bucket da OUTRA empresa (isolamento entre empresas).
#
# Uso (no terminal da VPS, root@…; copie o arquivo do PC com scp):
#   bash sonda-r2.sh <bucket-proprio> <bucket-da-outra-empresa>
#   ex.: bash sonda-r2.sh bps-hml-a-copias bps-hml-b-copias   # com o token de A
#
# Pede o Account ID, a Access Key ID e a Secret Access Key do token (a Secret sem eco). As chaves
# vão para o container rclone descartável por variável de ambiente (nunca por argumento) e não
# são gravadas em disco nem impressas.
#
# Saída: "OK <etapa>" a cada prova e "SONDA APROVADA" no fim (código 0); "FALHA <motivo>" e
# código 1 na primeira prova que não passar. Resultado inconclusivo nunca aprova.
set -uo pipefail

IMAGEM_RCLONE="${IMAGEM_RCLONE:-rclone/rclone:1.76.0}"
PASTA_TESTE="teste-sonda"

falhar() {
  echo "FALHA $*" >&2
  exit 1
}
ok() { echo "OK $*"; }

[ $# -eq 2 ] || falhar "uso: bash sonda-r2.sh <bucket-proprio> <bucket-da-outra-empresa>"
proprio="$1"
outro="$2"
for bucket in "$proprio" "$outro"; do
  [[ "$bucket" =~ ^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$ ]] || falhar "nome de bucket inválido: $bucket"
done
[ "$proprio" != "$outro" ] || falhar "os dois buckets são iguais"
command -v docker >/dev/null 2>&1 || falhar "docker não encontrado (rode no terminal da VPS, não no PC)"

# Lê um valor, remove espaços/tabulações coladas junto e confere o tamanho esperado.
ler_chave() {
  local rotulo="$1" tamanho="$2" oculto="$3" valor
  if [ "$oculto" = "sim" ]; then
    read -rsp "$rotulo: " valor
    echo >&2
  else
    read -rp "$rotulo: " valor
  fi
  valor="${valor//[[:space:]]/}"
  [[ "$valor" =~ ^[0-9a-fA-F]{$tamanho}$ ]] ||
    falhar "$rotulo deve ter $tamanho caracteres hexadecimais (recebidos ${#valor}). Confira no Bitwarden; o \"Token value\" do R2 não é usado aqui"
  printf '%s' "$valor"
}

conta="$(ler_chave 'Account ID do R2' 32 nao)" || exit 1
RCLONE_CONFIG_R2_ACCESS_KEY_ID="$(ler_chave "Access Key ID do token de $proprio" 32 nao)" || exit 1
RCLONE_CONFIG_R2_SECRET_ACCESS_KEY="$(ler_chave "Secret Access Key do token de $proprio" 64 sim)" || exit 1

export RCLONE_CONFIG_R2_TYPE=s3
export RCLONE_CONFIG_R2_PROVIDER=Cloudflare
export RCLONE_CONFIG_R2_REGION=auto
export RCLONE_CONFIG_R2_NO_CHECK_BUCKET=true
export RCLONE_CONFIG_R2_ENDPOINT="https://${conta}.r2.cloudflarestorage.com"
export RCLONE_CONFIG_R2_ACCESS_KEY_ID RCLONE_CONFIG_R2_SECRET_ACCESS_KEY

ERROS="$(mktemp)"
trap 'rm -f "$ERROS"' EXIT

r2() {
  docker run --rm -i \
    -e RCLONE_CONFIG_R2_TYPE -e RCLONE_CONFIG_R2_PROVIDER -e RCLONE_CONFIG_R2_REGION \
    -e RCLONE_CONFIG_R2_NO_CHECK_BUCKET -e RCLONE_CONFIG_R2_ENDPOINT \
    -e RCLONE_CONFIG_R2_ACCESS_KEY_ID -e RCLONE_CONFIG_R2_SECRET_ACCESS_KEY \
    "$IMAGEM_RCLONE" "$@" 2>"$ERROS"
}

# Mostra só a linha de erro mais útil do rclone (sem chaves: o rclone não as imprime).
motivo() {
  grep -m1 -oiE '(AccessDenied|SignatureDoesNotMatch|InvalidAccessKeyId|NoSuchBucket|Forbidden|40[0-9])[^"]{0,80}' "$ERROS" ||
    tail -n1 "$ERROS" | cut -c1-160
}

versao="$(r2 version | head -1)" || falhar "não foi possível rodar $IMAGEM_RCLONE: $(motivo)"
ok "rclone ($versao)"

arquivo="sonda-$(date -u +%Y%m%dT%H%M%SZ).txt"
destino="r2:${proprio}/${PASTA_TESTE}/${arquivo}"

echo "sonda $(date -u +%FT%TZ)" | r2 rcat "$destino" || falhar "GRAVA no bucket $proprio: $(motivo)"
ok "GRAVA em $proprio"

listagem="$(r2 lsf "r2:${proprio}/${PASTA_TESTE}/")" || falhar "LISTA no bucket $proprio: $(motivo)"
grep -qxF "$arquivo" <<<"$listagem" || falhar "LISTA no bucket $proprio: arquivo de teste não apareceu"
ok "LISTA em $proprio"

r2 deletefile "$destino" || falhar "APAGA no bucket $proprio: $(motivo) (apague à mão ${PASTA_TESTE}/${arquivo})"
ok "APAGA em $proprio"

listagem="$(r2 lsf "r2:${proprio}/${PASTA_TESTE}/")" || falhar "conferência da remoção em $proprio: $(motivo)"
! grep -qxF "$arquivo" <<<"$listagem" || falhar "o arquivo de teste continua em $proprio"
ok "APAGADO em $proprio"

if r2 lsf "r2:${outro}/" >/dev/null; then
  falhar "ISOLAMENTO: o token de $proprio LISTOU o bucket $outro (restrinja o token a um bucket só)"
fi
grep -qiE 'AccessDenied|Forbidden|403' "$ERROS" ||
  falhar "ISOLAMENTO inconclusivo: o acesso a $outro falhou sem 403 ($(motivo))"
ok "NEGADO em $outro (403)"

echo "SONDA APROVADA: token de $proprio grava, lista e apaga no próprio bucket e é negado em $outro"
