#!/usr/bin/env bash
# Verificação automatizada da restauração com validação do alvo (T236; D49; operations §10.5).
#
# Reproduz, com imagens locais e dados sintéticos, o caminho da restauração no Dokploy:
#   1. origem bps-postgres + migrations + dados sintéticos pelo host operacional;
#   2. cópia com o MESMO comando do backup do Dokploy (pg_dump -Fc --no-acl --no-owner | gzip);
#   3. destino bps-postgres limpo, banco de preparo (bps-preparar-restauracao.sh) e restauração
#      com o MESMO pg_restore do Dokploy;
#   4. promoção com a identidade de B → ALVO_DIVERGENTE (preparo apagado, destino sem tabelas);
#      com a de A → sucesso; destino com tabelas sem --substituir → DESTINO_NAO_VAZIO;
#      --substituir com conexão aberta → DESTINO_EM_USO; --substituir sem conexão → sucesso;
#   5. privilégios do banco restaurado iguais aos de um banco recém-migrado
#      (information_schema.role_table_grants/role_column_grants e ACL de esquemas e do banco);
#   6. migrations da mesma versão sem efeito e API do destino pronta.
#
# v2 (T257; D43; data-model §10.4–§10.5): a origem é uma instalação nova da v2 (o init cria o grupo e o
# login do agendador e a migration concede os privilégios dele). O destino nasce SEM o agendador, como um
# cluster criado antes da v2: a promoção sem o passo privilegiado falha (PRIVILEGIOS_FALHARAM, preparo
# mantido); bps-preparar-agendador.sh recusa role técnica, o login do operador e membro de
# <banco>_operador sem criar nada, cria o grupo e o login com a senha por pipe e é idempotente (a segunda
# execução troca a senha); a promoção então passa, os privilégios do agendador ficam iguais aos da origem
# e o login do agendador executa "sessao limpar" no banco restaurado com papelExecutor Agendador.
#
# Uso (na raiz do repositório, com as quatro imagens já construídas):
#   infra/scripts/verificar-restauracao.sh <imagem-postgres> <imagem-migrations> <imagem-operations> <imagem-api>
# No Git Bash (Windows), aponte TMPDIR para um caminho C:/... (o docker do Windows não enxerga /tmp).
#
# Saída: somente "OK <etapa>" ou "FALHA <código>". Segredos são gerados nesta execução, vão para os
# containers por arquivo de ambiente privado e nunca são impressos. Verificação inconclusiva nunca aprova.
set -euo pipefail
export MSYS_NO_PATHCONV=1

ok() { echo "OK $*"; }

TRABALHO=""
LOG=""
falhar() {
  echo "FALHA $*" >&2
  if [ -n "$LOG" ] && [ -s "$LOG" ]; then
    echo "--- últimas linhas do log de execução ---" >&2
    tail -n 60 "$LOG" >&2
  fi
  exit 1
}

[ "$#" -eq 4 ] || falhar "USO: $0 <imagem-postgres> <imagem-migrations> <imagem-operations> <imagem-api>"
IMAGEM_POSTGRES="$1"
IMAGEM_MIGRATIONS="$2"
IMAGEM_OPERATIONS="$3"
IMAGEM_API="$4"

for imagem in "$IMAGEM_POSTGRES" "$IMAGEM_MIGRATIONS" "$IMAGEM_OPERATIONS" "$IMAGEM_API"; do
  docker image inspect "$imagem" > /dev/null 2>&1 || falhar "IMAGEM_AUSENTE $imagem"
done

hex() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }
uuid() {
  local h
  h="$(hex 16)"
  printf '%s-%s-4%s-%x%s-%s\n' "${h:0:8}" "${h:8:4}" "${h:13:3}" $(( (0x${h:16:1} & 0x3) | 0x8 )) "${h:17:3}" "${h:20:12}"
}

SUFIXO="$(hex 4)"
REDE="bps-restauracao-$SUFIXO"
ORIGEM="bps-restauracao-origem-$SUFIXO"
DESTINO="bps-restauracao-destino-$SUFIXO"
API="bps-restauracao-api-$SUFIXO"
TRABALHO="$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/restauracao.XXXXXX")"
LOG="$TRABALHO/execucao.log"
: > "$LOG"

