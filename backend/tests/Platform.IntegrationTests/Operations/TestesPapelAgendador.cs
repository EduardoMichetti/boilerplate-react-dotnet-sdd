namespace Platform.IntegrationTests.Operations;

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application.Access.Operations;
using Platform.Domain.Access;
using Platform.Domain.Auditing;
using Platform.Domain.Identifiers;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Platform.Operations;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// T255 (data-model §10.3–§10.4; operations §10.4; D50) com PostgreSQL real: o login do agendador só executa
/// <c>sessao limpar</c>, com <c>PapelExecutor = Agendador</c> no registro e na saída; nos demais comandos é
/// negado (<c>AUTORIZACAO_NEGADA</c>) sem gravação; login nos dois grupos é negado (<c>PAPEL_AMBIGUO</c>) sem
/// gravação; login em nenhum grupo é negado; o operador humano grava <c>Operador</c>; no banco, o grupo do
/// agendador não lê contas nem permissões, não altera sessões nem o histórico; o CHECK recusa
/// <c>Agendador</c> fora de <c>LimparSessoes</c>. A coluna <c>PapelExecutor</c> é lida por SQL para que o
/// teste falhe em execução (e não em compilação) antes da v2.
/// </summary>
public sealed class TestesPapelAgendador(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>, IAsyncLifetime
{
    private const int RetencaoDias = 30;

    private readonly RelogioControlavel _relogio = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private InstalacaoTestePostgres A => fixture.TenantA;

    public async ValueTask InitializeAsync()
    {
        await BancoTeste.MigrarAsync(A, _relogio, Token);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Agendador_SessaoLimpar_RemoveElegiveis_EGravaPapelAgendadorComOLoginDoAgendador()
    {
        Guid conta = await ContasSinteticas.CriarContaAsync(A, _relogio, ContasSinteticas.NovoEmail("agendador.limpar"), ContasSinteticas.SenhaPadraoA);
        Guid elegivel = await InserirSessaoAsync(conta, revogadaEm: _relogio.GetUtcNow().AddDays(-(RetencaoDias + 10)));
        Guid vigente = await InserirSessaoAsync(conta, revogadaEm: null);

        ResultadoOperacao resultado = await LimparAsync(A.StringConexaoAgendador, A.LoginAgendador);

        Assert.True(resultado.Sucesso, $"Limpeza do agendador falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(A.LoginAgendador, resultado.LoginOperador);
        Assert.True(resultado.QuantidadeRemovida >= 1);

        HashSet<Guid> restantes = await SessoesRestantesAsync(conta);
        Assert.DoesNotContain(elegivel, restantes);
        Assert.Contains(vigente, restantes);

        await using AcessoTenantDbContext contextoOwner = BancoTeste.CriarContexto(A.StringConexaoProprietario);
        RegistroOperacaoAcesso registro = await contextoOwner.OperacoesAcesso
            .AsNoTracking()
            .SingleAsync(r => r.IdOperacao == resultado.IdOperacao, Token);
        Assert.Equal(TipoOperacaoAcesso.LimparSessoes, registro.TipoOperacao);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
        Assert.Equal(A.LoginAgendador, registro.LoginOperador);
        Assert.Equal(RetencaoDias, registro.RetencaoDias);
        Assert.Equal(resultado.QuantidadeRemovida, registro.QuantidadeRemovida);

        Assert.Equal("Agendador", await PapelExecutorAsync(resultado.IdOperacao));
        Assert.Equal("Agendador", PapelExecutorNaSaida(resultado));
    }

    [Fact]
    public async Task OperadorHumano_SessaoLimpar_GravaPapelOperador()
    {
        ResultadoOperacao resultado = await LimparAsync(A.StringConexaoOperadorUm, A.LoginOperadorUm);

        Assert.True(resultado.Sucesso, $"Limpeza do operador falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(A.LoginOperadorUm, resultado.LoginOperador);
        Assert.Equal("Operador", await PapelExecutorAsync(resultado.IdOperacao));
        Assert.Equal("Operador", PapelExecutorNaSaida(resultado));
    }

    [Fact]
    public async Task Agendador_ForaDaLimpeza_NegadoAutorizacaoNegada_SemEfeitoNemGravacao()
    {
        DateTimeOffset agora = _relogio.GetUtcNow();
        string emailNovo = ContasSinteticas.NovoEmail("agendador.criar");
        Guid conta = await ContasSinteticas.CriarContaAsync(
            A, _relogio, ContasSinteticas.NovoEmail("agendador.alvo"), ContasSinteticas.SenhaPadraoA, conceder: false);
        Guid sessaoVigente = await InserirSessaoAsync(conta, revogadaEm: null);

        List<ResultadoOperacao> resultados = [];

        await using (EscopoOperacoesTeste escopo = CriarEscopoAgendador())
        {
            resultados.Add(await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, emailNovo, "Pessoa Sintética", Token));
        }

        await using (EscopoOperacoesTeste escopo = CriarEscopoAgendador())
        {
            resultados.Add(await escopo.Servicos.GetRequiredService<CasoUsoConcederPermissao>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, conta, CodigosPermissao.FundacaoContextoLer, Token));
        }

        await using (EscopoOperacoesTeste escopo = CriarEscopoAgendador())
        {
            resultados.Add(await escopo.Servicos.GetRequiredService<CasoUsoRevogarTodasSessoes>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, Token));
        }

        await using (EscopoOperacoesTeste escopo = CriarEscopoAgendador())
        {
            resultados.Add(await escopo.Servicos.GetRequiredService<CasoUsoRevisarAcesso>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, Token));
        }

        TipoOperacaoAcesso[] esperadas =
        [
            TipoOperacaoAcesso.CriarConta,
            TipoOperacaoAcesso.ConcederPermissao,
            TipoOperacaoAcesso.RevogarTodasSessoes,
            TipoOperacaoAcesso.RevisarAcesso,
        ];
        Assert.Equal(esperadas, resultados.Select(r => r.Operacao));
        Assert.All(resultados, r =>
        {
            Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
            Assert.Equal("AUTORIZACAO_NEGADA", r.Codigo);
            Assert.Null(r.Contas);
            Assert.Null(r.QuantidadeRevogada);
        });

        // Sem gravação (decisão do mantenedor em 2026-12-08: o CHECK do papel não admite Agendador fora da limpeza).
        foreach (ResultadoOperacao r in resultados)
        {
            Assert.Equal(0L, await ContarRegistrosAsync(r.IdOperacao));
        }

        Assert.Equal(0L, await EscalarAdminAsync<long>(
            "SELECT count(*) FROM access.operacoes_acesso WHERE \"LoginOperador\" = @login AND \"TipoOperacao\" <> 'LimparSessoes'",
            ("login", A.LoginAgendador)));

        // Nenhum efeito: conta não criada, concessão ausente, sessão vigente intacta.
        Assert.Equal(0L, await EscalarAdminAsync<long>(
            "SELECT count(*) FROM access.usuarios WHERE \"NormalizedEmail\" = @email", ("email", emailNovo.ToUpperInvariant())));
        Assert.Empty(await ContasSinteticas.PermissoesAsync(A, conta));
        SessaoAutenticacao sessao = Assert.Single(await ContasSinteticas.SessoesAsync(A, conta), s => s.IdSessao == sessaoVigente);
        Assert.Null(sessao.RevogadaEm);
        Assert.True(sessao.TetoAbsolutoEm > agora);
    }

    [Fact]
    public async Task LoginNosDoisGrupos_NegadoPapelAmbiguo_SemEfeitoNemGravacao()
    {
        string login = $"{A.NomeBancoDados}_ambiguo";
        string senha = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await CriarLoginAsync(login, senha, grupos: [A.PapelOperador, A.PapelAgendador]);
        string conexao = ConexaoDoLogin(login, senha);

        Guid conta = await ContasSinteticas.CriarContaAsync(A, _relogio, ContasSinteticas.NovoEmail("ambiguo"), ContasSinteticas.SenhaPadraoA);
        Guid elegivel = await InserirSessaoAsync(conta, revogadaEm: _relogio.GetUtcNow().AddDays(-(RetencaoDias + 10)));
        string emailNovo = ContasSinteticas.NovoEmail("ambiguo.criar");

        ResultadoOperacao limpeza = await LimparAsync(conexao, login);

        ResultadoOperacao criacao;
        await using (EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(A, conexao, login, _relogio))
        {
            criacao = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, emailNovo, "Pessoa Sintética", Token);
        }

        foreach (ResultadoOperacao r in new[] { limpeza, criacao })
        {
            Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
            Assert.Equal("PAPEL_AMBIGUO", r.Codigo);
            Assert.Equal(0L, await ContarRegistrosAsync(r.IdOperacao));
        }

        Assert.Equal(0L, await EscalarAdminAsync<long>(
            "SELECT count(*) FROM access.operacoes_acesso WHERE \"LoginOperador\" = @login", ("login", login)));
        Assert.Contains(elegivel, await SessoesRestantesAsync(conta));
        Assert.Equal(0L, await EscalarAdminAsync<long>(
            "SELECT count(*) FROM access.usuarios WHERE \"NormalizedEmail\" = @email", ("email", emailNovo.ToUpperInvariant())));
    }

    [Fact]
    public async Task LoginEmNenhumGrupo_SessaoLimpar_NegadoSemGravacao()
    {
        string login = $"{A.NomeBancoDados}_sem_grupo";
        string senha = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await CriarLoginAsync(login, senha, grupos: []);

        ResultadoOperacao resultado = await LimparAsync(ConexaoDoLogin(login, senha), login);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("AUTORIZACAO_NEGADA", resultado.Codigo);
        Assert.Equal(0L, await ContarRegistrosAsync(resultado.IdOperacao));
    }

    [Fact]
    public async Task GrupoAgendador_NoBanco_SoLeSessoesEMarcador_SemAcessoAContasNemAlteracaoDeSessoesOuHistorico()
    {
        await using NpgsqlConnection conexao = new(A.StringConexaoAgendador);
        await conexao.OpenAsync(Token);

        // Controle positivo: o que a limpeza precisa (data-model §10.4).
        await ExecutarAsync(conexao, "SELECT count(*) FROM access.sessoes_autenticacao");
        await ExecutarAsync(conexao, "SELECT count(*) FROM foundation.identidade_banco");
        await ExecutarAsync(conexao, "SELECT count(*) FROM foundation.\"__EFMigrationsHistory\"");

        string[] proibidos =
        [
            "SELECT count(*) FROM access.usuarios",
            "SELECT count(*) FROM access.permissoes_usuario",
            "SELECT count(*) FROM access.logins_usuario",
            "SELECT count(*) FROM access.reivindicacoes_usuario",
            "SELECT count(*) FROM access.tokens_usuario",
            "SELECT count(*) FROM access.operacoes_acesso",
            "UPDATE access.sessoes_autenticacao SET \"RevogadaEm\" = \"RevogadaEm\" WHERE false",
            "UPDATE access.operacoes_acesso SET \"CodigoResultado\" = \"CodigoResultado\" WHERE false",
            "DELETE FROM access.operacoes_acesso WHERE false",
            "INSERT INTO access.sessoes_autenticacao SELECT * FROM access.sessoes_autenticacao WHERE false",
        ];

        foreach (string sql in proibidos)
        {
            PostgresException ex = await Assert.ThrowsAsync<PostgresException>(() => ExecutarAsync(conexao, sql));
            Assert.True(ex.SqlState == PostgresErrorCodes.InsufficientPrivilege, $"Esperado 42501 em \"{sql}\", obtido {ex.SqlState}.");
        }
    }

    [Theory]
    [InlineData("Agendador", "CriarConta")]
    [InlineData("Agendador", "ConcederPermissao")]
    [InlineData("Agendador", "RevogarTodasSessoes")]
    [InlineData("Agendador", "RevisarAcesso")]
    [InlineData("Sistema", "CriarConta")]
    public async Task CheckPapelExecutor_RecusaAgendadorForaDaLimpezaEPapelDesconhecido(string papel, string tipo)
    {
        await using NpgsqlConnection conexao = new(A.StringConexaoProprietario);
        await conexao.OpenAsync(Token);
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync(Token);

        // Controle: o mesmo registro com Operador é aceito (desfeito no fim).
        await InserirRegistroAsync(conexao, transacao, "Operador", tipo);

        PostgresException ex = await Assert.ThrowsAsync<PostgresException>(() => InserirRegistroAsync(conexao, transacao, papel, tipo));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
        Assert.Equal("ck_operacoes_acesso_papel_executor", ex.ConstraintName);

        await transacao.RollbackAsync(Token);
    }

    /// <summary>
    /// Escopo do host com o login do agendador; instalação <c>Inativo</c> para que, nos comandos de liberação,
    /// a única razão de negação seja o papel.
    /// </summary>
    private EscopoOperacoesTeste CriarEscopoAgendador() =>
        EscopoOperacoesTeste.Criar(A, A.StringConexaoAgendador, A.LoginAgendador, _relogio, estado: EstadoTenant.Inativo);

    private async Task<ResultadoOperacao> LimparAsync(string stringConexao, string login)
    {
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            A, stringConexao, login, _relogio, retencaoDiasBruto: RetencaoDias.ToString(CultureInfo.InvariantCulture));
        return await escopo.Servicos.GetRequiredService<CasoUsoLimparSessoes>().ExecutarAsync(A.IdTenant, A.IdAmbiente, Token);
    }

    private static string? PapelExecutorNaSaida(ResultadoOperacao resultado)
    {
        using JsonDocument json = JsonDocument.Parse(SaidaResultadoJson.Formatar(resultado));
        return json.RootElement.TryGetProperty("papelExecutor", out JsonElement papel) ? papel.GetString() : null;
    }

    private Task<string> PapelExecutorAsync(Guid idOperacao) =>
        EscalarAdminAsync<string>(
            "SELECT \"PapelExecutor\" FROM access.operacoes_acesso WHERE \"IdOperacao\" = @id", ("id", idOperacao));

    private Task<long> ContarRegistrosAsync(Guid idOperacao) =>
        EscalarAdminAsync<long>("SELECT count(*) FROM access.operacoes_acesso WHERE \"IdOperacao\" = @id", ("id", idOperacao));

    private async Task<HashSet<Guid>> SessoesRestantesAsync(Guid idUsuario) =>
        (await ContasSinteticas.SessoesAsync(A, idUsuario)).Select(s => s.IdSessao).ToHashSet();

    private async Task<Guid> InserirSessaoAsync(Guid idUsuario, DateTimeOffset? revogadaEm)
    {
        DateTimeOffset criadoEm = revogadaEm?.AddMinutes(-10) ?? _relogio.GetUtcNow().AddMinutes(-5);
        Guid idSessao = IdentificadorV7.Gerar(criadoEm);
        ContextoOperacaoTeste contexto = ContextoOperacaoTeste.Criar(new RelogioControlavel(criadoEm), TipoAutor.Sistema, "api_runtime");

        await using AcessoTenantDbContext banco = BancoTeste.CriarContexto(A.StringConexaoExecucao, contexto);
        banco.Sessoes.Add(new SessaoAutenticacao
        {
            IdSessao = idSessao,
            FkIdUsuario = idUsuario,
            EpocaAcesso = Guid.NewGuid(),
            TetoAbsolutoEm = criadoEm.AddMinutes(600),
            JanelaInatividadeMinutos = 30,
            UltimoUsoEm = criadoEm,
            RevogadaEm = revogadaEm,
            TicketProtegido = revogadaEm is null ? [1, 2, 3] : null,
        });
        await banco.SaveChangesAsync(Token);
        return idSessao;
    }

    /// <summary>
    /// Cria um login individual com as mesmas restrições das roles da instalação; sem grupo, recebe
    /// <c>CONNECT</c> direto (os grupos já o têm) para que a negação venha do host, não da conexão.
    /// </summary>
    private async Task CriarLoginAsync(string login, string senha, string[] grupos)
    {
        using NpgsqlCommandBuilder escapador = new();
        string loginSql = escapador.QuoteIdentifier(login);
        string banco = escapador.QuoteIdentifier(A.NomeBancoDados);
        string membros = grupos.Length == 0 ? string.Empty : " IN ROLE " + string.Join(", ", grupos.Select(escapador.QuoteIdentifier));

        await using NpgsqlConnection admin = new(fixture.StringConexaoAdministrador);
        await admin.OpenAsync(Token);
        await ExecutarAsync(
            admin,
            $"CREATE ROLE {loginSql} LOGIN PASSWORD '{senha}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS{membros}; " +
            $"GRANT CONNECT ON DATABASE {banco} TO {loginSql}");
    }

    private string ConexaoDoLogin(string login, string senha) =>
        new NpgsqlConnectionStringBuilder(A.StringConexaoProprietario) { Username = login, Password = senha }.ConnectionString;

    private static async Task InserirRegistroAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao, string papel, string tipo)
    {
        const string Sql = """
            INSERT INTO access.operacoes_acesso
                ("IdOperacao", "IdTenant", "IdAmbiente", "IdUsuarioAlvo", "LoginOperador", "TipoOperacao", "CodigoPermissao",
                 "RegistradaEm", "Resultado", "CodigoResultado", "RetencaoDias", "InstanteCorte", "QuantidadeRemovida", "PapelExecutor")
            VALUES (@id, @tenant, @ambiente, NULL, 'login_sintetico', @tipo, NULL,
                    @registradaEm, 'Negado', 'AUTORIZACAO_NEGADA', NULL, NULL, NULL, @papel)
            """;
        await using NpgsqlCommand comando = new(Sql, conexao, transacao);
        comando.Parameters.AddWithValue("id", Guid.CreateVersion7());
        comando.Parameters.AddWithValue("tenant", Guid.NewGuid());
        comando.Parameters.AddWithValue("ambiente", Guid.NewGuid());
        comando.Parameters.AddWithValue("tipo", tipo);
        comando.Parameters.AddWithValue("registradaEm", DateTimeOffset.UtcNow);
        comando.Parameters.AddWithValue("papel", papel);
        await comando.ExecuteNonQueryAsync(Token);
    }

    private async Task<T> EscalarAdminAsync<T>(string sql, params (string Nome, object Valor)[] parametros)
    {
        await using NpgsqlConnection conexao = new(A.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(sql, conexao);
        foreach ((string nome, object valor) in parametros)
        {
            comando.Parameters.AddWithValue(nome, valor);
        }

        object? valorLido = await comando.ExecuteScalarAsync(Token);
        return Assert.IsType<T>(valorLido);
    }

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync(Token);
    }
}
