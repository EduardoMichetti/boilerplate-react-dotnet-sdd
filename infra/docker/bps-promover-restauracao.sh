#!/usr/bin/env bash
# Promove o banco de preparo <BANCO_APP>_restauracao a <BANCO_APP> depois de validar o alvo
# (D49, operations §10.5).
#
# Uso, como superusuário dentro do container PostgreSQL de destino:
#   docker exec <container> bps-promover-restauracao.sh <IdTenant> <IdAmbiente> [--substituir]
#
# Os dois ids vêm do registro da instalação fora da VPS. Ordem, sem efeito parcial:
#   1. marcador foundation.identidade_banco do preparo diferente dos argumentos (ou ilegível)
#      → apaga o preparo e sai com ALVO_DIVERGENTE (ou MARCADOR_AUSENTE); destino intacto;
#   2. destino com tabelas sem --substituir → DESTINO_NAO_VAZIO; conexões no destino → DESTINO_EM_USO
#      (o preparo é mantido nos dois casos);
#   3. aplica bps-reaplicar-privilegios.sql no preparo (a cópia vem sem ACL);
#   4. numa transação: renomeia o destino para <BANCO_APP>_anterior_<AAAAMMDDTHHMMSSZ> (UTC) e o preparo
#      para <BANCO_APP>. O banco anterior só é apagado à mão, depois da liberação (D47).
# Saída só com nomes de banco e resultado, nunca senha; código não zero em qualquer falha.
set -euo pipefail

PRIVILEGIOS="/usr/local/share/bps/bps-reaplicar-privilegios.sql"
UUID='^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$'

falhar() {
  echo "bps-promover-restauracao: FALHA $1${2:+: $2}" >&2
  exit 1
}

if [ "$#" -lt 2 ] || [ "$#" -gt 3 ] || { [ "$#" -eq 3 ] && [ "$3" != "--substituir" ]; }; then
  falhar USO "bps-promover-restauracao.sh <IdTenant> <IdAmbiente> [--substituir]"
fi
[[ "$1" =~ $UUID ]] || falhar ARGUMENTO_INVALIDO "IdTenant deve ser um UUID"
[[ "$2" =~ $UUID ]] || falhar ARGUMENTO_INVALIDO "IdAmbiente deve ser um UUID"
[[ "${BANCO_APP:-}" =~ ^[a-z][a-z0-9_]{0,40}$ ]] || falhar BANCO_APP_INVALIDO "BANCO_APP deve casar com ^[a-z][a-z0-9_]{0,40}$"
[ -r "$PRIVILEGIOS" ] || falhar PRIVILEGIOS_AUSENTES "$PRIVILEGIOS"

esperado="$(tr '[:upper:]' '[:lower:]' <<< "$1|$2")"
substituir=0
[ "$#" -eq 3 ] && substituir=1

destino="$BANCO_APP"
preparo="${BANCO_APP}_restauracao"
anterior="${BANCO_APP}_anterior_$(date -u +%Y%m%dT%H%M%SZ)"
# Nome maior que NAMEDATALEN-1 seria truncado em silêncio pelo PostgreSQL.
[ "${#anterior}" -le 63 ] || falhar NOME_ANTERIOR_LONGO "$anterior excede 63 caracteres"

psql_super() {
  psql -X -q -v ON_ERROR_STOP=1 -U "${POSTGRES_USER:-postgres}" "$@"
}

contar() {
  local banco="$1" consulta="$2"
  shift 2
  psql_super -d "$banco" -tA "$@" <<< "$consulta"
}

conexoes() {
  contar postgres "SELECT count(*) FROM pg_stat_activity WHERE datname = :'nome' AND pid <> pg_backend_pid();" -v nome="$1"
}

existe_banco() {
  contar postgres "SELECT count(*) FROM pg_database WHERE datname = :'nome';" -v nome="$1"
}

apagar_preparo() {
  psql_super -d postgres -v preparo="$preparo" <<< 'DROP DATABASE :"preparo";' \
    || falhar PREPARO_NAO_APAGADO "$preparo (remova-o à mão; o destino não foi alterado)"
}