limpar() {
  docker rm -f "$API" "$ORIGEM" "$DESTINO" > /dev/null 2>&1 || true
  docker network rm "$REDE" > /dev/null 2>&1 || true
  rm -rf "$TRABALHO"
}
trap limpar EXIT

# Instalação A (a restaurada) e B (só a identidade, para provar a recusa do alvo errado).
BANCO="appdb_rest"
LOGIN_OPERADOR="appdb_rest_op_ci"
LOGIN_AGENDADOR="appdb_rest_agendador_1"
GRUPO_AGENDADOR="${BANCO}_agendador"
ID_TENANT_A="$(uuid)"
ID_AMBIENTE_A="$(uuid)"
ID_TENANT_B="$(uuid)"
ID_AMBIENTE_B="$(uuid)"

umask 077

# Arquivo de ambiente do PostgreSQL; origem e destino com segredos próprios. Com "agendador", o init da
# instalação nova (v2) também cria o grupo e o login do agendador; sem, o cluster nasce como o da v1.
escrever_env_postgres() {
  local arquivo="$1" agendador="${2:-}"
  {
    echo "POSTGRES_USER=postgres"
    echo "POSTGRES_DB=postgres"
    echo "POSTGRES_PASSWORD=$(hex 24)"
    echo "BANCO_APP=$BANCO"
    echo "SENHA_OWNER=$(hex 24)"
    echo "SENHA_RUNTIME=$(hex 24)"
    echo "LOGIN_OPERADOR_ACESSO=$LOGIN_OPERADOR"
    echo "SENHA_OPERADOR_ACESSO=$(hex 24)"
    if [ "$agendador" = "agendador" ]; then
      echo "LOGIN_AGENDADOR=$LOGIN_AGENDADOR"
      echo "SENHA_AGENDADOR=$(hex 24)"
    fi
  } > "$arquivo"
}

valor_env() { sed -n "s/^$2=//p" "$1"; }

# Arquivo de ambiente de um host .NET da instalação A apontando para <container>.
escrever_env_host() {
  local arquivo="$1" container="$2" usuario="$3" senha="$4" estado="$5"
  {
    echo "CodigoAplicacao=boilerplate-restauracao"
    echo "IdTenant=$ID_TENANT_A"
    echo "IdAmbiente=$ID_AMBIENTE_A"
    echo "NomeExibicaoTenant=Instalacao A (restauracao)"
    echo "EstadoTenant=$estado"
    echo "StringsConexao__BancoApp=Host=$container;Port=5432;Database=$BANCO;Username=$usuario;Password=$senha"
  } > "$arquivo"
}

subir_postgres() {
  local container="$1" env="$2"
  docker run -d --name "$container" --network "$REDE" --env-file "$env" "$IMAGEM_POSTGRES" >> "$LOG" 2>&1 \
    || falhar "POSTGRES_NAO_INICIOU $container"
  # TCP só responde depois do init (o servidor temporário do init escuta apenas no socket local).
  for _ in $(seq 1 90); do
    if docker exec "$container" pg_isready -h 127.0.0.1 -U postgres -q > /dev/null 2>&1; then
      return 0
    fi
    sleep 1
  done
  docker logs "$container" >> "$LOG" 2>&1 || true
  falhar "POSTGRES_INDISPONIVEL $container"
}

sql() {
  local container="$1" usuario="$2" banco="$3" comando="$4"
  docker exec "$container" psql -X -v ON_ERROR_STOP=1 -U "$usuario" -d "$banco" -tAc "$comando" 2>> "$LOG"
}

