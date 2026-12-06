namespace Platform.ContractTests.Interface;

using System.Net;
using System.Text.Json;
using App.Api.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Platform.ContractTests.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// T176 (D22, D26; operations §7–§8): superfície da interface servida pela API com um build
/// sintético no web root — fallback restrito para <c>index.html</c>, cache por tipo de arquivo,
/// 404 Problem Details para arquivos ausentes, ocultos e prefixos reservados, cabeçalhos de
/// segurança em todas as respostas e validação do build na inicialização.
/// </summary>
public sealed class TestesSuperficieInterface
{
    private const string CspEsperada =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    private const string RotaFalhaTeste = "/api/v1/teste-superficie/falha";

    public static TheoryData<string, string> Navegacoes => new()
    {
        { "GET", "/" },
        { "GET", "/entrar" },
        { "GET", "/contexto/qualquer/coisa" },
        { "HEAD", "/" },
        { "HEAD", "/entrar" },
    };

    [Theory]
    [MemberData(nameof(Navegacoes))]
    public async Task NavegacaoSemExtensao_ForaDosPrefixosReservados_ServeIndexNoStore(string metodo, string caminho)
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CriarCliente();

        using HttpResponseMessage resposta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), caminho), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("text/html", resposta.Content.Headers.ContentType?.MediaType);
        Assert.True(resposta.Headers.CacheControl?.NoStore, "index.html deve ser no-store.");
        string corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (metodo == "GET")
        {
            Assert.Contains(BuildInterfaceSintetico.MarcaIndex, corpo, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(corpo);
        }
    }

    [Fact]
    public async Task ChunkComHash_ImutavelPorUmAno()
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CriarCliente();

        using HttpResponseMessage resposta = await cliente.GetAsync(BuildInterfaceSintetico.CaminhoChunk, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", resposta.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task OutroArquivoEstaticoDaRaiz_NoStore()
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CriarCliente();

        using HttpResponseMessage resposta = await cliente.GetAsync(BuildInterfaceSintetico.CaminhoArquivoRaiz, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.True(resposta.Headers.CacheControl?.NoStore, "Arquivo da raiz deve ser no-store.");
    }

    [Theory]
    [InlineData("/assets/velho.js")]
    [InlineData("/.vite/id-build.txt")]
    [InlineData("/.vite/manifest.json")]
    public async Task ArquivoInexistenteOuComPontoInicial_Retorna404ProblemDetails(string caminho)
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CriarCliente();

        using HttpResponseMessage resposta = await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);

        await AssegurarNaoEncontradoAsync(resposta);
    }

    public static TheoryData<string, string> PrefixosReservados => new()
    {
        { "GET", "/api/v1/inexistente" },
        { "GET", "/api" },
        { "POST", "/api/v1/inexistente" },
        { "GET", "/openapi/x" },
        { "GET", "/health/x" },
        { "GET", "/health" },
        { "DELETE", "/health/x" },
    };

    [Theory]
    [MemberData(nameof(PrefixosReservados))]
    public async Task CaminhoInexistenteSobPrefixoReservado_Retorna404NotFoundJson_NuncaHtml(string metodo, string caminho)
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CriarCliente();
        using HttpRequestMessage requisicao = new(new HttpMethod(metodo), caminho);
        requisicao.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");

        using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);

        await AssegurarNaoEncontradoAsync(resposta);
    }

    public static TheoryData<string, string> RespostasDeTodosOsTipos => new()
    {
        { "GET", "/" },
        { "GET", BuildInterfaceSintetico.CaminhoChunk },
        { "GET", "/assets/velho.js" },
        { "GET", "/api/v1/inexistente" },
        { "GET", "/api/v1/me" },
        { "GET", "/api/v1/tenant" },
        { "GET", RotaFalhaTeste },
        { "GET", "/health/live" },
        { "GET", "/health/ready" },
        { "GET", "/openapi/v1.json" },
    };

    [Theory]
    [MemberData(nameof(RespostasDeTodosOsTipos))]
    public async Task TodaResposta_TemCspNosniffEReferrerPolicyEHsts(string metodo, string caminho)
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = CriarClienteComRotaDeFalha(aplicacao);

        using HttpResponseMessage resposta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), caminho), TestContext.Current.CancellationToken);

        Assert.Equal(CspEsperada, Assert.Single(resposta.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(resposta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(resposta.Headers.GetValues("Referrer-Policy")));
        // L4 (D44, T230): fora de Development, toda resposta leva HSTS.
        Assert.Equal("max-age=31536000", Assert.Single(resposta.Headers.GetValues("Strict-Transport-Security")));
    }

    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/tenant")]
    [InlineData(RotaFalhaTeste)]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/openapi/v1.json")]
    public async Task TodaRespostaDaApiOpenApiEHealth_NoStore(string caminho)
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = CriarClienteComRotaDeFalha(aplicacao);

        using HttpResponseMessage resposta = await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);

        Assert.True(resposta.Headers.CacheControl?.NoStore, $"{caminho} ({(int)resposta.StatusCode}) deve ser no-store.");
    }

    [Fact]
    public async Task ErroDoFramework_Retorna500ProblemDetailsComCabecalhos()
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = CriarClienteComRotaDeFalha(aplicacao);

        using HttpResponseMessage resposta = await cliente.GetAsync(RotaFalhaTeste, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(CspEsperada, Assert.Single(resposta.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task EstaticosEFallback_RespondemComBancoIndisponivelECookieInvalido_SemConsultarMarcadorOuSessao()
    {
        VerificadorIdentidadeBancoFake verificador = new(() => throw new TimeoutException("Banco indisponível."));
        await using FabricaApiContrato aplicacao = new(verificador: verificador);
        using HttpClient cliente = aplicacao.CriarCliente();
        cliente.DefaultRequestHeaders.Add("Cookie", "__Host-bps-session=cookie-invalido; __Host-bps-csrf=outro");

        foreach (string caminho in new[] { "/", "/entrar", BuildInterfaceSintetico.CaminhoChunk, BuildInterfaceSintetico.CaminhoArquivoRaiz })
        {
            using HttpResponseMessage resposta = await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);
            Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{caminho}: {(int)resposta.StatusCode}");
            Assert.False(resposta.Headers.Contains("Set-Cookie"));
        }

        Assert.Equal(0, verificador.Leituras);
    }

    public static TheoryData<bool, bool, string> BuildsIncompletos => new()
    {
        { false, true, BuildInterfaceSintetico.IdBuildPadrao },
        { true, false, BuildInterfaceSintetico.IdBuildPadrao },
        { true, true, "nao-e-um-id-de-build" },
    };

    [Theory]
    [MemberData(nameof(BuildsIncompletos))]
    public void Production_SemIndexOuSemIdBuildValido_NaoInicia_ComDiagnosticoSemCaminhoAbsoluto(bool comIndex, bool comIdBuild, string idBuild)
    {
        using BuildInterfaceSintetico build = new(comIndex, comIdBuild, idBuild);
        using FabricaApiContrato aplicacao = new(build: build);

        string diagnostico = aplicacao.ExigirFalhaInicializacao();

        Assert.Contains("interface", diagnostico, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(build.Diretorio, diagnostico, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Path.GetFileName(build.Diretorio), diagnostico, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testes")]
    public async Task DevelopmentOuTestes_SemBuild_IniciaENavegacoesRetornam404Json(string ambiente)
    {
        await using FabricaApiContrato aplicacao = new(ambiente: ambiente, semBuild: true);
        using HttpClient cliente = aplicacao.CriarCliente();

        using (HttpResponseMessage vivo = await cliente.GetAsync("/health/live", TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, vivo.StatusCode);
        }

        foreach (string caminho in new[] { "/", "/entrar", "/index.html" })
        {
            using HttpResponseMessage resposta = await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);
            await AssegurarNaoEncontradoAsync(resposta);
        }
    }

    private static HttpClient CriarClienteComRotaDeFalha(FabricaApiContrato aplicacao) =>
        aplicacao.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IConfiguradorRotasTeste, RotaDeFalha>()))
            .CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false });

    private static async Task AssegurarNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(resposta.StatusCode == HttpStatusCode.NotFound, $"Esperado 404, obtido {(int)resposta.StatusCode}: {corpo}");
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        Assert.True(resposta.Headers.CacheControl?.NoStore, "404 deve ser no-store.");
        Assert.DoesNotContain("<html", corpo, StringComparison.OrdinalIgnoreCase);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        Assert.Equal("NOT_FOUND", documento.RootElement.GetProperty("code").GetString());
        Assert.Matches("^[0-9a-f]{32}$", documento.RootElement.GetProperty("traceId").GetString()!);
    }

    private sealed class RotaDeFalha : IConfiguradorRotasTeste
    {
        public void Configurar(RouteGroupBuilder grupo) =>
            grupo.MapGet("/teste-superficie/falha", IResult () => throw new InvalidOperationException("Falha sintética do teste."));
    }
}