# --- 1. Preparo e marcador -------------------------------------------------------------------
[ "$(existe_banco "$preparo")" = "1" ] || falhar PREPARO_AUSENTE "$preparo não existe (bps-preparar-restauracao.sh e restauração antes)"
[ "$(conexoes "$preparo")" = "0" ] || falhar PREPARO_EM_USO "$preparo tem conexões abertas (restauração em andamento?)"
[ "$(existe_banco "$anterior")" = "0" ] || falhar ANTERIOR_EXISTENTE "$anterior já existe; tente de novo em um segundo"

set +e
marcador="$(psql_super -d "$preparo" -tA 2> /dev/null <<'SQL'
SELECT lower("IdTenant"::text) || '|' || lower("IdAmbiente"::text) FROM foundation.identidade_banco;
SQL
)"
leitura=$?
set -e

if [ "$leitura" -ne 0 ] || [ -z "$marcador" ] || [ "$(wc -l <<< "$marcador")" -ne 1 ]; then
  apagar_preparo
  falhar MARCADOR_AUSENTE "$preparo sem marcador único em foundation.identidade_banco; preparo apagado, destino intacto"
fi
if [ "$marcador" != "$esperado" ]; then
  apagar_preparo
  falhar ALVO_DIVERGENTE "a cópia é de outra empresa ou ambiente; preparo apagado, destino intacto"
fi

# --- 2. Destino ------------------------------------------------------------------------------
destino_existe="$(existe_banco "$destino")"
if [ "$destino_existe" = "1" ]; then
  tabelas="$(contar "$destino" "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
    WHERE c.relkind IN ('r', 'p', 'v', 'm', 'f')
      AND n.nspname NOT IN ('pg_catalog', 'information_schema')
      AND n.nspname NOT LIKE 'pg\_toast%' AND n.nspname NOT LIKE 'pg\_temp%';")"
  if [ "$tabelas" != "0" ] && [ "$substituir" -ne 1 ]; then
    falhar DESTINO_NAO_VAZIO "$destino tem tabelas; use --substituir para preservá-lo como banco anterior"
  fi
  [ "$(conexoes "$destino")" = "0" ] || falhar DESTINO_EM_USO "$destino tem conexões abertas; pare api e jobs antes"
fi

# --- 3. Privilégios da versão no preparo -----------------------------------------------------
psql_super -d "$preparo" -v banco_alvo="$preparo" -v owner="${BANCO_APP}_owner" \
  -v runtime="${BANCO_APP}_runtime" -v operador="${BANCO_APP}_operador" \
  -v agendador="${BANCO_APP}_agendador" -f "$PRIVILEGIOS" \
  || falhar PRIVILEGIOS_FALHARAM "$preparo mantido; destino intacto"

# --- 4. Troca atômica dos nomes --------------------------------------------------------------
set +e
if [ "$destino_existe" = "1" ]; then
  erro="$(psql_super -d postgres -v destino="$destino" -v anterior="$anterior" -v preparo="$preparo" 2>&1 <<'SQL'
BEGIN;
ALTER DATABASE :"destino" RENAME TO :"anterior";
ALTER DATABASE :"preparo" RENAME TO :"destino";
COMMIT;
SQL
)"
else
  erro="$(psql_super -d postgres -v destino="$destino" -v preparo="$preparo" 2>&1 <<< 'ALTER DATABASE :"preparo" RENAME TO :"destino";')"
fi
troca=$?
set -e

if [ "$troca" -ne 0 ]; then
  if grep -q "being accessed by other users" <<< "$erro"; then
    falhar DESTINO_EM_USO "conexão aberta durante a troca; nada foi renomeado"
  fi
  falhar PROMOCAO_FALHOU "nada foi renomeado; $preparo mantido"
fi

if [ "$destino_existe" = "1" ]; then
  echo "OK $preparo promovido a $destino; banco anterior preservado como $anterior"
else
  echo "OK $preparo promovido a $destino"
fi
