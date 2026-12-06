namespace Platform.UnitTests.Configuration;

using Platform.Application.Configuration;
using Xunit;

/// <summary>
/// T241 (operations §10.2): linha <c>AplicacaoIniciada</c> de <c>Platform.Operations</c> e da factory de design —
/// versão lida de forma estrita, ambiente do processo e nada além disso.
/// </summary>
public sealed class TestesRegistroAplicacaoIniciada
{
    [Theory]
    [InlineData("sha-0123456789ab", "sha-0123456789ab")]
    [InlineData("local", "local")]
    [InlineData(null, "local")]
    [InlineData("", "local")]
    public void Formatar_TemEventoVersaoEAmbiente(string? bruta, string esperada)
    {
        string linha = RegistroAplicacaoIniciada.Formatar(bruta, "Production");

        Assert.Equal($"[AplicacaoIniciada] EventId=1003; VersaoImagem={esperada}; Ambiente=Production", linha);
    }

    [Fact]
    public void Formatar_VersaoInvalida_FalhaCitandoSoAChave()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => RegistroAplicacaoIniciada.Formatar("valor-invalido-publicacao", "Production"));

        Assert.Contains("Publicacao:VersaoImagem", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-invalido-publicacao", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Staging", "Development", "Staging")]
    [InlineData(null, "Development", "Development")]
    [InlineData("", "Development", "Development")]
    [InlineData(null, null, "Production")]
    [InlineData("", "", "Production")]
    public void AmbienteDoProcesso_DotnetDepoisAspnetDepoisProduction(string? dotnet, string? aspnet, string esperado)
    {
        Dictionary<string, string?> variaveis = new() { ["DOTNET_ENVIRONMENT"] = dotnet, ["ASPNETCORE_ENVIRONMENT"] = aspnet };

        Assert.Equal(esperado, RegistroAplicacaoIniciada.AmbienteDoProcesso(nome => variaveis.GetValueOrDefault(nome)));
    }
}