migrar() {
  local container="$1" env_postgres="$2" permitir_vazio="$3" env="$TRABALHO/migrations-$1.env"
  escrever_env_host "$env" "$container" "${BANCO}_owner" "$(valor_env "$env_postgres" SENHA_OWNER)" Inativo
  echo "Migracoes__PermitirInicializarBancoVazio=$permitir_vazio" >> "$env"
  docker run --rm --network "$REDE" --env-file "$env" "$IMAGEM_MIGRATIONS" \
    dotnet ef database update --no-build --configuration Release --project Platform.Infrastructure \
    --startup-project App.Api --context AcessoTenantDbContext -- \
    --tenant-id "$ID_TENANT_A" --environment-id "$ID_AMBIENTE_A" >> "$LOG" 2>&1
}

operacao() {
  local env="$1"
  shift
  docker run --rm -i --network "$REDE" --env-file "$env" "$IMAGEM_OPERATIONS" "$@" 2>> "$LOG"
}

privilegios() {
  local container="$1"
  sql "$container" "${BANCO}_owner" "$BANCO" "
    SELECT 'tabela|' || grantee || '|' || table_schema || '.' || table_name || '|' || privilege_type
      FROM information_schema.role_table_grants WHERE table_schema IN ('access', 'foundation')
    UNION ALL
    SELECT 'coluna|' || grantee || '|' || table_schema || '.' || table_name || '.' || column_name || '|' || privilege_type
      FROM information_schema.role_column_grants WHERE table_schema IN ('access', 'foundation')
    UNION ALL
    SELECT 'esquema|' || COALESCE(NULLIF(a.grantee, 0)::regrole::text, 'PUBLIC') || '|' || n.nspname || '|' || a.privilege_type
      FROM pg_namespace n CROSS JOIN LATERAL aclexplode(n.nspacl) a WHERE n.nspname IN ('access', 'foundation', 'public')
    UNION ALL
    SELECT 'banco|' || COALESCE(NULLIF(a.grantee, 0)::regrole::text, 'PUBLIC') || '|' || a.privilege_type
      FROM pg_database d CROSS JOIN LATERAL aclexplode(d.datacl) a WHERE d.datname = current_database()
    ORDER BY 1"
}

conferir_privilegios() {
  local etapa="$1"
  privilegios "$DESTINO" > "$TRABALHO/privilegios-destino.txt" || falhar "PRIVILEGIOS_ILEGIVEIS $etapa"
  [ -s "$TRABALHO/privilegios-destino.txt" ] || falhar "PRIVILEGIOS_VAZIOS $etapa"
  if ! diff "$TRABALHO/privilegios-origem.txt" "$TRABALHO/privilegios-destino.txt" >> "$LOG" 2>&1; then
    falhar "PRIVILEGIOS_DIVERGENTES $etapa"
  fi
  ok "privilégios do banco restaurado iguais aos de um banco recém-migrado ($etapa)"
}

tabelas_no_destino() {
  sql "$DESTINO" postgres "$BANCO" \
    "SELECT count(*) FROM information_schema.tables WHERE table_schema IN ('access', 'foundation')"
}

banco_existe() {
  sql "$DESTINO" postgres postgres "SELECT count(*) FROM pg_database WHERE datname = '$1'"
}

marcador_destino() {
  sql "$DESTINO" postgres "$BANCO" \
    "SELECT \"IdTenant\" || '|' || \"IdAmbiente\" FROM foundation.identidade_banco"
}

preparar_e_restaurar() {
  docker exec "$DESTINO" bps-preparar-restauracao.sh >> "$LOG" 2>&1 || falhar "PREPARAR_RESTAURACAO"
  [ "$(banco_existe "${BANCO}_restauracao")" = "1" ] || falhar "PREPARO_AUSENTE"
  gunzip -c "$TRABALHO/copia.sql.gz" \
    | docker exec -i "$DESTINO" pg_restore -U "${BANCO}_owner" -d "${BANCO}_restauracao" -O --clean --if-exists >> "$LOG" 2>&1 \
    || falhar "PG_RESTORE"
}

SAIDA_PROMOCAO=""
CODIGO_PROMOCAO=0
promover() {
  set +e
  SAIDA_PROMOCAO="$(docker exec "$DESTINO" bps-promover-restauracao.sh "$@" 2>&1)"
  CODIGO_PROMOCAO=$?
  set -e
  echo "$SAIDA_PROMOCAO" >> "$LOG"
}

