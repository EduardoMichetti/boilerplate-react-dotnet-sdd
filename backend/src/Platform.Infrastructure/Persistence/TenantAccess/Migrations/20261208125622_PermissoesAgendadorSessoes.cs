using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Platform.Infrastructure.Persistence.TenantAccess.Migrations;

/// <summary>
/// Primeira migration incremental (v2; data-model §10.3–§10.5): coluna <c>PapelExecutor</c> no histórico, com
/// <c>Operador</c> nas linhas existentes, e privilégios de tabela do grupo <c>&lt;banco&gt;_agendador</c>. O grupo
/// e o login do agendador NÃO são criados aqui (o owner não tem <c>CREATEROLE</c>): vêm do passo privilegiado
/// <c>bps-preparar-agendador.sh</c> ou do init de instalação nova. Sem o grupo, a migration falha e a transação
/// desfaz tudo — o banco continua na v1 (FR-032).
/// </summary>
public partial class PermissoesAgendadorSessoes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 1. Coluna com Operador nas linhas existentes; o modelo não tem valor padrão.
        migrationBuilder.AddColumn<string>(
            name: "PapelExecutor",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Operador",
            comment: "Papel do executor pelo grupo PostgreSQL do login (Operador, Agendador); Agendador só em LimparSessoes.");

        migrationBuilder.Sql("""ALTER TABLE access.operacoes_acesso ALTER COLUMN "PapelExecutor" DROP DEFAULT;""");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_papel_executor",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"PapelExecutor\" IN ('Operador', 'Agendador') AND (\"PapelExecutor\" = 'Operador' OR \"TipoOperacao\" = 'LimparSessoes')");

        // 2. Privilégios do agendador (padrão G6; data-model §10.4). Nenhum privilégio de runtime ou operador muda.
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                v_agendador text := current_database() || '_agendador';
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_agendador) THEN
                    RAISE EXCEPTION 'Role % ausente: crie o grupo do agendador pelo passo privilegiado (bps-preparar-agendador.sh) antes da migration.', v_agendador;
                END IF;

                EXECUTE format('GRANT USAGE ON SCHEMA foundation, access TO %I', v_agendador);
                EXECUTE format('GRANT SELECT ON foundation.identidade_banco, foundation."__EFMigrationsHistory" TO %I', v_agendador);
                EXECUTE format('GRANT SELECT, DELETE ON access.sessoes_autenticacao TO %I', v_agendador);
                EXECUTE format('GRANT INSERT ON access.operacoes_acesso TO %I', v_agendador);
            END
            $$;
            """);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Existe por exigência do EF; não é meio de recuperação (FR-032): a volta é pela cópia pré-atualização.
    /// Mantém o <c>USAGE</c> nos esquemas, que pertence ao passo privilegiado que criou o grupo.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                v_agendador text := current_database() || '_agendador';
            BEGIN
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_agendador) THEN
                    EXECUTE format('REVOKE ALL ON foundation.identidade_banco, foundation."__EFMigrationsHistory" FROM %I', v_agendador);
                    EXECUTE format('REVOKE ALL ON access.sessoes_autenticacao, access.operacoes_acesso FROM %I', v_agendador);
                END IF;
            END
            $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "ck_operacoes_acesso_papel_executor",
            schema: "access",
            table: "operacoes_acesso");

        migrationBuilder.DropColumn(
            name: "PapelExecutor",
            schema: "access",
            table: "operacoes_acesso");
    }
}
