#!/usr/bin/env bash
# Cria o banco de preparo <BANCO_APP>_restauracao, vazio e de dono <BANCO_APP>_owner (D49, operations §10.5).
#
# Uso, como superusuário dentro do container PostgreSQL de destino:
#   docker exec <container> bps-preparar-restauracao.sh
#
# Depois: restauração do Dokploy no banco <BANCO_APP>_restauracao com o usuário <BANCO_APP>_owner e
# bps-promover-restauracao.sh. Recusa se o preparo já existir (PREPARO_EXISTENTE). Ninguém além do owner
# conecta ao preparo até a promoção (CONNECT revogado de PUBLIC). Saída sem senha; não zero em falha.
set -euo pipefail

falhar() {
  echo "bps-preparar-restauracao: FALHA $1${2:+: $2}" >&2
  exit 1
}

[ "$#" -eq 0 ] || falhar USO "sem argumentos (o banco vem de BANCO_APP)"
[[ "${BANCO_APP:-}" =~ ^[a-z][a-z0-9_]{0,40}$ ]] || falhar BANCO_APP_INVALIDO "BANCO_APP deve casar com ^[a-z][a-z0-9_]{0,40}$"

owner="${BANCO_APP}_owner"
preparo="${BANCO_APP}_restauracao"

psql_super() {
  psql -X -q -v ON_ERROR_STOP=1 -U "${POSTGRES_USER:-postgres}" "$@"
}

existe_role="$(psql_super -d postgres -tA -v nome="$owner" <<'SQL'
SELECT count(*) FROM pg_roles WHERE rolname = :'nome';
SQL
)" || falhar CONSULTA_FALHOU
[ "$existe_role" = "1" ] || falhar ROLE_AUSENTE "$owner (crie a instalação pelo init-db.sh antes)"

existe_preparo="$(psql_super -d postgres -tA -v nome="$preparo" <<'SQL'
SELECT count(*) FROM pg_database WHERE datname = :'nome';
SQL
)" || falhar CONSULTA_FALHOU
[ "$existe_preparo" = "0" ] || falhar PREPARO_EXISTENTE "$preparo já existe; promova-o ou remova-o antes"

psql_super -d postgres -v preparo="$preparo" -v owner="$owner" <<'SQL' || falhar CRIACAO_FALHOU "$preparo"
CREATE DATABASE :"preparo" OWNER :"owner";
REVOKE ALL ON DATABASE :"preparo" FROM PUBLIC;
SQL

psql_super -d "$preparo" <<'SQL' || falhar CRIACAO_FALHOU "$preparo (esquema public)"
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
SQL

echo "OK $preparo criado vazio (dono $owner); restaure a cópia nele com o usuário $owner"