exigir_recusa() {
  local codigo="$1"
  [ "$CODIGO_PROMOCAO" -ne 0 ] || falhar "PROMOCAO_ACEITA_SEM_$codigo"
  grep -q "$codigo" <<< "$SAIDA_PROMOCAO" || falhar "CODIGO_ESPERADO_$codigo"
}

# Passo privilegiado no destino, com a senha em uma linha pela entrada padrão (nunca em argumento).
SAIDA_AGENDADOR=""
CODIGO_AGENDADOR=0
preparar_agendador() {
  local login="$1" senha="$2"
  set +e
  SAIDA_AGENDADOR="$(printf '%s\n' "$senha" | docker exec -i "$DESTINO" bps-preparar-agendador.sh "$login" 2>&1)"
  CODIGO_AGENDADOR=$?
  set -e
  echo "$SAIDA_AGENDADOR" >> "$LOG"
}

exigir_recusa_agendador() {
  local codigo="$1" descricao="$2"
  [ "$CODIGO_AGENDADOR" -ne 0 ] || falhar "AGENDADOR_ACEITO_$descricao"
  grep -q "$codigo" <<< "$SAIDA_AGENDADOR" || falhar "CODIGO_ESPERADO_${codigo}_$descricao"
}

# 1 quando <login> é LOGIN, membro de <banco>_agendador (NOLOGIN) e não é membro de <banco>_operador.
login_do_agendador() {
  sql "$1" postgres postgres "
    SELECT count(*) FROM pg_roles u JOIN pg_roles g ON g.rolname = '$GRUPO_AGENDADOR'
     WHERE u.rolname = '$LOGIN_AGENDADOR' AND u.rolcanlogin AND NOT g.rolcanlogin AND NOT u.rolsuper
       AND pg_has_role(u.oid, g.oid, 'MEMBER')
       AND NOT EXISTS (SELECT 1 FROM pg_roles o WHERE o.rolname = '${BANCO}_operador' AND pg_has_role(u.oid, o.oid, 'MEMBER'))"
}

grupo_agendador_existe() {
  sql "$DESTINO" postgres postgres "SELECT count(*) FROM pg_roles WHERE rolname = '$GRUPO_AGENDADOR'"
}

# Conexão do login do agendador ao banco com a senha informada (PGPASSWORD por arquivo privado), de outro
# container pela rede: dentro do container, 127.0.0.1 é "trust" na imagem oficial e não prova a senha.
conectar_como_agendador() {
  local senha="$1" env="$TRABALHO/pgpass-agendador.env"
  echo "PGPASSWORD=$senha" > "$env"
  docker run --rm --network "$REDE" --env-file "$env" "$IMAGEM_POSTGRES" \
    psql -X -h "$DESTINO" -U "$LOGIN_AGENDADOR" -d "$BANCO" -tAc 'SELECT 1' 2>> "$LOG"
}

docker network create "$REDE" >> "$LOG" 2>&1 || falhar "REDE"

# 1. Origem: banco recém-migrado da instalação A com dados sintéticos.
ENV_ORIGEM="$TRABALHO/postgres-origem.env"
escrever_env_postgres "$ENV_ORIGEM" agendador
subir_postgres "$ORIGEM" "$ENV_ORIGEM"
[ "$(login_do_agendador "$ORIGEM")" = "1" ] || falhar "AGENDADOR_AUSENTE_NA_ORIGEM"
ok "origem bps-postgres iniciada (instalação nova com o agendador)"

migrar "$ORIGEM" "$ENV_ORIGEM" true || falhar "MIGRATIONS_ORIGEM"
ok "migrations aplicadas na origem"

