namespace Platform.IntegrationTests.Tenancy;

using System.Net;
using System.Text.Json;
using Npgsql;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// T177 (D23, operations §7): <c>GET /api/v1/tenant</c> anônima devolve só
/// <c>{ id, displayName, buildId }</c> com instalação ativa ou inativa, ignora
/// <c>X-Tenant-Id</c> e cookies (sem consultar sessões nem registrar uso), responde 503 genérico
/// quando configuração, marcador ou banco não conferem, e nunca emite cookie.
/// </summary>
public sealed class TestesIdentidadePublicaTenant(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string Rota = "/api/v1/tenant";
    private const string IdMigracaoFutura = "29991231000000_MigracaoTenantPublicoFutura";

    public static TheoryData<EstadoTenant> Estados => [EstadoTenant.Ativo, EstadoTenant.Inativo];

    [Theory]
    [MemberData(nameof(Estados))]
    public async Task AtivaOuInativa_Retorna200ComIdentidadeSemRevelarEstado(EstadoTenant estado)
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi { Estado = estado });
        using HttpClient cliente = api.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(Rota, TestContext.Current.CancellationToken);

        JsonElement corpo = await AssegurarIdentidadeAsync(resposta, A);
        Assert.Equal("sem-interface", corpo.GetProperty("buildId").GetString());
    }

    public static TheoryData<string> CabecalhosTenant => ["AUSENTE", "nao-e-uuid", "00000000-0000-0000-0000-000000000000", "ID-DE-B"];

    [Theory]
    [MemberData(nameof(CabecalhosTenant))]
    public async Task CabecalhoTenantAusenteInvalidoOuDeOutraInstalacao_EIgnorado(string valor)
    {
        FabricaApiInstalacao api = CriarApi(A);
        using HttpClient cliente = api.CreateClient();
        using HttpRequestMessage requisicao = new(HttpMethod.Get, Rota);
        if (valor != "AUSENTE")
        {
            requisicao.Headers.TryAddWithoutValidation("X-Tenant-Id", valor == "ID-DE-B" ? B.IdTenant.ToString() : valor);
        }

        using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);

        await AssegurarIdentidadeAsync(resposta, A);
    }

    [Fact]
    public async Task CookieInvalido_EIgnoradoSemConsultarSessoes()
    {
        FabricaApiInstalacao api = CriarApi(A);
        using HttpClient cliente = api.CreateClient();
        using HttpRequestMessage requisicao = new(HttpMethod.Get, Rota);
        requisicao.Headers.TryAddWithoutValidation("Cookie", "bps-session=cookie-invalido; __Host-bps-session=outro-invalido");

        using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);

        await AssegurarIdentidadeAsync(resposta, A);
        Assert.DoesNotContain(api.ComandosSql, sql => sql.Contains("sessoes_autenticacao", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SessaoValidaEnviadaJunto_NaoRegistraUso()
    {
        FabricaApiInstalacao api = CriarApi(A);
        string email = ContasSinteticas.NovoEmail("tenant-publico");
        Guid idUsuario = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        SessaoAutenticacao antes = await api.SessaoCorrenteAsync(idUsuario);

        // Além do intervalo mínimo entre escritas de uso: uma rota que registrasse uso gravaria agora.
        Relogio.DefinirAgora(InstanteInicial.AddMinutes(5));
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, Rota);

        await AssegurarIdentidadeAsync(resposta, A);
        SessaoAutenticacao depois = await api.SessaoCorrenteAsync(idUsuario);
        Assert.Equal(antes.UltimoUsoEm, depois.UltimoUsoEm);
        Assert.Equal(antes.Versao, depois.Versao);
    }

    [Fact]
    public async Task ComBuild_DevolveIdDoBuild_EInstalacoesDevolvemSoAPropriaIdentidade()
    {
        using BuildInterfaceSintetico build = new();
        FabricaApiInstalacao apiA = CriarApi(A, new OpcoesFabricaApi { DiretorioWebRoot = build.Diretorio });
        FabricaApiInstalacao apiB = CriarApi(B, new OpcoesFabricaApi { DiretorioWebRoot = build.Diretorio });
        using HttpClient clienteA = apiA.CreateClient();
        using HttpClient clienteB = apiB.CreateClient();

        using HttpResponseMessage respostaA = await clienteA.GetAsync(Rota, TestContext.Current.CancellationToken);
        using HttpResponseMessage respostaB = await clienteB.GetAsync(Rota, TestContext.Current.CancellationToken);

        JsonElement corpoA = await AssegurarIdentidadeAsync(respostaA, A);
        JsonElement corpoB = await AssegurarIdentidadeAsync(respostaB, B);
        Assert.Equal(BuildInterfaceSintetico.IdBuildPadrao, corpoA.GetProperty("buildId").GetString());
        Assert.Matches("^[0-9a-f]{32}$", corpoB.GetProperty("buildId").GetString()!);
        Assert.NotEqual(corpoA.GetProperty("id").GetGuid(), corpoB.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task MarcadorDivergente_Retorna503Generico()
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi { IdTenantConfigurado = Guid.NewGuid() });
        using HttpClient cliente = api.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(Rota, TestContext.Current.CancellationToken);

        await AssegurarIndisponivelAsync(resposta);
    }

    [Fact]
    public async Task BancoIndisponivel_Retorna503Generico()
    {
        NpgsqlConnectionStringBuilder conexao = new(A.StringConexaoExecucao)
        {
            Host = "127.0.0.1",
            Port = 1,
            Timeout = 1,
            CommandTimeout = 1,
        };
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            Extras = new Dictionary<string, string?> { ["StringsConexao:BancoApp"] = conexao.ConnectionString },
        });
        using HttpClient cliente = api.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(Rota, TestContext.Current.CancellationToken);

        await AssegurarIndisponivelAsync(resposta);
    }

    [Fact]
    public async Task ConfiguracaoInvalida_Retorna503Generico()
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            Extras = new Dictionary<string, string?> { ["NomeExibicaoTenant"] = new string('x', 121) },
        });
        using HttpClient cliente = api.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(Rota, TestContext.Current.CancellationToken);

        await AssegurarIndisponivelAsync(resposta);
    }

    [Fact]
    public async Task HistoricoDeMigrationsDesconhecido_Retorna503Generico()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        await ExecutarComoProprietarioAsync(
            $"INSERT INTO foundation.\"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('{IdMigracaoFutura}', '10.0.12')",
            cancelamento);
        try
        {
            FabricaApiInstalacao api = CriarApi(A);
            using HttpClient cliente = api.CreateClient();

            using HttpResponseMessage resposta = await cliente.GetAsync(Rota, cancelamento);

            await AssegurarIndisponivelAsync(resposta);
        }
        finally
        {
            await ExecutarComoProprietarioAsync(
                $"DELETE FROM foundation.\"__EFMigrationsHistory\" WHERE \"MigrationId\" = '{IdMigracaoFutura}'",
                cancelamento);
        }
    }

    private async Task ExecutarComoProprietarioAsync(string sql, CancellationToken cancelamento)
    {
        await using NpgsqlConnection conexao = new(A.StringConexaoProprietario);
        await conexao.OpenAsync(cancelamento);
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync(cancelamento);
    }

    private static async Task<JsonElement> AssegurarIdentidadeAsync(HttpResponseMessage resposta, InstalacaoTestePostgres instalacao)
    {
        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);
        Assert.False(resposta.Headers.Contains("Set-Cookie"), "GET /api/v1/tenant não emite cookies.");
        Assert.Equal(
            ["buildId", "displayName", "id"],
            corpo.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(instalacao.IdTenant, corpo.GetProperty("id").GetGuid());
        string nome = corpo.GetProperty("displayName").GetString()!;
        Assert.InRange(nome.Length, 1, 120);
        string idBuild = corpo.GetProperty("buildId").GetString()!;
        Assert.True(idBuild == "sem-interface" || System.Text.RegularExpressions.Regex.IsMatch(idBuild, "^[0-9a-f]{32}$"), idBuild);
        return corpo;
    }

    private static async Task AssegurarIndisponivelAsync(HttpResponseMessage resposta)
    {
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.ServiceUnavailable, "DEPENDENCY_UNAVAILABLE");
        Assert.False(resposta.Headers.Contains("Set-Cookie"));
        Assert.False(problema.TryGetProperty("errors", out _));
        string texto = problema.GetRawText();
        Assert.DoesNotContain("Host=", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Inativ", texto, StringComparison.OrdinalIgnoreCase);
    }
}
