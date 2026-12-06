namespace Platform.ContractTests.Interface;

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Platform.ContractTests.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// T230 (D44; operations §10.1; data-model §10.1): <c>Strict-Transport-Security</c> em toda resposta
/// fora de <c>Development</c> e <c>X-Robots-Tag</c> em toda resposta com <c>Publicacao:NaoIndexar=true</c>,
/// na interface (build sintético), estáticos, API, 404 JSON, health e OpenAPI; CSP, <c>nosniff</c>,
/// <c>Referrer-Policy</c> e cache inalterados.
/// </summary>
public sealed class TestesCabecalhosPublicacao
{
    private const string HstsEsperado = "max-age=31536000";
    private const string RobotsEsperado = "noindex, nofollow";
    private const string ChaveNaoIndexar = "Publicacao:NaoIndexar";
    private const string ChaveVersaoImagem = "Publicacao:VersaoImagem";

    private const string CspEsperada =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    private const string CacheImutavel = "public, max-age=31536000, immutable";

    /// <summary>Caminho, status esperado e <c>Cache-Control</c> esperado (nulo = <c>no-store</c>).</summary>
    public static TheoryData<string, HttpStatusCode, string?> Respostas => new()
    {
        { "/", HttpStatusCode.OK, null },
        { BuildInterfaceSintetico.CaminhoChunk, HttpStatusCode.OK, CacheImutavel },
        { "/api/v1/tenant", HttpStatusCode.OK, null },
        { "/api/inexistente", HttpStatusCode.NotFound, null },
        { "/health/live", HttpStatusCode.OK, null },
        { "/openapi/v1.json", HttpStatusCode.OK, null },
    };

    [Theory]
    [MemberData(nameof(Respostas))]
    public async Task Development_SemConfiguracao_SemHstsESemXRobotsTag(string caminho, HttpStatusCode status, string? cache)
    {
        await using FabricaApiContrato aplicacao = new(ambiente: "Development");

        using HttpResponseMessage resposta = await ObterAsync(aplicacao, caminho);

        AssegurarCabecalhosInalterados(resposta, caminho, status, cache);
        Assert.False(resposta.Headers.Contains("Strict-Transport-Security"), $"{caminho}: HSTS não é enviado em Development.");
        Assert.False(resposta.Headers.Contains("X-Robots-Tag"), $"{caminho}: X-Robots-Tag só com {ChaveNaoIndexar}=true.");
    }

    [Theory]
    [MemberData(nameof(Respostas))]
    public async Task Production_SemNaoIndexar_HstsExatoESemXRobotsTag(string caminho, HttpStatusCode status, string? cache)
    {
        await using FabricaApiContrato aplicacao = new();

        using HttpResponseMessage resposta = await ObterAsync(aplicacao, caminho);

        AssegurarCabecalhosInalterados(resposta, caminho, status, cache);
        AssegurarHstsExato(resposta, caminho);
        Assert.False(resposta.Headers.Contains("X-Robots-Tag"), $"{caminho}: X-Robots-Tag só com {ChaveNaoIndexar}=true.");
    }

    [Theory]
    [MemberData(nameof(Respostas))]
    public async Task Production_ComNaoIndexar_HstsExatoEXRobotsTag(string caminho, HttpStatusCode status, string? cache)
    {
        await using FabricaApiContrato aplicacao = new(configuracao: new Dictionary<string, string?> { [ChaveNaoIndexar] = "true" });

        using HttpResponseMessage resposta = await ObterAsync(aplicacao, caminho);

        AssegurarCabecalhosInalterados(resposta, caminho, status, cache);
        AssegurarHstsExato(resposta, caminho);
        AssegurarRobotsExato(resposta, caminho);
    }

    [Theory]
    [MemberData(nameof(Respostas))]
    public async Task Development_ComNaoIndexar_XRobotsTagSemHsts(string caminho, HttpStatusCode status, string? cache)
    {
        await using FabricaApiContrato aplicacao = new(
            ambiente: "Development",
            configuracao: new Dictionary<string, string?> { [ChaveNaoIndexar] = "TRUE" });

        using HttpResponseMessage resposta = await ObterAsync(aplicacao, caminho);

        AssegurarCabecalhosInalterados(resposta, caminho, status, cache);
        Assert.False(resposta.Headers.Contains("Strict-Transport-Security"), $"{caminho}: HSTS não é enviado em Development.");
        AssegurarRobotsExato(resposta, caminho);
    }

    [Fact]
    public async Task Production_NaoIndexarFalseExplicito_SemXRobotsTag()
    {
        await using FabricaApiContrato aplicacao = new(configuracao: new Dictionary<string, string?> { [ChaveNaoIndexar] = "False" });

        using HttpResponseMessage resposta = await ObterAsync(aplicacao, "/api/v1/tenant");

        AssegurarHstsExato(resposta, "/api/v1/tenant");
        Assert.False(resposta.Headers.Contains("X-Robots-Tag"));
    }

    [Fact]
    public async Task Production_RequisicaoHttp_TambemRecebeHsts_SemDependerDeXForwardedProto()
    {
        await using FabricaApiContrato aplicacao = new();
        using HttpClient cliente = aplicacao.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

        using HttpResponseMessage resposta = await cliente.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        AssegurarHstsExato(resposta, "/health/live");
    }

    [Theory]
    [InlineData(ChaveNaoIndexar, "valor-invalido-publicacao")]
    [InlineData(ChaveVersaoImagem, "valor-invalido-publicacao")]
    public void Production_ValorInvalido_NaoIniciaComDiagnosticoQueCitaSoAChave(string chave, string valor)
    {
        using FabricaApiContrato aplicacao = new(configuracao: new Dictionary<string, string?> { [chave] = valor });

        string diagnostico = aplicacao.ExigirFalhaInicializacao();

        Assert.Contains(chave, diagnostico, StringComparison.Ordinal);
        Assert.DoesNotContain(valor, diagnostico, StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> ObterAsync(FabricaApiContrato aplicacao, string caminho)
    {
        using HttpClient cliente = aplicacao.CriarCliente();
        return await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);
    }

    private static void AssegurarCabecalhosInalterados(HttpResponseMessage resposta, string caminho, HttpStatusCode status, string? cache)
    {
        Assert.True(resposta.StatusCode == status, $"{caminho}: esperado {(int)status}, obtido {(int)resposta.StatusCode}.");
        Assert.Equal(CspEsperada, Assert.Single(resposta.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(resposta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(resposta.Headers.GetValues("Referrer-Policy")));
        if (cache is null)
        {
            Assert.True(resposta.Headers.CacheControl?.NoStore, $"{caminho} deve ser no-store.");
        }
        else
        {
            Assert.Equal(cache, resposta.Headers.CacheControl?.ToString());
        }
    }

    private static void AssegurarHstsExato(HttpResponseMessage resposta, string caminho)
    {
        Assert.True(resposta.Headers.TryGetValues("Strict-Transport-Security", out IEnumerable<string>? valores), $"{caminho}: falta HSTS fora de Development.");
        Assert.Equal(HstsEsperado, Assert.Single(valores));
    }

    private static void AssegurarRobotsExato(HttpResponseMessage resposta, string caminho)
    {
        Assert.True(resposta.Headers.TryGetValues("X-Robots-Tag", out IEnumerable<string>? valores), $"{caminho}: falta X-Robots-Tag com {ChaveNaoIndexar}=true.");
        Assert.Equal(RobotsEsperado, Assert.Single(valores));
    }
}