ENV_OPERACOES="$TRABALHO/operations-origem.env"
escrever_env_host "$ENV_OPERACOES" "$ORIGEM" "$LOGIN_OPERADOR" "$(valor_env "$ENV_ORIGEM" SENHA_OPERADOR_ACESSO)" Inativo
echo "OperacaoAcesso__LoginAutorizado=$LOGIN_OPERADOR" >> "$ENV_OPERACOES"
SENHA_CONTA="Restauracao#$(hex 6)"
SAIDA_CONTA="$(printf '%s\n%s\n' "$SENHA_CONTA" "$SENHA_CONTA" \
  | operacao "$ENV_OPERACOES" conta criar --id-tenant "$ID_TENANT_A" --id-ambiente "$ID_AMBIENTE_A" \
      --email "restauracao.$SUFIXO@example.invalid" --nome-exibicao "Conta Restauracao")" || falhar "CONTA_CRIAR"
ID_USUARIO="$(sed -n 's/.*"idUsuario":"\([0-9a-f-]*\)".*/\1/p' <<< "$SAIDA_CONTA")"
[ -n "$ID_USUARIO" ] || falhar "CONTA_SEM_ID"
operacao "$ENV_OPERACOES" permissao conceder --id-tenant "$ID_TENANT_A" --id-ambiente "$ID_AMBIENTE_A" \
  --id-usuario "$ID_USUARIO" --codigo foundation.context.read < /dev/null >> "$LOG" || falhar "PERMISSAO_CONCEDER"
ok "dados sintéticos criados pelo host operacional"

privilegios "$ORIGEM" > "$TRABALHO/privilegios-origem.txt" || falhar "PRIVILEGIOS_ORIGEM_ILEGIVEIS"
grep -q '^tabela|' "$TRABALHO/privilegios-origem.txt" || falhar "PRIVILEGIOS_ORIGEM_INCONCLUSIVOS"
# Privilégios do agendador (data-model §10.4) presentes na origem recém-migrada; a igualdade com o destino
# fica com conferir_privilegios. Nada de UPDATE em sessões nem acesso a contas.
for esperado in \
  "tabela|$GRUPO_AGENDADOR|access.operacoes_acesso|INSERT" \
  "tabela|$GRUPO_AGENDADOR|access.sessoes_autenticacao|DELETE" \
  "tabela|$GRUPO_AGENDADOR|access.sessoes_autenticacao|SELECT" \
  "tabela|$GRUPO_AGENDADOR|foundation.__EFMigrationsHistory|SELECT" \
  "tabela|$GRUPO_AGENDADOR|foundation.identidade_banco|SELECT" \
  "esquema|$GRUPO_AGENDADOR|access|USAGE" \
  "esquema|$GRUPO_AGENDADOR|foundation|USAGE" \
  "banco|$GRUPO_AGENDADOR|CONNECT"; do
  grep -qxF "$esperado" "$TRABALHO/privilegios-origem.txt" || falhar "PRIVILEGIO_AGENDADOR_AUSENTE_NA_ORIGEM $esperado"
done
[ "$(grep -c "^tabela|$GRUPO_AGENDADOR|" "$TRABALHO/privilegios-origem.txt")" = "5" ] || falhar "PRIVILEGIOS_AGENDADOR_ALEM_DO_ESPERADO"
CONTAS_ORIGEM="$(sql "$ORIGEM" postgres "$BANCO" 'SELECT count(*) FROM access.usuarios')"
[ "$CONTAS_ORIGEM" -ge 1 ] || falhar "ORIGEM_SEM_CONTAS"

# 2. Cópia com o comando do backup de Compose do Dokploy.
docker exec "$ORIGEM" bash -c \
  "set -o pipefail; pg_dump -Fc --no-acl --no-owner -h localhost -U ${BANCO}_owner $BANCO | gzip" \
  > "$TRABALHO/copia.sql.gz" 2>> "$LOG" || falhar "PG_DUMP"
gunzip -t "$TRABALHO/copia.sql.gz" 2>> "$LOG" || falhar "COPIA_INVALIDA"
ok "cópia gerada com o comando do Dokploy"

