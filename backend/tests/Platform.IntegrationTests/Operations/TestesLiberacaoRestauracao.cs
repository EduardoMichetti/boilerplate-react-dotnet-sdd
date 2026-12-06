namespace Platform.IntegrationTests.Operations;

using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
/// T234 (D47; operations §10.3; data-model §10.2) com PostgreSQL real e as instalações A e B:
/// <c>sessao revogar-todas</c> revoga toda sessão não revogada de A (ticket descartado, <c>Versao</c>
/// incrementada, auditoria preenchida), mantém as já revogadas e não toca B; conflito concorrente desfaz
/// tudo; registros aceitos pelo CHECK; sessão revogada não volta a autorizar; <c>acesso revisar</c> não
/// altera nada e é a única saída com email e nome.
/// </summary>
public sealed class TestesLiberacaoRestauracao(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>, IAsyncLifetime
{
    private const string CodigoInerte = "outro-modulo.x.ler";

    private readonly RelogioControlavel _relogio = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));

    private InstalacaoTestePostgres A => fixture.TenantA;

    private InstalacaoTestePostgres B => fixture.TenantB;

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        await BancoTeste.MigrarAsync(A, _relogio, cancelamento);
        await BancoTeste.MigrarAsync(B, _relogio, cancelamento);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RevogarTodas_RevogaAsNaoRevogadasDeA_MantemAsJaRevogadas_ENaoTocaB()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        DateTimeOffset agora = _relogio.GetUtcNow();
        Guid contaA = await ContasSinteticas.CriarContaAsync(A, _relogio, ContasSinteticas.NovoEmail("revogar.a"), ContasSinteticas.SenhaPadraoA);
        Guid contaB = await ContasSinteticas.CriarContaAsync(B, _relogio, ContasSinteticas.NovoEmail("revogar.b"), ContasSinteticas.SenhaPadraoB);

        Guid ativaA = await InserirSessaoAsync(A, contaA, agora.AddMinutes(-5), revogadaEm: null, cancelamento);
        Guid expiradaNaoRevogadaA = await InserirSessaoAsync(A, contaA, agora.AddDays(-2), revogadaEm: null, cancelamento);
        DateTimeOffset revogacaoAnterior = agora.AddHours(-1);
        Guid jaRevogadaA = await InserirSessaoAsync(A, contaA, agora.AddHours(-2), revogadaEm: revogacaoAnterior, cancelamento);
        Guid ativaB = await InserirSessaoAsync(B, contaB, agora.AddMinutes(-5), revogadaEm: null, cancelamento);

        Dictionary<Guid, SessaoAutenticacao> antesA = await SessoesPorIdAsync(A, cancelamento);
        int naoRevogadasA = antesA.Values.Count(s => s.RevogadaEm is null);
        SessaoAutenticacao antesB = (await SessoesPorIdAsync(B, cancelamento))[ativaB];

        ResultadoOperacao resultado = await RevogarTodasAsync(A, cancelamento);

        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(TipoOperacaoAcesso.RevogarTodasSessoes, resultado.Operacao);
        Assert.Equal(naoRevogadasA, resultado.QuantidadeRevogada);

        Dictionary<Guid, SessaoAutenticacao> depoisA = await SessoesPorIdAsync(A, cancelamento);
        Assert.All(depoisA.Values, s => Assert.NotNull(s.RevogadaEm));
        foreach (Guid id in new[] { ativaA, expiradaNaoRevogadaA })
        {
            SessaoAutenticacao sessao = depoisA[id];
            Assert.Equal(agora, sessao.RevogadaEm);
            Assert.Null(sessao.TicketProtegido);
            Assert.Equal(antesA[id].Versao + 1, sessao.Versao);
            Assert.Equal(agora, sessao.AlteradoEm);
            Assert.Equal(TipoAutor.Operador, sessao.TipoAutorAlteracao);
            Assert.Equal(A.LoginOperadorUm, sessao.AutorAlteracao);
            Assert.Equal(resultado.IdOperacao, sessao.IdOperacaoAlteracao);
        }

        SessaoAutenticacao jaRevogada = depoisA[jaRevogadaA];
        Assert.Equal(revogacaoAnterior, jaRevogada.RevogadaEm);
        Assert.Equal(antesA[jaRevogadaA].Versao, jaRevogada.Versao);
        Assert.Equal(antesA[jaRevogadaA].AlteradoEm, jaRevogada.AlteradoEm);

        SessaoAutenticacao depoisB = (await SessoesPorIdAsync(B, cancelamento))[ativaB];
        Assert.Null(depoisB.RevogadaEm);
        Assert.NotNull(depoisB.TicketProtegido);
        Assert.Equal(antesB.Versao, depoisB.Versao);

        RegistroOperacaoAcesso registro = await RegistroAsync(A, resultado.IdOperacao, cancelamento);
        AssegurarRegistro(registro, TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");
    }

    [Fact]
    public async Task RevogarTodas_ConflitoConcorrente_RollbackTotal_FalhaRegistrada()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        DateTimeOffset agora = _relogio.GetUtcNow();
        Guid conta = await ContasSinteticas.CriarContaAsync(A, _relogio, ContasSinteticas.NovoEmail("conflito"), ContasSinteticas.SenhaPadraoA);
        Guid alvoConcorrente = await InserirSessaoAsync(A, conta, agora.AddMinutes(-3), revogadaEm: null, cancelamento);
        Guid outra = await InserirSessaoAsync(A, conta, agora.AddMinutes(-4), revogadaEm: null, cancelamento);

        BarreiraRevogacao barreira = new(A, alvoConcorrente);
        ResultadoOperacao resultado = await RevogarTodasAsync(A, cancelamento, s => s.AddScoped<IInterceptor>(_ => barreira));

        Assert.True(barreira.Disparada, "A barreira deve disparar na gravação que revoga sessões.");
        Assert.Equal(ResultadoOperacaoAcesso.Falha, resultado.Resultado);
        Assert.Equal("CONFLITO_CONCORRENTE", resultado.Codigo);
        Assert.Null(resultado.QuantidadeRevogada);

        Dictionary<Guid, SessaoAutenticacao> depois = await SessoesPorIdAsync(A, cancelamento);
        Assert.Null(depois[alvoConcorrente].RevogadaEm);
        Assert.Null(depois[outra].RevogadaEm);
        Assert.NotNull(depois[outra].TicketProtegido);

        RegistroOperacaoAcesso registro = await RegistroAsync(A, resultado.IdOperacao, cancelamento);
        AssegurarRegistro(registro, TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Falha, "CONFLITO_CONCORRENTE");
    }

    [Fact]
    public async Task RevogarTodas_InstalacaoAtiva_NegadoRegistradoSemRevogar()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid conta = await ContasSinteticas.CriarContaAsync(A, _relogio, ContasSinteticas.NovoEmail("ativa"), ContasSinteticas.SenhaPadraoA);
        Guid sessao = await InserirSessaoAsync(A, conta, _relogio.GetUtcNow().AddMinutes(-1), revogadaEm: null, cancelamento);

        ResultadoOperacao resultado = await RevogarTodasAsync(A, cancelamento, estado: EstadoTenant.Ativo);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("INSTALACAO_ATIVA", resultado.Codigo);
        Assert.Null((await SessoesPorIdAsync(A, cancelamento))[sessao].RevogadaEm);
        AssegurarRegistro(await RegistroAsync(A, resultado.IdOperacao, cancelamento), TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Negado, "INSTALACAO_ATIVA");
    }

    [Fact]
    public async Task SessaoRevogadaPorRevogarTodas_NaoVoltaAAutorizarDepoisDaReativacao()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        string email = ContasSinteticas.NovoEmail("reativacao");
        await ContasSinteticas.CriarContaAsync(A, _relogio, email, ContasSinteticas.SenhaPadraoA);

        // A API representa a instalação depois de reativada (EstadoTenant=Ativo).
        using FabricaApiInstalacao api = new(A, _relogio);
        using ClienteAcessoHttp cliente = api.CriarClienteAcesso();
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        using (HttpResponseMessage antes = await cliente.MeAsync())
        {
            Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        }

        ResultadoOperacao resultado = await RevogarTodasAsync(A, cancelamento);
        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");

        using HttpResponseMessage depois = await cliente.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, depois.StatusCode);
    }

    [Fact]
    public async Task RevisarAcesso_DepoisDeRevogar_ListaContasSemAlterarNada_EUnicaSaidaComEmailENome()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        DateTimeOffset agora = _relogio.GetUtcNow();
        string emailA = ContasSinteticas.NovoEmail("revisar.a");
        Guid contaA = await ContasSinteticas.CriarContaAsync(A, _relogio, emailA, ContasSinteticas.SenhaPadraoA, nome: "Pessoa Revisada A");
        await ContasSinteticas.ConcederPermissaoDiretaAsync(A, _relogio, contaA, CodigoInerte);
        string emailB = ContasSinteticas.NovoEmail("revisar.b");
        await ContasSinteticas.CriarContaAsync(B, _relogio, emailB, ContasSinteticas.SenhaPadraoB, nome: "Pessoa Revisada B");
        await InserirSessaoAsync(A, contaA, agora.AddMinutes(-2), revogadaEm: null, cancelamento);

        ResultadoOperacao revogacao = await RevogarTodasAsync(A, cancelamento);
        Assert.True(revogacao.Sucesso, $"{revogacao.Codigo} - {revogacao.MensagemDiagnostico}");

        // Expirada e não revogada depois da revogação: não impede a revisão (só expiração efetiva futura impede).
        await InserirSessaoAsync(A, contaA, agora.AddDays(-3), revogadaEm: null, cancelamento);

        string antes = await ImpressaoAcessoAsync(A, cancelamento);
        ResultadoOperacao resultado = await RevisarAsync(A, cancelamento);
        string depois = await ImpressaoAcessoAsync(A, cancelamento);

        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(antes, depois);
        Assert.NotNull(resultado.Contas);
        List<string> emails = resultado.Contas.Select(c => c.Email).ToList();
        Assert.Equal(emails.Order(StringComparer.Ordinal), emails);
        Assert.DoesNotContain(emailB, emails);
        ContaRevisada revisada = Assert.Single(resultado.Contas, c => c.Email == emailA);
        Assert.Equal(contaA, revisada.IdUsuario);
        Assert.Equal("Pessoa Revisada A", revisada.NomeExibicao);
        Assert.True(revisada.Ativa);
        Assert.Contains(new PermissaoRevisada(CodigosPermissao.FundacaoContextoLer, true), revisada.Permissoes);
        Assert.Contains(new PermissaoRevisada(CodigoInerte, false), revisada.Permissoes);

        RegistroOperacaoAcesso registro = await RegistroAsync(A, resultado.IdOperacao, cancelamento);
        AssegurarRegistro(registro, TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");

        // Saída: revisar é a única com email e nome; stderr nunca tem nenhum dos dois.
        (string saidaRevisar, string erroRevisar) = Escrever(resultado);
        using (JsonDocument json = JsonDocument.Parse(saidaRevisar))
        {
            JsonElement conta = json.RootElement.GetProperty("contas").EnumerateArray()
                .Single(c => c.GetProperty("email").GetString() == emailA);
            Assert.Equal("Pessoa Revisada A", conta.GetProperty("nomeExibicao").GetString());
            Assert.Contains(conta.GetProperty("permissoes").EnumerateArray(),
                p => p.GetProperty("codigo").GetString() == CodigoInerte && !p.GetProperty("efetiva").GetBoolean());
        }

        Assert.DoesNotContain(emailA, erroRevisar, StringComparison.Ordinal);
        Assert.DoesNotContain("Pessoa Revisada A", erroRevisar, StringComparison.Ordinal);

        (string saidaRevogar, string erroRevogar) = Escrever(revogacao);
        using (JsonDocument json = JsonDocument.Parse(saidaRevogar))
        {
            Assert.True(json.RootElement.TryGetProperty("quantidadeRevogada", out _));
        }

        Assert.DoesNotContain("@", saidaRevogar, StringComparison.Ordinal);
        Assert.DoesNotContain("Pessoa Revisada", saidaRevogar + erroRevogar, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RevisarAcesso_ComSessaoVigenteNaoRevogada_NegadoRegistrado_SemListarNemAlterar()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        string email = ContasSinteticas.NovoEmail("vigente");
        Guid conta = await ContasSinteticas.CriarContaAsync(A, _relogio, email, ContasSinteticas.SenhaPadraoA, nome: "Pessoa Vigente");
        await InserirSessaoAsync(A, conta, _relogio.GetUtcNow().AddMinutes(-1), revogadaEm: null, cancelamento);

        string antes = await ImpressaoAcessoAsync(A, cancelamento);
        ResultadoOperacao resultado = await RevisarAsync(A, cancelamento);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("SESSOES_NAO_REVOGADAS", resultado.Codigo);
        Assert.Null(resultado.Contas);
        Assert.Equal(antes, await ImpressaoAcessoAsync(A, cancelamento));
        AssegurarRegistro(await RegistroAsync(A, resultado.IdOperacao, cancelamento), TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Negado, "SESSOES_NAO_REVOGADAS");

        (string saida, string erro) = Escrever(resultado);
        Assert.DoesNotContain(email, saida + erro, StringComparison.Ordinal);
        Assert.DoesNotContain("Pessoa Vigente", saida + erro, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RevisarAcesso_InstalacaoAtiva_NegadoRegistrado()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;

        ResultadoOperacao resultado = await RevisarAsync(A, cancelamento, EstadoTenant.Ativo);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("INSTALACAO_ATIVA", resultado.Codigo);
        AssegurarRegistro(await RegistroAsync(A, resultado.IdOperacao, cancelamento), TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Negado, "INSTALACAO_ATIVA");
    }

    private async Task<ResultadoOperacao> RevogarTodasAsync(
        InstalacaoTestePostgres tenant,
        CancellationToken cancelamento,
        Action<IServiceCollection>? substituir = null,
        EstadoTenant estado = EstadoTenant.Inativo)
    {
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, substituirServicos: substituir, estado: estado);
        return await escopo.Servicos.GetRequiredService<CasoUsoRevogarTodasSessoes>().ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, cancelamento);
    }

    private async Task<ResultadoOperacao> RevisarAsync(InstalacaoTestePostgres tenant, CancellationToken cancelamento, EstadoTenant estado = EstadoTenant.Inativo)
    {
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, estado: estado);
        return await escopo.Servicos.GetRequiredService<CasoUsoRevisarAcesso>().ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, cancelamento);
    }

    private static (string Saida, string Erro) Escrever(ResultadoOperacao resultado)
    {
        using StringWriter saida = new();
        using StringWriter erro = new();
        SaidaResultadoJson.Escrever(resultado, saida, erro);
        return (saida.ToString(), erro.ToString());
    }

    private void AssegurarRegistro(RegistroOperacaoAcesso registro, TipoOperacaoAcesso tipo, ResultadoOperacaoAcesso resultado, string codigo)
    {
        Assert.Equal(tipo, registro.TipoOperacao);
        Assert.Equal(resultado, registro.Resultado);
        Assert.Equal(codigo, registro.CodigoResultado);
        Assert.Equal(A.LoginOperadorUm, registro.LoginOperador);
        Assert.Null(registro.IdUsuarioAlvo);
        Assert.Null(registro.CodigoPermissao);
        Assert.Null(registro.RetencaoDias);
        Assert.Null(registro.InstanteCorte);
        Assert.Null(registro.QuantidadeRemovida);
    }

    private static async Task<RegistroOperacaoAcesso> RegistroAsync(InstalacaoTestePostgres tenant, Guid idOperacao, CancellationToken cancelamento)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto(tenant.StringConexaoProprietario);
        return Assert.Single(await owner.OperacoesAcesso.AsNoTracking().Where(r => r.IdOperacao == idOperacao).ToListAsync(cancelamento));
    }

    private static async Task<Dictionary<Guid, SessaoAutenticacao>> SessoesPorIdAsync(InstalacaoTestePostgres tenant, CancellationToken cancelamento)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto(tenant.StringConexaoProprietario);
        return await owner.Sessoes.AsNoTracking().ToDictionaryAsync(s => s.IdSessao, cancelamento);
    }

    /// <summary>Impressão das tabelas de contas, concessões e sessões (prova de que nada mudou).</summary>
    private static async Task<string> ImpressaoAcessoAsync(InstalacaoTestePostgres tenant, CancellationToken cancelamento)
    {
        const string Sql =
            "SELECT concat_ws('|', " +
            "(SELECT md5(coalesce(string_agg(t::text, ',' ORDER BY t::text), '')) FROM access.usuarios t), " +
            "(SELECT md5(coalesce(string_agg(t::text, ',' ORDER BY t::text), '')) FROM access.permissoes_usuario t), " +
            "(SELECT md5(coalesce(string_agg(t::text, ',' ORDER BY t::text), '')) FROM access.sessoes_autenticacao t))";
        await using NpgsqlConnection conexao = new(tenant.StringConexaoProprietario);
        await conexao.OpenAsync(cancelamento);
        await using NpgsqlCommand comando = new(Sql, conexao);
        return (string)(await comando.ExecuteScalarAsync(cancelamento))!;
    }

    private static async Task<Guid> InserirSessaoAsync(
        InstalacaoTestePostgres tenant, Guid idUsuario, DateTimeOffset criadoEm, DateTimeOffset? revogadaEm, CancellationToken cancelamento)
    {
        Guid idSessao = IdentificadorV7.Gerar(criadoEm);
        ContextoOperacaoTeste contexto = ContextoOperacaoTeste.Criar(new RelogioControlavel(criadoEm), TipoAutor.Sistema, "api_runtime");
        await using AcessoTenantDbContext banco = BancoTeste.CriarContexto(tenant.StringConexaoExecucao, contexto);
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
        await banco.SaveChangesAsync(cancelamento);
        return idSessao;
    }

    /// <summary>
    /// Na primeira gravação que revoga sessões, outra conexão registra um uso concorrente na sessão alvo
    /// (incrementa <c>Versao</c>), como a API faria entre a leitura e a gravação da revogação.
    /// </summary>
    private sealed class BarreiraRevogacao(InstalacaoTestePostgres tenant, Guid idSessaoAlvo) : SaveChangesInterceptor
    {
        public bool Disparada { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            bool revoga = eventData.Context?.ChangeTracker.Entries<SessaoAutenticacao>()
                .Any(e => e.State == EntityState.Modified && e.Property(s => s.RevogadaEm).IsModified) ?? false;
            if (revoga && !Disparada)
            {
                Disparada = true;
                await using NpgsqlConnection conexao = new(tenant.StringConexaoProprietario);
                await conexao.OpenAsync(cancellationToken);
                await using NpgsqlCommand comando = new(
                    "UPDATE access.sessoes_autenticacao SET \"Versao\" = \"Versao\" + 1 WHERE \"IdSessao\" = @id",
                    conexao)
                {
                    CommandTimeout = 15,
                };
                comando.Parameters.AddWithValue("id", idSessaoAlvo);
                Assert.Equal(1, await comando.ExecuteNonQueryAsync(cancellationToken));
            }

            return result;
        }
    }
}
