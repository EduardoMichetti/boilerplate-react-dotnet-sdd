#!/usr/bin/env bash
# Grupo <BANCO_APP>_agendador e login individual do agendador de "sessao limpar" (D43, operations §10.5).
#
# Uso, como superusuário dentro do container PostgreSQL da empresa, ANTES da migration que concede
# privilégios ao agendador (v2) e antes da pausa da atualização (roles são do cluster, não da cópia):
#   docker exec -it <container> bps-preparar-agendador.sh <login>      (pede a senha sem eco)
#   docker exec -i  <container> bps-preparar-agendador.sh <login> < arquivo-com-uma-linha
#
# Idempotente: cria <BANCO_APP>_agendador (NOLOGIN) e o login (IN ROLE <BANCO_APP>_agendador) se não
# existirem, atualiza a senha se o login já for do agendador, concede CONNECT no banco e USAGE nos
# esquemas. Recusa login fora de ^[a-z][a-z0-9_]{0,62}$, igual a role técnica, ao superusuário ou ao
# login do operador, membro de <BANCO_APP>_operador ou role existente que não seja do agendador.
# A senha só chega pela entrada padrão (nunca por argumento ou variável) e nunca é impressa.
set -euo pipefail

falhar() {
  echo "bps-preparar-agendador: FALHA $1${2:+: $2}" >&2
  exit 1
}

[ "$#" -eq 1 ] || falhar USO "bps-preparar-agendador.sh <login> (senha pela entrada padrão)"
login="$1"
[[ "${BANCO_APP:-}" =~ ^[a-z][a-z0-9_]{0,40}$ ]] || falhar BANCO_APP_INVALIDO "BANCO_APP deve casar com ^[a-z][a-z0-9_]{0,40}$"
[[ "$login" =~ ^[a-z][a-z0-9_]{0,62}$ ]] || falhar LOGIN_INVALIDO "o login deve casar com ^[a-z][a-z0-9_]{0,62}$"

owner="${BANCO_APP}_owner"
runtime="${BANCO_APP}_runtime"
operador="${BANCO_APP}_operador"
agendador="${BANCO_APP}_agendador"
superusuario="${POSTGRES_USER:-postgres}"

for proibido in "$owner" "$runtime" "$operador" "$agendador" "$superusuario" "$BANCO_APP" postgres; do
  [ "$login" != "$proibido" ] || falhar LOGIN_PROIBIDO "$login é uma role técnica da instalação"
done
if [ -n "${LOGIN_OPERADOR_ACESSO:-}" ] && [ "$login" = "$LOGIN_OPERADOR_ACESSO" ]; then
  falhar LOGIN_PROIBIDO "$login é o login do operador de acesso"
fi

psql_super() {
  psql -X -q -v ON_ERROR_STOP=1 -U "$superusuario" "$@"
}

# Estado atual do login: ausente | agendador | operador | outra.
situacao="$(psql_super -d postgres -tA -v login="$login" -v agendador="$agendador" -v operador="$operador" <<'SQL'
SELECT CASE
         WHEN NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'login') THEN 'ausente'
         WHEN EXISTS (SELECT 1 FROM pg_roles u JOIN pg_roles g ON g.rolname = :'operador'
                       WHERE u.rolname = :'login' AND pg_has_role(u.oid, g.oid, 'MEMBER')) THEN 'operador'
         WHEN EXISTS (SELECT 1 FROM pg_roles u JOIN pg_roles g ON g.rolname = :'agendador'
                       WHERE u.rolname = :'login' AND NOT u.rolsuper AND pg_has_role(u.oid, g.oid, 'MEMBER')) THEN 'agendador'
         ELSE 'outra'
       END;
SQL
)" || falhar CONSULTA_FALHOU
case "$situacao" in
  ausente | agendador) ;;
  operador) falhar LOGIN_PROIBIDO "$login é membro de $operador" ;;
  *) falhar LOGIN_EXISTENTE "$login já existe e não é login do agendador" ;;
esac

# Senha pela entrada padrão: prompt sem eco em TTY; uma linha com entrada redirecionada.
if [ -t 0 ]; then
  read -r -s -p "Senha do login $login: " senha
  echo >&2
  read -r -s -p "Repita a senha: " repeticao
  echo >&2
  [ "$senha" = "$repeticao" ] || falhar SENHA_DIVERGENTE
else
  IFS= read -r senha || [ -n "${senha:-}" ] || falhar SENHA_AUSENTE "envie a senha em uma linha pela entrada padrão"
fi
[ -n "$senha" ] || falhar SENHA_AUSENTE

# A senha vai ao psql pelo ambiente só deste processo (\getenv), nunca pela linha de comando.
BPS_SENHA_AGENDADOR="$senha" psql_super -d postgres -v login="$login" -v agendador="$agendador" -v banco="$BANCO_APP" <<'SQL' \
  || falhar CRIACAO_FALHOU "$login"
\getenv senha BPS_SENHA_AGENDADOR
SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'agendador') AS criar_grupo \gset
\if :criar_grupo
CREATE ROLE :"agendador" WITH NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
\endif
SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'login') AS criar_login \gset
\if :criar_login
CREATE ROLE :"login" WITH LOGIN PASSWORD :'senha' NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
    IN ROLE :"agendador";
\else
ALTER ROLE :"login" WITH PASSWORD :'senha';
\endif
GRANT CONNECT ON DATABASE :"banco" TO :"agendador";
SQL
unset senha repeticao

psql_super -d "$BANCO_APP" -v agendador="$agendador" <<'SQL' || falhar CRIACAO_FALHOU "USAGE em $BANCO_APP"
GRANT USAGE ON SCHEMA foundation, access TO :"agendador";
SQL

echo "OK $agendador e login $login prontos (CONNECT em $BANCO_APP, USAGE em foundation e access)"