# 3. Destino limpo (outro container, segredos próprios).
ENV_DESTINO="$TRABALHO/postgres-destino.env"
escrever_env_postgres "$ENV_DESTINO"
subir_postgres "$DESTINO" "$ENV_DESTINO"
[ "$(tabelas_no_destino)" = "0" ] || falhar "DESTINO_INICIAL_COM_TABELAS"
[ "$(grupo_agendador_existe)" = "0" ] || falhar "DESTINO_INICIAL_COM_AGENDADOR"
ok "destino bps-postgres limpo iniciado (sem o agendador, como um cluster anterior à v2)"

# 4a. Identidade de B: recusada, preparo apagado, destino intacto.
preparar_e_restaurar
ok "cópia restaurada no banco de preparo"
promover "$ID_TENANT_B" "$ID_AMBIENTE_B"
exigir_recusa ALVO_DIVERGENTE
[ "$(banco_existe "${BANCO}_restauracao")" = "0" ] || falhar "PREPARO_NAO_APAGADO_APOS_ALVO_DIVERGENTE"
[ "$(tabelas_no_destino)" = "0" ] || falhar "DESTINO_ALTERADO_APOS_ALVO_DIVERGENTE"
ok "ALVO_DIVERGENTE com a identidade de B; preparo apagado e destino sem tabelas"

# 4b. Identidade de A sem o passo privilegiado: os privilégios da v2 citam o grupo do agendador, que não
#     existe no destino → PRIVILEGIOS_FALHARAM, preparo mantido, destino sem tabelas.
preparar_e_restaurar
promover "$ID_TENANT_A" "$ID_AMBIENTE_A"
exigir_recusa PRIVILEGIOS_FALHARAM
[ "$(banco_existe "${BANCO}_restauracao")" = "1" ] || falhar "PREPARO_APAGADO_APOS_PRIVILEGIOS_FALHARAM"
[ "$(tabelas_no_destino)" = "0" ] || falhar "DESTINO_ALTERADO_APOS_PRIVILEGIOS_FALHARAM"
ok "PRIVILEGIOS_FALHARAM sem o agendador no destino; preparo mantido e destino sem tabelas"

# 4b.1. Passo privilegiado (D43): recusas sem efeito, criação com a senha por pipe e segunda execução.
CRIADA_MEMBRO_OPERADOR="${BANCO}_membro_op"
sql "$DESTINO" postgres postgres \
  "CREATE ROLE $CRIADA_MEMBRO_OPERADOR LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS IN ROLE ${BANCO}_operador" \
  > /dev/null || falhar "MEMBRO_OPERADOR_NAO_CRIADO"
for recusado in "${BANCO}_owner:role_owner" "${BANCO}_runtime:role_runtime" "${BANCO}_operador:grupo_operador" \
  "$GRUPO_AGENDADOR:grupo_agendador" "postgres:superusuario" "$LOGIN_OPERADOR:login_operador" \
  "$CRIADA_MEMBRO_OPERADOR:membro_operador"; do
  preparar_agendador "${recusado%%:*}" "$(hex 24)"
  exigir_recusa_agendador LOGIN_PROIBIDO "${recusado#*:}"
done
[ "$(grupo_agendador_existe)" = "0" ] || falhar "AGENDADOR_CRIADO_POR_RECUSA"
ok "bps-preparar-agendador.sh recusa role técnica, login do operador e membro do grupo operador sem efeito"

SENHA_AGENDADOR_1="$(hex 24)"
preparar_agendador "$LOGIN_AGENDADOR" "$SENHA_AGENDADOR_1"
[ "$CODIGO_AGENDADOR" -eq 0 ] || falhar "PREPARAR_AGENDADOR"
[ "$(login_do_agendador "$DESTINO")" = "1" ] || falhar "AGENDADOR_NAO_CRIADO"
[ "$(conectar_como_agendador "$SENHA_AGENDADOR_1")" = "1" ] || falhar "AGENDADOR_NAO_CONECTA"
SENHA_AGENDADOR_2="$(hex 24)"
preparar_agendador "$LOGIN_AGENDADOR" "$SENHA_AGENDADOR_2"
[ "$CODIGO_AGENDADOR" -eq 0 ] || falhar "PREPARAR_AGENDADOR_NAO_IDEMPOTENTE"
[ "$(login_do_agendador "$DESTINO")" = "1" ] || falhar "AGENDADOR_ALTERADO_NA_SEGUNDA_EXECUCAO"
[ "$(conectar_como_agendador "$SENHA_AGENDADOR_2")" = "1" ] || falhar "AGENDADOR_SEM_A_SENHA_NOVA"
! conectar_como_agendador "$SENHA_AGENDADOR_1" > /dev/null || falhar "AGENDADOR_AINDA_COM_A_SENHA_ANTIGA"
! grep -qF -e "$SENHA_AGENDADOR_1" -e "$SENHA_AGENDADOR_2" "$LOG" || falhar "SENHA_DO_AGENDADOR_NA_SAIDA"
ok "agendador criado no destino pelo passo privilegiado (senha por pipe); segunda execução idempotente"

