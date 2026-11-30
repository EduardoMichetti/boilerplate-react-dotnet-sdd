namespace Platform.UnitTests.Access;

using System.Text.RegularExpressions;
using Platform.Domain.Access;
using Xunit;

/// <summary>
/// T053/T184: catálogo fechado de códigos de permissão da fundação (exceção registrada na
/// Constituição IX) e formato com hífen no primeiro segmento para os prefixos de módulo (D34).
/// </summary>
public sealed class TestesCodigosPermissao
{
    private static readonly Regex Formato = new(@"^[a-z][a-z0-9-]*(\.[a-z][a-z0-9]*)+$", RegexOptions.CultureInvariant);

    [Fact]
    public void Catalogo_TemCodigosUnicos()
    {
        Assert.Equal(CodigosPermissao.Todos.Count, CodigosPermissao.Todos.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Catalogo_TodosCasamComFormatoETamanho()
    {
        Assert.NotEmpty(CodigosPermissao.Todos);
        Assert.All(CodigosPermissao.Todos, codigo =>
        {
            Assert.Matches(Formato, codigo);
            Assert.InRange(codigo.Length, 1, 128);
            Assert.True(CodigosPermissao.FormatoValido(codigo));
        });
    }

    [Fact]
    public void Catalogo_ContemFundacaoContextoLer()
    {
        Assert.Equal("foundation.context.read", CodigosPermissao.FundacaoContextoLer);
        Assert.Contains("foundation.context.read", CodigosPermissao.Todos);
        Assert.True(CodigosPermissao.EhConhecido("foundation.context.read"));
    }

    [Fact]
    public void Definicoes_TrazemADescricaoDeFoundationContextRead()
    {
        DefinicaoPermissao definicao = Assert.Single(CodigosPermissao.Definicoes, d => d.Codigo == CodigosPermissao.FundacaoContextoLer);
        Assert.Equal("Consultar o próprio contexto de acesso", definicao.Descricao);
    }

    [Fact]
    public void Definicoes_TodasDaFundacaoTemDescricaoValidaEFormamOCatalogo()
    {
        Assert.Equal(CodigosPermissao.Todos, CodigosPermissao.Definicoes.Select(d => d.Codigo));
        Assert.All(CodigosPermissao.Definicoes, d => Assert.True(DefinicaoPermissao.DescricaoValida(d.Descricao), d.Codigo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("foundation.context.write")]
    [InlineData("FOUNDATION.CONTEXT.READ")]
    [InlineData("foundation")]
    [InlineData("teste-sintetico.eco.ler")]
    public void EhConhecido_RejeitaCodigoForaDoCatalogoDaFundacao(string? codigo)
    {
        Assert.False(CodigosPermissao.EhConhecido(codigo));
    }

    [Theory]
    [InlineData("teste-sintetico.eco.ler")]
    [InlineData("foundation-context.read")]
    [InlineData("reservas.quarto.ler")]
    [InlineData("a.b")]
    public void FormatoValido_AceitaHifenSoNoPrimeiroSegmento(string codigo)
    {
        Assert.True(CodigosPermissao.FormatoValido(codigo));
    }

    [Theory]
    [InlineData("foundation")]
    [InlineData("x")]
    [InlineData("Foundation.context")]
    [InlineData("Meu-Modulo.x")]
    [InlineData("foundation..read")]
    [InlineData("1foundation.read")]
    [InlineData("foundation.read.")]
    [InlineData("a.b-c")]
    [InlineData("-modulo.ler")]
    public void FormatoValido_RejeitaForaDoPadrao(string codigo)
    {
        Assert.False(CodigosPermissao.FormatoValido(codigo));
    }

    [Fact]
    public void FormatoValido_LimitaA128Caracteres()
    {
        string base128 = "m." + new string('a', 126);
        Assert.True(CodigosPermissao.FormatoValido(base128));
        Assert.False(CodigosPermissao.FormatoValido(base128 + "a"));
    }

    [Fact]
    public void PadraoFormato_DoCatalogoIgualAoDeD34()
    {
        Assert.Equal(CodigosPermissao.PadraoFormato, Formato.ToString());
    }

    [Theory]
    [InlineData("Consultar o próprio contexto de acesso", true)]
    [InlineData("x", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" com espaço inicial", false)]
    [InlineData("com espaço final ", false)]
    [InlineData("com\tcontrole", false)]
    [InlineData("com\nquebra", false)]
    public void DescricaoValida_AplicaAsRegrasDeD34(string? descricao, bool valida)
    {
        Assert.Equal(valida, DefinicaoPermissao.DescricaoValida(descricao));
    }

    [Fact]
    public void DescricaoValida_LimitaA200Caracteres()
    {
        Assert.True(DefinicaoPermissao.DescricaoValida(new string('a', 200)));
        Assert.False(DefinicaoPermissao.DescricaoValida(new string('a', 201)));
    }
}
