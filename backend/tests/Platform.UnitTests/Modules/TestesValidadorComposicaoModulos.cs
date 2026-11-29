namespace Platform.UnitTests.Modules;

using Platform.Domain.Access;
using Platform.Modules;
using Xunit;

/// <summary>
/// T183 (operations §9, D27/D34): um caso negativo por código do validador da composição, com
/// declarações sintéticas; composição válida com dependência de <c>foundation.autorizacao</c> v1
/// aceita; diagnóstico só com o código e ids declarados.
/// </summary>
public sealed class TestesValidadorComposicaoModulos
{
    private const string DescricaoSecreta = "Descrição que não pode aparecer no diagnóstico";

    [Fact]
    public void ComposicaoVazia_EValidaECatalogoTemSoAFundacao()
    {
        CatalogoPermissoesEfetivo catalogo = ValidadorComposicaoModulos.Validar([]);

        Assert.Equal(CodigosPermissao.Todos, catalogo.Definicoes.Select(d => d.Codigo));
        Assert.Empty(catalogo.Modulos);
    }

    [Fact]
    public void ComposicaoValida_ComDependenciaDaFundacaoEEntreModulos_EAceita()
    {
        DeclaracaoModulo quartos = Modulo("quartos", contratos: [new ContratoModulo("quartos.disponibilidade", 1)]);
        DeclaracaoModulo reservas = Modulo("reservas", dependencias:
        [
            new DependenciaContrato(ContratoFundacaoAutorizacao.Id, 1),
            new DependenciaContrato("quartos.disponibilidade", 1),
        ]);

        CatalogoPermissoesEfetivo catalogo = ValidadorComposicaoModulos.Validar([reservas, quartos]);

        Assert.True(catalogo.Contem("reservas.reserva.ler"));
        Assert.True(catalogo.Contem("quartos.reserva.ler"));
        Assert.False(catalogo.Contem("hoteis.reserva.ler"));
        Assert.Equal("Ler reservas", catalogo.ObterDescricao("reservas.reserva.ler"));
        Assert.Equal(["quartos", "reservas"], catalogo.Modulos.Select(m => m.Id));
        Assert.Equal(1, Assert.Single(catalogo.Modulos[0].Contratos).VersaoMaior);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("Meu")]
    [InlineData("x.y")]
    [InlineData("1modulo")]
    [InlineData("modulo_com_sublinhado")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefg")]
    public void IdForaDoFormato_ModuloIdInvalido(string id)
    {
        AssegurarFalha(CodigosComposicaoModulos.ModuloIdInvalido, [Modulo(id, permissoes: [])]);
    }

    [Fact]
    public void IdCom32Caracteres_EAceito()
    {
        string id = "a" + new string('b', 31);
        ValidadorComposicaoModulos.Validar([Modulo(id, permissoes: [new DefinicaoPermissao($"{id}.x.ler", "Ler x")])]);
    }

    [Fact]
    public void IdFoundation_ModuloIdReservado()
    {
        AssegurarFalha(CodigosComposicaoModulos.ModuloIdReservado, [Modulo("foundation", permissoes: [])]);
    }

    [Fact]
    public void IdRepetido_ModuloDuplicado()
    {
        AssegurarFalha(CodigosComposicaoModulos.ModuloDuplicado, [Modulo("reservas"), Modulo("reservas", permissoes: [])]);
    }

    [Fact]
    public void DadosDeclarados_ModuloDadosNaoSuportados()
    {
        AssegurarFalha(CodigosComposicaoModulos.ModuloDadosNaoSuportados, [Modulo("reservas", dados: ["reservas.reservas"])]);
    }

    [Theory]
    [InlineData("quartos.reserva.ler")]
    [InlineData("reservas")]
    [InlineData("reservas.Reserva.ler")]
    [InlineData("reservasx.reserva.ler")]
    [InlineData("foundation.context.read")]
    public void PermissaoSemPrefixoDoModuloOuForaDoFormato_PermissaoPrefixoInvalido(string codigo)
    {
        AssegurarFalha(
            CodigosComposicaoModulos.PermissaoPrefixoInvalido,
            [Modulo("reservas", permissoes: [new DefinicaoPermissao(codigo, "Permissão")])]);
    }

    [Fact]
    public void PermissaoRepetidaNoModulo_PermissaoDuplicada()
    {
        AssegurarFalha(
            CodigosComposicaoModulos.PermissaoDuplicada,
            [Modulo("reservas", permissoes: [new DefinicaoPermissao("reservas.reserva.ler", "Ler"), new DefinicaoPermissao("reservas.reserva.ler", "Ler de novo")])]);
    }

    [Fact]
    public void PermissaoRepetidaNaFundacao_PermissaoDuplicada()
    {
        DefinicaoPermissao contexto = CodigosPermissao.Definicoes[0];
        AssegurarFalha(CodigosComposicaoModulos.PermissaoDuplicada, [], [contexto, contexto]);
    }

    private const string Nula = "<nula>";

    public static TheoryData<string> DescricoesInvalidas =>
        [Nula, string.Empty, new string('a', 201), " Ler reservas", "Ler reservas ", "Ler\u0007reservas"];

    [Theory]
    [MemberData(nameof(DescricoesInvalidas))]
    public void DescricaoInvalidaNumModulo_PermissaoDescricaoInvalida(string descricao)
    {
        AssegurarFalha(
            CodigosComposicaoModulos.PermissaoDescricaoInvalida,
            [Modulo("reservas", permissoes: [new DefinicaoPermissao("reservas.reserva.ler", descricao == Nula ? null! : descricao)])]);
    }

    [Theory]
    [MemberData(nameof(DescricoesInvalidas))]
    public void DescricaoInvalidaNaFundacao_PermissaoDescricaoInvalida(string descricao)
    {
        AssegurarFalha(
            CodigosComposicaoModulos.PermissaoDescricaoInvalida,
            [],
            [new DefinicaoPermissao(CodigosPermissao.FundacaoContextoLer, descricao == Nula ? null! : descricao)]);
    }

    [Theory]
    [InlineData("reservas", 1)]
    [InlineData("quartos.reservas", 1)]
    [InlineData("reservas.", 1)]
    [InlineData("reservas.Reservas", 1)]
    [InlineData("reservas.reservas", 0)]
    [InlineData("reservas.reservas", -1)]
    public void ContratoForaDoFormatoOuVersaoMenorQueUm_ContratoInvalido(string idContrato, int versaoMaior)
    {
        AssegurarFalha(
            CodigosComposicaoModulos.ContratoInvalido,
            [Modulo("reservas", contratos: [new ContratoModulo(idContrato, versaoMaior)])]);
    }

    [Fact]
    public void ContratoPublicadoDuasVezes_ContratoDuplicado()
    {
        AssegurarFalha(
            CodigosComposicaoModulos.ContratoDuplicado,
            [Modulo("reservas", contratos: [new ContratoModulo("reservas.agenda", 1), new ContratoModulo("reservas.agenda", 2)])]);
    }

    public static TheoryData<string, int> DependenciasNaoAtendidas => new()
    {
        { "quartos.disponibilidade", 1 },
        { "reservas.agenda", 2 },
        { ContratoFundacaoAutorizacao.Id, 2 },
        { "foundation.inexistente", 1 },
    };

    [Theory]
    [MemberData(nameof(DependenciasNaoAtendidas))]
    public void ContratoExigidoAusenteOuComVersaoMaiorDiferente_DependenciaNaoAtendida(string idContrato, int versaoMaior)
    {
        DeclaracaoModulo agenda = Modulo("agenda", contratos: [new ContratoModulo("agenda.horarios", 1)]);
        DeclaracaoModulo reservas = Modulo("reservas", contratos: [new ContratoModulo("reservas.agenda", 1)]);
        DeclaracaoModulo consumidor = Modulo("consumidor", dependencias: [new DependenciaContrato(idContrato, versaoMaior)]);

        AssegurarFalha(CodigosComposicaoModulos.DependenciaNaoAtendida, [agenda, reservas, consumidor]);
    }

    [Fact]
    public void CicloEntreModulos_DependenciaCiclica()
    {
        DeclaracaoModulo a = Modulo("modulo-a", contratos: [new ContratoModulo("modulo-a.api", 1)], dependencias: [new DependenciaContrato("modulo-b.api", 1)]);
        DeclaracaoModulo b = Modulo("modulo-b", contratos: [new ContratoModulo("modulo-b.api", 1)], dependencias: [new DependenciaContrato("modulo-c.api", 1)]);
        DeclaracaoModulo c = Modulo("modulo-c", contratos: [new ContratoModulo("modulo-c.api", 1)], dependencias: [new DependenciaContrato("modulo-a.api", 1)]);

        AssegurarFalha(CodigosComposicaoModulos.DependenciaCiclica, [a, b, c]);
    }

    [Fact]
    public void AutoDependencia_DependenciaCiclica()
    {
        DeclaracaoModulo reservas = Modulo(
            "reservas",
            contratos: [new ContratoModulo("reservas.agenda", 1)],
            dependencias: [new DependenciaContrato("reservas.agenda", 1)]);

        AssegurarFalha(CodigosComposicaoModulos.DependenciaCiclica, [reservas]);
    }

    [Fact]
    public void Diagnostico_ContemSoOCodigoEIdsDeclarados()
    {
        DeclaracaoModulo invalido = Modulo(
            "reservas",
            permissoes: [new DefinicaoPermissao("reservas.reserva.ler", DescricaoSecreta + "\u0001")]) with
        {
            Responsabilidade = "Responsabilidade que também não aparece",
        };

        ExcecaoComposicaoModulos erro = Assert.Throws<ExcecaoComposicaoModulos>(() => ValidadorComposicaoModulos.Validar([invalido]));

        Assert.StartsWith(CodigosComposicaoModulos.PermissaoDescricaoInvalida, erro.Message, StringComparison.Ordinal);
        Assert.Contains("reservas", erro.Message, StringComparison.Ordinal);
        Assert.Contains("reservas.reserva.ler", erro.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(DescricaoSecreta, erro.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Responsabilidade", erro.Message, StringComparison.Ordinal);
        Assert.Null(erro.InnerException);
    }

    private static void AssegurarFalha(string codigo, IReadOnlyList<DeclaracaoModulo> modulos, IReadOnlyList<DefinicaoPermissao>? fundacao = null)
    {
        ExcecaoComposicaoModulos erro = Assert.Throws<ExcecaoComposicaoModulos>(() =>
            ValidadorComposicaoModulos.Validar(modulos, fundacao ?? CodigosPermissao.Definicoes));
        Assert.Equal(codigo, erro.Codigo);
        Assert.StartsWith(codigo, erro.Message, StringComparison.Ordinal);
    }

    private static DeclaracaoModulo Modulo(
        string id,
        IReadOnlyList<DefinicaoPermissao>? permissoes = null,
        IReadOnlyList<ContratoModulo>? contratos = null,
        IReadOnlyList<DependenciaContrato>? dependencias = null,
        IReadOnlyList<string>? dados = null) =>
        new(
            IdModulo: id,
            Responsabilidade: $"Módulo sintético {id}.",
            DadosGerenciados: dados ?? [],
            ContratosPublicados: contratos ?? [],
            Dependencias: dependencias ?? [new DependenciaContrato(ContratoFundacaoAutorizacao.Id, 1)],
            Permissoes: permissoes ?? [new DefinicaoPermissao($"{id}.reserva.ler", "Ler reservas")]);
}
