namespace Platform.Infrastructure.Access.Operations;

using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Application.Tenancy;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess;

/// <summary>
/// Verificador de autorização do executor contra a conexão e o marcador do banco PostgreSQL. O papel vem do
/// grupo do login conectado (operations §10.4): <c>&lt;banco&gt;_operador</c> → <c>Operador</c>,
/// <c>&lt;banco&gt;_agendador</c> → <c>Agendador</c>, nenhum → <c>AUTORIZACAO_NEGADA</c>, os dois →
/// <c>PAPEL_AMBIGUO</c>. A identidade e o grupo são conferidos antes do marcador, porque um login sem grupo
/// não lê o marcador e deve ser negado pela autorização, não pelo alvo. Ao autorizar, define o login
/// confirmado como autor da operação antes de qualquer gravação.
/// </summary>
public sealed class VerificadorAutorizacaoOperador(
    AcessoTenantDbContext contexto,
    IVerificadorIdentidadeBancoTenant verificadorIdentidade,
    IOptions<OpcoesInstalacaoTenant> opcoesInstalacao,
    IOptions<OpcoesOperacaoAcesso> opcoesOperacao,
    IRegistroOperadorVerificado registroOperador) : IVerificadorAutorizacaoOperador
{
    /// <summary>
    /// Identidade da sessão e pertença aos dois grupos. A pertença é testada pelo OID de <c>pg_roles</c> para
    /// que um grupo ainda inexistente (banco anterior à v2, sem o agendador) resulte em falso, não em erro.
    /// </summary>
    private const string ConsultaIdentidade = """
        SELECT current_database(),
               session_user,
               current_user,
               EXISTS (SELECT 1 FROM pg_roles r
                       WHERE r.rolname = current_database() || '_operador' AND pg_has_role(current_user, r.oid, 'MEMBER')),
               EXISTS (SELECT 1 FROM pg_roles r
                       WHERE r.rolname = current_database() || '_agendador' AND pg_has_role(current_user, r.oid, 'MEMBER'));
        """;

    /// <inheritdoc />
    public async Task<ResultadoAutorizacaoOperador> VerificarAutorizacaoAsync(
        Guid idTenant,
        Guid idAmbiente,
        CancellationToken tokenCancelamento = default)
    {
        if (idTenant != opcoesInstalacao.Value.IdTenant || idAmbiente != opcoesInstalacao.Value.IdAmbiente)
        {
            return ResultadoAutorizacaoOperador.Negado(
                string.Empty,
                "ALVO_DIVERGENTE",
                "IdTenant ou IdAmbiente divergente da configuração da instalação.");
        }

        IdentidadeSessao? identidade;
        try
        {
            identidade = await LerIdentidadeSessaoAsync(tokenCancelamento);
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or TimeoutException)
        {
            // Mesmo código que a falha de conexão produzia antes (na leitura do marcador): o alvo não foi alcançado.
            return ResultadoAutorizacaoOperador.Negado(
                string.Empty,
                "ALVO_DIVERGENTE",
                $"Falha ao conectar ou identificar o login no banco de dados: {ex.Message}");
        }

        if (identidade is null)
        {
            return ResultadoAutorizacaoOperador.Negado(
                string.Empty,
                "AUTORIZACAO_NEGADA",
                "Não foi possível obter a identidade do usuário da sessão PostgreSQL.");
        }

        ResultadoAutorizacaoOperador? negacao = NegarPelaIdentidade(identidade);
        if (negacao is not null)
        {
            return negacao;
        }

        PapelExecutorOperacao papel = identidade.MembroAgendador ? PapelExecutorOperacao.Agendador : PapelExecutorOperacao.Operador;
        string login = identidade.CurrentUser;

        IdentidadeBancoTenantSnapshot snapshot;
        try
        {
            snapshot = await verificadorIdentidade.LerAsync(tokenCancelamento);
        }
        catch (Exception ex)
        {
            return ResultadoAutorizacaoOperador.Negado(
                login,
                "ALVO_DIVERGENTE",
                $"Falha ao ler marcador do banco de dados: {ex.Message}");
        }

        if (snapshot.IdTenant != idTenant || snapshot.IdAmbiente != idAmbiente || !snapshot.PossuiVersaoMigracaoEsperada)
        {
            return ResultadoAutorizacaoOperador.Negado(
                login,
                "ALVO_DIVERGENTE",
                "Marcador de identidade do banco não coincide com os argumentos ou cadeia de migrações incompleta.");
        }

        registroOperador.DefinirOperadorVerificado(login);
        return ResultadoAutorizacaoOperador.Sucesso(login, papel);
    }

    private ResultadoAutorizacaoOperador? NegarPelaIdentidade(IdentidadeSessao identidade)
    {
        string banco = identidade.Banco;
        string currentUser = identidade.CurrentUser;

        if (currentUser.EndsWith("_runtime", StringComparison.OrdinalIgnoreCase) ||
            currentUser.EndsWith("_owner", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentUser, banco + "_runtime", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentUser, banco + "_owner", StringComparison.OrdinalIgnoreCase))
        {
            return ResultadoAutorizacaoOperador.Negado(
                currentUser,
                "AUTORIZACAO_NEGADA",
                "Papel de runtime ou owner não é autorizado para operações restritas de operador.");
        }

        if (!string.Equals(identidade.SessionUser, currentUser, StringComparison.Ordinal))
        {
            return ResultadoAutorizacaoOperador.Negado(
                currentUser,
                "AUTORIZACAO_NEGADA",
                "SET ROLE detectado: session_user diverge de current_user.");
        }

        string? loginEsperado = opcoesOperacao.Value.LoginAutorizado;
        if (string.IsNullOrWhiteSpace(loginEsperado) || !string.Equals(currentUser, loginEsperado, StringComparison.Ordinal))
        {
            return ResultadoAutorizacaoOperador.Negado(
                currentUser,
                "AUTORIZACAO_NEGADA",
                $"O usuário conectado '{currentUser}' não coincide com o login autorizado configurado.");
        }

        if (identidade.MembroOperador && identidade.MembroAgendador)
        {
            return ResultadoAutorizacaoOperador.Negado(
                currentUser,
                "PAPEL_AMBIGUO",
                $"O usuário '{currentUser}' é membro de '{banco}_operador' e de '{banco}_agendador'; o papel do executor é ambíguo.");
        }

        if (!identidade.MembroOperador && !identidade.MembroAgendador)
        {
            return ResultadoAutorizacaoOperador.Negado(
                currentUser,
                "AUTORIZACAO_NEGADA",
                $"O usuário '{currentUser}' não é membro de '{banco}_operador' nem de '{banco}_agendador'.");
        }

        return null;
    }

    private async Task<IdentidadeSessao?> LerIdentidadeSessaoAsync(CancellationToken tokenCancelamento)
    {
        DbConnection conexao = contexto.Database.GetDbConnection();
        if (conexao.State != System.Data.ConnectionState.Open)
        {
            await contexto.Database.OpenConnectionAsync(tokenCancelamento);
        }

        await using DbCommand comando = conexao.CreateCommand();
        if (contexto.Database.CurrentTransaction is not null)
        {
            comando.Transaction = contexto.Database.CurrentTransaction.GetDbTransaction();
        }

        comando.CommandText = ConsultaIdentidade;
        await using DbDataReader leitor = await comando.ExecuteReaderAsync(tokenCancelamento);
        if (!await leitor.ReadAsync(tokenCancelamento))
        {
            return null;
        }

        return new IdentidadeSessao(
            leitor.GetString(0),
            leitor.GetString(1),
            leitor.GetString(2),
            leitor.GetBoolean(3),
            leitor.GetBoolean(4));
    }

    private sealed record IdentidadeSessao(
        string Banco,
        string SessionUser,
        string CurrentUser,
        bool MembroOperador,
        bool MembroAgendador);
}
