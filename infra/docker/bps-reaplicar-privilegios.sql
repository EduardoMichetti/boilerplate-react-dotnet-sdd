-- Privilégios da cadeia de migrations desta versão da imagem bps-postgres (D49, operations §10.5).
--
-- A cópia do Dokploy vem sem ACL (pg_dump --no-acl --no-owner): bps-promover-restauracao.sh aplica
-- este arquivo, como superusuário, no banco de preparo ANTES de promovê-lo, conectado a ele.
-- Variáveis psql obrigatórias (nomes já validados pelo script):
--   banco_alvo  banco que recebe os privilégios (o preparo, que vira <banco>)
--   owner       <banco>_owner
--   runtime     <banco>_runtime
--   operador    <banco>_operador
--   agendador   <banco>_agendador (v2; o grupo é do cluster e DEVE existir: bps-preparar-agendador.sh)
--
-- O conteúdo DEVE ser idêntico ao resultado de um banco recém-criado pelo init-db.sh e migrado:
--   1. banco e esquema public: init-db.sh (CONNECT do agendador: init v2 ou bps-preparar-agendador.sh);
--   2. esquemas e tabelas: bloco de GRANTs da migration inicial (G6);
--   3. a partir da v2: GRANTs da migration PermissoesAgendadorSessoes (data-model §10.4, §10.5).
-- infra/scripts/verificar-restauracao.sh (Backend CI) compara os dois e falha na divergência.
\set ON_ERROR_STOP on
\set QUIET on

BEGIN;

-- 0. Sem o grupo do agendador no cluster, falha antes de qualquer GRANT (a transação desfaz tudo).
SELECT set_config('bps.agendador', :'agendador', true) \gset
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = current_setting('bps.agendador')) THEN
        RAISE EXCEPTION 'Role % ausente: crie o grupo do agendador pelo passo privilegiado (bps-preparar-agendador.sh) antes da promoção.',
            current_setting('bps.agendador');
    END IF;
END
$$;

-- 1. Banco e esquema public (init-db.sh).
REVOKE ALL ON DATABASE :"banco_alvo" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"banco_alvo" TO :"owner", :"runtime", :"operador", :"agendador";
REVOKE CREATE ON SCHEMA public FROM PUBLIC;

-- 2. Migration inicial EsquemaInicialAcessoTenant (G6). Tabelas auxiliares do Identity, suas
--    sequências e escrita no marcador não recebem privilégio.
GRANT USAGE ON SCHEMA foundation, access TO :"runtime", :"operador";

GRANT SELECT ON foundation.identidade_banco, foundation."__EFMigrationsHistory" TO :"runtime";
GRANT SELECT, UPDATE ON access.usuarios TO :"runtime";
GRANT SELECT ON access.permissoes_usuario TO :"runtime";
GRANT SELECT, INSERT, UPDATE ON access.sessoes_autenticacao TO :"runtime";

GRANT SELECT ON foundation.identidade_banco, foundation."__EFMigrationsHistory" TO :"operador";
GRANT SELECT, INSERT, UPDATE ON access.usuarios TO :"operador";
GRANT SELECT, INSERT, DELETE ON access.permissoes_usuario TO :"operador";
GRANT SELECT, UPDATE, DELETE ON access.sessoes_autenticacao TO :"operador";
GRANT INSERT ON access.operacoes_acesso TO :"operador";

-- 3. Migration PermissoesAgendadorSessoes (v2; data-model §10.4). Nenhum acesso a usuarios,
--    permissoes_usuario nem às tabelas auxiliares do Identity; sem UPDATE em sessões.
GRANT USAGE ON SCHEMA foundation, access TO :"agendador";
GRANT SELECT ON foundation.identidade_banco, foundation."__EFMigrationsHistory" TO :"agendador";
GRANT SELECT, DELETE ON access.sessoes_autenticacao TO :"agendador";
GRANT INSERT ON access.operacoes_acesso TO :"agendador";

COMMIT;