# 4b.2. Identidade de A com o agendador: promovida (o preparo de 4b continua lá).
promover "$ID_TENANT_A" "$ID_AMBIENTE_A"
[ "$CODIGO_PROMOCAO" -eq 0 ] || falhar "PROMOCAO_A_RECUSADA"
[ "$(banco_existe "${BANCO}_restauracao")" = "0" ] || falhar "PREPARO_RESTANTE_APOS_PROMOCAO"
[ "$(marcador_destino)" = "$ID_TENANT_A|$ID_AMBIENTE_A" ] || falhar "MARCADOR_DIVERGENTE_APOS_PROMOCAO"
[ "$(sql "$DESTINO" postgres "$BANCO" 'SELECT count(*) FROM access.usuarios')" = "$CONTAS_ORIGEM" ] || falhar "DADOS_DIVERGENTES_APOS_PROMOCAO"
ok "promovida com a identidade de A"
conferir_privilegios "promoção"

# 4c. Destino com tabelas sem --substituir: recusado.
preparar_e_restaurar
promover "$ID_TENANT_A" "$ID_AMBIENTE_A"
exigir_recusa DESTINO_NAO_VAZIO
ok "DESTINO_NAO_VAZIO sem --substituir"

# 4d. --substituir com conexão aberta no destino: recusado, destino intacto.
docker exec -d "$DESTINO" psql -X -U "${BANCO}_owner" -d "$BANCO" -c 'SELECT pg_sleep(300)' >> "$LOG" 2>&1 \
  || falhar "CONEXAO_ABERTA"
for _ in $(seq 1 30); do
  [ "$(sql "$DESTINO" postgres postgres "SELECT count(*) FROM pg_stat_activity WHERE datname = '$BANCO'")" -ge 1 ] && break
  sleep 1
done
promover "$ID_TENANT_A" "$ID_AMBIENTE_A" --substituir
exigir_recusa DESTINO_EM_USO
[ "$(marcador_destino)" = "$ID_TENANT_A|$ID_AMBIENTE_A" ] || falhar "DESTINO_ALTERADO_APOS_DESTINO_EM_USO"
ok "DESTINO_EM_USO com --substituir e conexão aberta; destino intacto"

# 4e. --substituir sem conexões: o banco atual vira <banco>_anterior_<UTC> e o preparo é promovido.
#     A promoção sempre preserva o destino como <banco>_anterior_<UTC> (§10.5), inclusive o vazio de 4b:
#     a substituição acrescenta exatamente um, com as tabelas do banco substituído.
sql "$DESTINO" postgres postgres \
  "SELECT count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE datname = '$BANCO' AND pid <> pg_backend_pid()" > /dev/null \
  || falhar "ENCERRAR_CONEXAO"
