#!/usr/bin/env bash
# "Impressão" do banco da instalação para provar que um ensaio não alterou a outra empresa
# (D49, SC-007, operations §10.5): contagem por tabela da aplicação e maior RegistradaEm/CriadoEm.
#
# Uso, como superusuário dentro do container PostgreSQL da empresa:
#   docker exec <container> bps-impressao-banco.sh > impressao-antes.txt
#   (depois do ensaio) docker exec <container> bps-impressao-banco.sh > impressao-depois.txt
#   diff impressao-antes.txt impressao-depois.txt
#
# Somente leitura (transação READ ONLY). Uma linha por tabela dos esquemas foundation e access, em ordem:
#   <esquema>.<tabela>|<contagem>|<maior RegistradaEm ou CriadoEm, vazio se a tabela não tiver>
# Sem conteúdo de linhas, email, nome ou senha.
set -euo pipefail

falhar() {
  echo "bps-impressao-banco: FALHA $1${2:+: $2}" >&2
  exit 1
}

[ "$#" -eq 0 ] || falhar USO "sem argumentos (o banco vem de BANCO_APP)"
[[ "${BANCO_APP:-}" =~ ^[a-z][a-z0-9_]{0,40}$ ]] || falhar BANCO_APP_INVALIDO "BANCO_APP deve casar com ^[a-z][a-z0-9_]{0,40}$"

psql -X -q -v ON_ERROR_STOP=1 -U "${POSTGRES_USER:-postgres}" -d "$BANCO_APP" -tA <<'SQL' || falhar LEITURA_FALHOU "$BANCO_APP"
BEGIN TRANSACTION READ ONLY;
SELECT format(
         'SELECT %L || ''|'' || count(*) || ''|'' || COALESCE(to_char(max(%s) AT TIME ZONE ''UTC'', ''YYYY-MM-DD"T"HH24:MI:SS.US"Z"''), '''') FROM %I.%I',
         t.table_schema || '.' || t.table_name,
         COALESCE(
           (SELECT quote_ident(c.column_name) FROM information_schema.columns c
             WHERE c.table_schema = t.table_schema AND c.table_name = t.table_name
               AND c.column_name IN ('RegistradaEm', 'CriadoEm')
             ORDER BY c.column_name DESC LIMIT 1),
           'NULL::timestamptz'),
         t.table_schema, t.table_name)
  FROM information_schema.tables t
 WHERE t.table_schema IN ('foundation', 'access') AND t.table_type = 'BASE TABLE'
 ORDER BY t.table_schema, t.table_name
\gexec
COMMIT;
SQL
