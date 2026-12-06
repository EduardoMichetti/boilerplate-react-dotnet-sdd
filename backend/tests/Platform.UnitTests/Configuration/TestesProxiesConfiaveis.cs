namespace Platform.UnitTests.Configuration;

using System.Net;
using App.Api.Access;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using IPNetwork = System.Net.IPNetwork;

/// <summary>
/// T231: <c>CabecalhosEncaminhados:ProxiesConfiaveis</c> aceita IP e CIDR (data-model §10.1, D45);
/// IPs vão para <c>KnownProxies</c> e redes para <c>KnownIPNetworks</c>; vazio continua significando
/// "não processar <c>X-Forwarded-*</c>".
/// </summary>
public sealed class TestesProxiesConfiaveis
{
    private const string Chave = "CabecalhosEncaminhados:ProxiesConfiaveis";

    private static IConfiguration Configuracao(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    private static ForwardedHeadersOptions OpcoesEncaminhadas(ProxiesConfiaveis proxies)
    {
        ServiceCollection servicos = new();
        servicos.AddOptions();
        servicos.AdicionarCabecalhosEncaminhados(proxies);
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        return provedor.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }

    [Theory]
    [InlineData("10.0.12.5")]
    [InlineData("fd00::5")]
    public void EnderecoIp_VaiParaEnderecos(string valor)
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(Configuracao(new() { [Chave] = valor }));

        Assert.Equal([IPAddress.Parse(valor)], proxies.Enderecos);
        Assert.Empty(proxies.Redes);
    }

    [Theory]
    [InlineData("10.0.12.0/24")]
    [InlineData("fd00::/64")]
    [InlineData("10.0.12.5/32")]
    public void RedeCidr_VaiParaRedes(string valor)
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(Configuracao(new() { [Chave] = valor }));

        Assert.Equal([IPNetwork.Parse(valor)], proxies.Redes);
        Assert.Empty(proxies.Enderecos);
    }

    [Fact]
    public void ListaSeparadaPorVirgula_MisturaIpECidr()
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(
            Configuracao(new() { [Chave] = "10.0.12.5, 10.0.12.0/24 ,fd00::/64" }));

        Assert.Equal([IPAddress.Parse("10.0.12.5")], proxies.Enderecos);
        Assert.Equal([IPNetwork.Parse("10.0.12.0/24"), IPNetwork.Parse("fd00::/64")], proxies.Redes);
    }

    [Fact]
    public void ListaEmArray_MisturaIpECidr()
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(Configuracao(new()
        {
            [$"{Chave}:0"] = "10.0.12.0/24",
            [$"{Chave}:1"] = "10.0.12.5",
        }));

        Assert.Equal([IPAddress.Parse("10.0.12.5")], proxies.Enderecos);
        Assert.Equal([IPNetwork.Parse("10.0.12.0/24")], proxies.Redes);
    }

    [Theory]
    [InlineData("10.0.12.0/33")]
    [InlineData("fd00::/129")]
    [InlineData("10.0.12.0/")]
    [InlineData("10.0.12.0/abc")]
    [InlineData("texto")]
    [InlineData("10.0.12.0/24, texto")]
    public void EntradaInvalida_ImpedeInicializacaoComDiagnosticoQueCitaSoAChave(string valor)
    {
        InvalidOperationException excecao = Assert.Throws<InvalidOperationException>(
            () => ConfiguracaoLimiteLogin.LerProxiesConfiaveis(Configuracao(new() { [Chave] = valor })));

        Assert.Contains(Chave, excecao.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("texto", excecao.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.12", excecao.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AusenteOuVazio_NaoProcessaCabecalhosEncaminhados(string? valor)
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(Configuracao(new() { [Chave] = valor }));

        Assert.True(proxies.Vazio);
        Assert.Equal(ForwardedHeaders.None, OpcoesEncaminhadas(proxies).ForwardedHeaders);
    }

    [Fact]
    public void EnderecosVaoParaKnownProxiesERedesParaKnownIPNetworks()
    {
        ProxiesConfiaveis proxies = ConfiguracaoLimiteLogin.LerProxiesConfiaveis(
            Configuracao(new() { [Chave] = "10.0.12.5,10.0.12.0/24" }));

        ForwardedHeadersOptions opcoes = OpcoesEncaminhadas(proxies);

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, opcoes.ForwardedHeaders);
        Assert.Equal([IPAddress.Parse("10.0.12.5")], opcoes.KnownProxies);
        Assert.Equal([IPNetwork.Parse("10.0.12.0/24")], opcoes.KnownIPNetworks);
    }
}
