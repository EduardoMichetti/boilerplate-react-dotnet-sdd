#!/usr/bin/env bash
# Inicialização do banco e das identidades técnicas de UMA instalação.
# Executado pelo entrypoint oficial do PostgreSQL (/docker-entrypoint-initdb.d/) somente
# na primeira criação do volume. GRANTs por tabela NÃO ficam aqui: são emitidos pelas
# migrations (decisão G6; agendador: PermissoesAgendadorSessoes, data-model §10.5).
#
# Agendador (v2, D43): com LOGIN_AGENDADOR e SENHA_AGENDADOR, cria também o grupo
# <BANCO_APP>_agendador (NOLOGIN) e o login (IN ROLE <BANCO_APP>_agendador), com CONNECT no
# banco e USAGE nos esquemas — o mesmo resultado de bps-preparar-agendador.sh, que fica para
# clusters já existentes. Sem as duas variáveis, o cluster nasce como o da v1; só uma é erro.
set -euo pipefail

faltantes=()
for variavel in BANCO_APP SENHA_OWNER SENHA_RUNTIME LOGIN_OPERADOR_ACESSO SENHA_OPERADOR_ACESSO; do
    if [ -z "${!variavel:-}" ]; then
        faltantes+=("$variavel")
    fi
done
if [ "${#faltantes[@]}" -ne 0 ]; then
    # Somente os nomes das variáveis; nunca valores.
    echo "init-db: variáveis obrigatórias ausentes: ${faltantes[*]}" >&2
    exit 1
fi

if [ -n "${LOGIN_AGENDADOR:-}" ] && [ -n "${SENHA_AGENDADOR:-}" ]; then
    criar_agendador=true
elif [ -z "${LOGIN_AGENDADOR:-}" ] && [ -z "${SENHA_AGENDADOR:-}" ]; then
    criar_agendador=false
else
    echo "init-db: LOGIN_AGENDADOR e SENHA_AGENDADOR devem ser definidas juntas (ou nenhuma das duas)." >&2
    exit 1
fi

if ! [[ "$BANCO_APP" =~ ^[a-z][a-z0-9_]{0,40}$ ]]; then
    echo "init-db: BANCO_APP deve casar com ^[a-z][a-z0-9_]{0,40}$." >&2
    exit 1
fi
if ! [[ "$LOGIN_OPERADOR_ACESSO" =~ ^[a-z][a-z0-9_]{0,62}$ ]]; then
    echo "init-db: LOGIN_OPERADOR_ACESSO deve casar com ^[a-z][a-z0-9_]{0,62}$." >&2
    exit 1
fi

owner="${BANCO_APP}_owner"
runtime="${BANCO_APP}_runtime"
operador="${BANCO_APP}_operador"
agendador="${BANCO_APP}_agendador"
superusuario="${POSTGRES_USER:-postgres}"

if [ "$LOGIN_OPERADOR_ACESSO" = "$owner" ] || [ "$LOGIN_OPERADOR_ACESSO" = "$runtime" ] || [ "$LOGIN_OPERADOR_ACESSO" = "$operador" ] \
    || [ "$LOGIN_OPERADOR_ACESSO" = "$agendador" ]; then
    echo "init-db: LOGIN_OPERADOR_ACESSO deve ser um login individual distinto das roles técnicas." >&2
    exit 1
fi

login_agendador=""
if [ "$criar_agendador" = true ]; then
    login_agendador="$LOGIN_AGENDADOR"
    if ! [[ "$login_agendador" =~ ^[a-z][a-z0-9_]{0,62}$ ]]; then
        echo "init-db: LOGIN_AGENDADOR deve casar com ^[a-z][a-z0-9_]{0,62}$." >&2
        exit 1
    fi
    # Mesmas recusas de bps-preparar-agendador.sh: role técnica, superusuário, banco e o login do operador.
    for proibido in "$owner" "$runtime" "$operador" "$agendador" "$superusuario" "$BANCO_APP" postgres "$LOGIN_OPERADOR_ACESSO"; do
        if [ "$login_agendador" = "$proibido" ]; then
            echo "init-db: LOGIN_AGENDADOR deve ser um login individual distinto das roles técnicas e do login do operador." >&2
            exit 1
        fi
    done
fi

# Senhas são passadas como variáveis psql (:'var'), citadas pelo próprio psql; nunca ecoadas.
psql -v ON_ERROR_STOP=1 --username "$superusuario" --dbname "${POSTGRES_DB:-postgres}" \
    -v owner="$owner" -v runtime="$runtime" -v operador="$operador" \
    -v login_operador="$LOGIN_OPERADOR_ACESSO" -v banco="$BANCO_APP" \
    -v senha_owner="$SENHA_OWNER" -v senha_runtime="$SENHA_RUNTIME" \
    -v senha_operador="$SENHA_OPERADOR_ACESSO" \
    -v criar_agendador="$criar_agendador" -v agendador="$agendador" \
    -v login_agendador="$login_agendador" -v senha_agendador="${SENHA_AGENDADOR:-}" <<'SQL'
\set QUIET on
CREATE ROLE :"owner" WITH LOGIN PASSWORD :'senha_owner'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
CREATE ROLE :"runtime" WITH LOGIN PASSWORD :'senha_runtime'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
CREATE ROLE :"operador" WITH NOLOGIN
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
CREATE ROLE :"login_operador" WITH LOGIN PASSWORD :'senha_operador'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
    IN ROLE :"operador";
\if :criar_agendador
CREATE ROLE :"agendador" WITH NOLOGIN
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
CREATE ROLE :"login_agendador" WITH LOGIN PASSWORD :'senha_agendador'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
    IN ROLE :"agendador";
\endif

CREATE DATABASE :"banco" OWNER :"owner";
REVOKE ALL ON DATABASE :"banco" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"banco" TO :"owner", :"runtime", :"operador";
\if :criar_agendador
GRANT CONNECT ON DATABASE :"banco" TO :"agendador";
\endif

\connect :"banco"
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
CREATE SCHEMA foundation AUTHORIZATION :"owner";
CREATE SCHEMA access AUTHORIZATION :"owner";
GRANT USAGE ON SCHEMA foundation, access TO :"runtime", :"operador";
\if :criar_agendador
GRANT USAGE ON SCHEMA foundation, access TO :"agendador";
\endif
SQL

if [ "$criar_agendador" = true ]; then
    echo "init-db: banco, identidades técnicas e agendador da instalação criados."
else
    echo "init-db: banco e identidades técnicas da instalação criados (sem o agendador: use bps-preparar-agendador.sh antes da migration v2)."
fi
