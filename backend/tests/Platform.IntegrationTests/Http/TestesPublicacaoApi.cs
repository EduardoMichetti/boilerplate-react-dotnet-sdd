namespace Platform.IntegrationTests.Http;

using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// T232 (D41, D45; operations §10.2; data-model §10.1): log <c>EventId 1003 AplicacaoIniciada</c> uma vez,
/// com a versão da imagem e o ambiente e sem conexão, segredo ou <c>IdTenant</c>; nenhuma resposta anônima
/// expõe a versão; com <c>CabecalhosEncaminhados:ProxiesConfiaveis</c> em CIDR, <c>X-Forwarded-For</c> de um
/// remetente da rede define a partição do limite de login, e de um remetente fora da rede é ignorado.
/// </summary>
public sealed class TestesPublicacaoApi(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string VersaoTeste = "sha-0123456789ab";
    private const string RedeProxy = "10.0.12.0/24";
    private const string RemetenteNaRede = "10.0.12.7";
    private const string RemetenteForaDaRede = "192.0.2.10";

    [Fact]
    public async Task AplicacaoIniciada_RegistradaUmaVez_ComVersaoEAmbiente_SemConexaoSegredoOuTenant()
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            Extras = new Dictionary<string, string?> { ["Publicacao:VersaoImagem"] = VersaoTeste },
        });
        ClienteAcessoHttp cliente = CriarCliente(api);
        Assert.Equal(HttpStatusCode.OK, await cliente.ObterTokenAsync());
        using (HttpResponseMessage tenant = await cliente.EnviarAsync(HttpMethod.Get, "/api/v1/tenant"))
        {
            Assert.Equal(HttpStatusCode.OK, tenant.StatusCode);
        }

        EntradaLog entrada = Assert.Single(api.Logs.Entradas, e => e.Evento.Id == 1003);
        Assert.Equal("AplicacaoIniciada", entrada.Evento.Name);
        Assert.Equal(LogLevel.Information, entrada.Nivel);
        Assert.Contains($"VersaoImagem={VersaoTeste}", entrada.Estado, StringComparison.Ordinal);
        Assert.Contains("Ambiente=Development", entrada.Estado, StringComparison.Ordinal);
        AssegurarSemDadosDaInstalacao(entrada.TextoCompleto);
    }

    [Fact]
    public void AplicacaoIniciada_SemVersaoConfigurada_RegistraLocal()
    {
        FabricaApiInstalacao api = CriarApi(A);
        _ = CriarCliente(api);

        EntradaLog entrada = Assert.Single(api.Logs.Entradas, e => e.Evento.Id == 1003);
        Assert.Contains("VersaoImagem=local", entrada.Estado, StringComparison.Ordinal);
        AssegurarSemDadosDaInstalacao(entrada.TextoCompleto);
    }

    [Fact]
    public async Task NenhumaRespostaAnonima_ContemAVersao()
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            Extras = new Dictionary<string, string?> { ["Publicacao:VersaoImagem"] = VersaoTeste },
        });
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.ObterTokenAsync();
        string hash = VersaoTeste["sha-".Length..];

        List<(HttpMethod Metodo, string Caminho, string? Corpo)> requisicoes =
        [
            (HttpMethod.Get, "/api/v1/tenant", null),
            (HttpMethod.Get, ClienteAcessoHttp.RotaAntiforgery, null),
            (HttpMethod.Get, ClienteAcessoHttp.RotaMe, null),
            (HttpMethod.Get, ClienteAcessoHttp.RotaContexto, null),
            (HttpMethod.Post, ClienteAcessoHttp.RotaSessoes, JsonSerializer.Serialize(new { email = "ninguem@teste.local", password = "Qualquer#2026x" })),
            (HttpMethod.Get, "/api/inexistente", null),
            (HttpMethod.Get, "/health/live", null),
            (HttpMethod.Get, "/health/ready", null),
            (HttpMethod.Get, "/openapi/v1.json", null),
            (HttpMethod.Get, "/", null),
        ];

        foreach ((HttpMethod metodo, string caminho, string? corpo) in requisicoes)
        {
            using HttpResponseMessage resposta = await cliente.EnviarAsync(metodo, caminho, corpo);
            string texto = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            string cabecalhos = string.Join('\n', resposta.Headers.Concat(resposta.Content.Headers).Select(h => $"{h.Key}: {string.Join(',', h.Value)}"));
            Assert.False(texto.Contains(hash, StringComparison.OrdinalIgnoreCase), $"{metodo} {caminho}: corpo contém a versão.");
            Assert.False(cabecalhos.Contains(hash, StringComparison.OrdinalIgnoreCase), $"{metodo} {caminho}: cabeçalho contém a versão.");
        }
    }

    [Fact]
    public async Task RemetenteNaRedeConfiavel_XForwardedForDefineAParticaoDoLimiteDeLogin()
    {
        FabricaApiInstalacao api = CriarApiComRemetente(RemetenteNaRede);
        ClienteAcessoHttp cliente = CriarCliente(api);
        Assert.Equal(HttpStatusCode.OK, await cliente.ObterTokenAsync());

        for (int tentativa = 1; tentativa <= 5; tentativa++)
        {
            using HttpResponseMessage permitido = await LoginEncaminhadoAsync(cliente, "198.51.100.1");
            await AssegurarProblemaAsync(permitido, HttpStatusCode.Unauthorized, "AUTH_INVALID");
        }

        using (HttpResponseMessage limitado = await LoginEncaminhadoAsync(cliente, "198.51.100.1"))
        {
            await AssegurarProblemaAsync(limitado, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        }

        using HttpResponseMessage outroCliente = await LoginEncaminhadoAsync(cliente, "198.51.100.2");
        await AssegurarProblemaAsync(outroCliente, HttpStatusCode.Unauthorized, "AUTH_INVALID");
    }

    [Fact]
    public async Task RemetenteForaDaRedeConfiavel_XForwardedForIgnorado()
    {
        FabricaApiInstalacao api = CriarApiComRemetente(RemetenteForaDaRede);
        ClienteAcessoHttp cliente = CriarCliente(api);
        Assert.Equal(HttpStatusCode.OK, await cliente.ObterTokenAsync());
        List<HttpStatusCode> status = [];

        for (int tentativa = 1; tentativa <= 6; tentativa++)
        {
            using HttpResponseMessage resposta = await LoginEncaminhadoAsync(cliente, $"198.51.100.{tentativa}");
            status.Add(resposta.StatusCode);
        }

        Assert.All(status.Take(5), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, status[5]);
    }

    private static Task<HttpResponseMessage> LoginEncaminhadoAsync(ClienteAcessoHttp cliente, string ipEncaminhado) =>
        cliente.EnviarAsync(
            HttpMethod.Post,
            ClienteAcessoHttp.RotaSessoes,
            JsonSerializer.Serialize(new { email = ContasSinteticas.NovoEmail("proxy"), password = "Qualquer#2026x" }),
            r => r.Headers.TryAddWithoutValidation("X-Forwarded-For", ipEncaminhado));

    private FabricaApiInstalacao CriarApiComRemetente(string remetente) => CriarApi(A, new OpcoesFabricaApi
    {
        LimiteLogin = null,
        Extras = new Dictionary<string, string?> { ["CabecalhosEncaminhados:ProxiesConfiaveis"] = RedeProxy },
        ServicosTeste = s => s.AddSingleton<IStartupFilter>(new FiltroRemetenteSimulado(IPAddress.Parse(remetente))),
    });

    private void AssegurarSemDadosDaInstalacao(string texto)
    {
        Assert.DoesNotContain(A.StringConexaoExecucao, texto, StringComparison.Ordinal);
        Assert.DoesNotContain(A.NomeBancoDados, texto, StringComparison.Ordinal);
        Assert.DoesNotContain(A.IdTenant.ToString(), texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Host=", texto, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Define <c>RemoteIpAddress</c> antes do pipeline (o <c>TestServer</c> o deixa nulo), simulando o
    /// endereço do proxy na rede isolada.
    /// </summary>
    /// <param name="remetente">Endereço do remetente simulado.</param>
    private sealed class FiltroRemetenteSimulado(IPAddress remetente) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> proximo) => aplicacao =>
        {
            aplicacao.Use((contexto, seguinte) =>
            {
                contexto.Connection.RemoteIpAddress = remetente;
                return seguinte(contexto);
            });
            proximo(aplicacao);
        };
    }
}
