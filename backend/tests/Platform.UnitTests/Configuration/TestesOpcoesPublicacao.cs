namespace Platform.UnitTests.Configuration;

using Microsoft.Extensions.Options;
using Platform.Application.Configuration;
using Xunit;

/// <summary>
/// T231: leitura estrita de <c>Publicacao:NaoIndexar</c> e <c>Publicacao:VersaoImagem</c>
/// (data-model §10.1, D41, D44), no padrão de <see cref="OpcoesSessao"/>: texto bruto +
/// validador com diagnóstico que cita só a chave.
/// </summary>
public sealed class TestesOpcoesPublicacao
{
    private const string SegredoOutraChave = "SenhaQueNaoPodeVazar123";

    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    [InlineData("TRUE")]
    [InlineData("tRuE")]
    public void NaoIndexar_AceitaTrueEmQualquerCaixa(string bruto)
    {
        OpcoesPublicacao opcoes = new() { NaoIndexarBruto = bruto };

        Assert.True(new ValidadorOpcoesPublicacao().Validate(null, opcoes).Succeeded);
        Assert.True(opcoes.NaoIndexar);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("False")]
    [InlineData("FALSE")]
    [InlineData("fAlSe")]
    public void NaoIndexar_AceitaFalseEmQualquerCaixa(string bruto)
    {
        OpcoesPublicacao opcoes = new() { NaoIndexarBruto = bruto };

        Assert.True(new ValidadorOpcoesPublicacao().Validate(null, opcoes).Succeeded);
        Assert.False(opcoes.NaoIndexar);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NaoIndexar_AusenteOuVazioEhFalse(string? bruto)
    {
        OpcoesPublicacao opcoes = new() { NaoIndexarBruto = bruto };

        Assert.True(new ValidadorOpcoesPublicacao().Validate(null, opcoes).Succeeded);
        Assert.False(opcoes.NaoIndexar);
    }

    [Theory]
    [InlineData("sim")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData(" true")]
    [InlineData("true ")]
    [InlineData("   ")]
    [InlineData("yes")]
    [InlineData(SegredoOutraChave)]
    public void NaoIndexar_RejeitaOutroValorComDiagnosticoQueCitaSoAChave(string bruto)
    {
        OpcoesPublicacao opcoes = new() { NaoIndexarBruto = bruto, VersaoImagemBruta = "sha-0123456789ab" };

        ValidateOptionsResult resultado = new ValidadorOpcoesPublicacao().Validate(null, opcoes);

        Assert.True(resultado.Failed);
        string mensagem = resultado.FailureMessage;
        Assert.Contains("Publicacao:NaoIndexar", mensagem, StringComparison.Ordinal);
        Assert.DoesNotContain(SegredoOutraChave, mensagem, StringComparison.Ordinal);
        Assert.DoesNotContain("sha-0123456789ab", mensagem, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => opcoes.NaoIndexar);
    }

    [Theory]
    [InlineData("sha-a1b2c3d4e5f6")]
    [InlineData("sha-0123456789ab")]
    [InlineData("local")]
    public void VersaoImagem_AceitaShaCom12HexMinusculosOuLocal(string bruto)
    {
        OpcoesPublicacao opcoes = new() { VersaoImagemBruta = bruto };

        Assert.True(new ValidadorOpcoesPublicacao().Validate(null, opcoes).Succeeded);
        Assert.Equal(bruto, opcoes.VersaoImagem);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void VersaoImagem_AusenteOuVaziaEhLocal(string? bruto)
    {
        OpcoesPublicacao opcoes = new() { VersaoImagemBruta = bruto };

        Assert.True(new ValidadorOpcoesPublicacao().Validate(null, opcoes).Succeeded);
        Assert.Equal("local", opcoes.VersaoImagem);
    }

    [Theory]
    [InlineData("sha-")]
    [InlineData("sha-a1b2c3")]
    [InlineData("sha-a1b2c3d4e5f60")]
    [InlineData("a1b2c3d4e5f6")]
    [InlineData("SHA-a1b2c3d4e5f6")]
    [InlineData("sha-A1B2C3D4E5F6")]
    [InlineData("sha-g1b2c3d4e5f6")]
    [InlineData(" sha-a1b2c3d4e5f6")]
    [InlineData("sha-a1b2c3d4e5f6 ")]
    [InlineData("LOCAL")]
    [InlineData("latest")]
    [InlineData(SegredoOutraChave)]
    public void VersaoImagem_RejeitaOutroFormatoComDiagnosticoQueCitaSoAChave(string bruto)
    {
        OpcoesPublicacao opcoes = new() { VersaoImagemBruta = bruto, NaoIndexarBruto = "true" };

        ValidateOptionsResult resultado = new ValidadorOpcoesPublicacao().Validate(null, opcoes);

        Assert.True(resultado.Failed);
        string mensagem = resultado.FailureMessage;
        Assert.Contains("Publicacao:VersaoImagem", mensagem, StringComparison.Ordinal);
        Assert.DoesNotContain(SegredoOutraChave, mensagem, StringComparison.Ordinal);
        Assert.DoesNotContain("Publicacao:NaoIndexar", mensagem, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => opcoes.VersaoImagem);
    }

    [Fact]
    public void AsDuasChavesInvalidas_DiagnosticoCitaAsDuas()
    {
        OpcoesPublicacao opcoes = new() { NaoIndexarBruto = "sim", VersaoImagemBruta = "latest" };

        ValidateOptionsResult resultado = new ValidadorOpcoesPublicacao().Validate(null, opcoes);

        Assert.True(resultado.Failed);
        Assert.Contains("Publicacao:NaoIndexar", resultado.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("Publicacao:VersaoImagem", resultado.FailureMessage, StringComparison.Ordinal);
    }
}