anteriores() {
  sql "$DESTINO" postgres postgres \
    "SELECT datname FROM pg_database WHERE datname ~ '^${BANCO}_anterior_[0-9]{8}T[0-9]{6}Z\$' ORDER BY datname"
}
ANTERIORES_ANTES="$(anteriores)"
promover "$ID_TENANT_A" "$ID_AMBIENTE_A" --substituir
[ "$CODIGO_PROMOCAO" -eq 0 ] || falhar "SUBSTITUICAO_RECUSADA"
NOVO_ANTERIOR="$(comm -13 <(echo "$ANTERIORES_ANTES") <(anteriores))"
[ -n "$NOVO_ANTERIOR" ] && [ "$(wc -l <<< "$NOVO_ANTERIOR")" -eq 1 ] || falhar "BANCO_ANTERIOR_AUSENTE"
[ "$(sql "$DESTINO" postgres "$NOVO_ANTERIOR" 'SELECT count(*) FROM access.usuarios')" = "$CONTAS_ORIGEM" ] \
  || falhar "BANCO_ANTERIOR_SEM_OS_DADOS_SUBSTITUIDOS"
ok "substituição com --substituir preserva o banco anterior"
conferir_privilegios "substituição"

# 5. Migrations da mesma versão: nada a aplicar, sem erro (marcador confere).
migrar "$DESTINO" "$ENV_DESTINO" false || falhar "MIGRATIONS_DESTINO"
ok "migrations da mesma versão sem efeito no destino"

# 5b. Privilégios do agendador efetivos no banco restaurado: "sessao limpar" com o login do agendador.
ENV_AGENDADOR="$TRABALHO/agendador-destino.env"
escrever_env_host "$ENV_AGENDADOR" "$DESTINO" "$LOGIN_AGENDADOR" "$SENHA_AGENDADOR_2" Inativo
echo "OperacaoAcesso__LoginAutorizado=$LOGIN_AGENDADOR" >> "$ENV_AGENDADOR"
SAIDA_LIMPEZA="$(operacao "$ENV_AGENDADOR" sessao limpar --id-tenant "$ID_TENANT_A" --id-ambiente "$ID_AMBIENTE_A" < /dev/null)" \
  || { echo "$SAIDA_LIMPEZA" >> "$LOG"; falhar "AGENDADOR_SESSAO_LIMPAR"; }
echo "$SAIDA_LIMPEZA" >> "$LOG"
grep -q '"resultado":"sucesso"' <<< "$SAIDA_LIMPEZA" || falhar "AGENDADOR_SESSAO_LIMPAR_SEM_SUCESSO"
grep -q '"papelExecutor":"Agendador"' <<< "$SAIDA_LIMPEZA" || falhar "AGENDADOR_SEM_PAPEL_NA_SAIDA"
grep -q "\"loginOperador\":\"$LOGIN_AGENDADOR\"" <<< "$SAIDA_LIMPEZA" || falhar "AGENDADOR_SEM_LOGIN_NA_SAIDA"
ok "agendador executa sessao limpar no banco restaurado (papelExecutor Agendador)"

# 6. API do destino pronta (instalação reativada).
ENV_API="$TRABALHO/api-destino.env"
escrever_env_host "$ENV_API" "$DESTINO" "${BANCO}_runtime" "$(valor_env "$ENV_DESTINO" SENHA_RUNTIME)" Ativo
{
  echo "ASPNETCORE_ENVIRONMENT=Development"
  echo "ASPNETCORE_HTTP_PORTS=8080"
  echo "ProtecaoDados__DiretorioChaves=/var/lib/bps/chaves"
} >> "$ENV_API"
docker run -d --name "$API" --network "$REDE" --env-file "$ENV_API" -p 127.0.0.1::8080 "$IMAGEM_API" >> "$LOG" 2>&1 \
  || falhar "API_NAO_INICIOU"
ENDERECO_API="$(docker port "$API" 8080/tcp | head -n 1)"
[ -n "$ENDERECO_API" ] || falhar "API_SEM_PORTA"
PRONTA=0
for _ in $(seq 1 60); do
  if curl -fsS "http://$ENDERECO_API/health/ready" >> "$LOG" 2>&1; then
    PRONTA=1
    break
  fi
  sleep 1
done
if [ "$PRONTA" -ne 1 ]; then
  docker logs "$API" >> "$LOG" 2>&1 || true
  falhar "API_NAO_PRONTA"
fi
ok "API do destino pronta"

echo "OK verificar-restauracao"
