namespace Platform.UnitTests.Architecture;

using System.Text.RegularExpressions;
using Xunit;

/// <summary>
/// ADR 0009 §3: a base compartilhada do backend é uma lista fechada de namespaces, cada um na sua
/// pasta, e não depende da fundação nem de módulo. Varre os fontes das pastas da base (estilo de
/// <see cref="LayerDependencyTests"/>); os casos negativos usam conteúdo sintético em memória
/// passado às mesmas funções que varrem os arquivos reais.
/// </summary>
public sealed class TestesBaseCompartilhada
{
    /// <summary>Lista fechada da ADR 0009 §1: namespace da base e a pasta dele, relativa a <c>backend/src</c>.</summary>
    private static readonly Dictionary<string, string> NamespacesBase = new(StringComparer.Ordinal)
    {
        ["Platform.Domain.Identifiers"] = Path.Combine("Platform.Domain", "Identifiers"),
        ["Platform.Domain.Results"] = Path.Combine("Platform.Domain", "Results"),
        ["Platform.Domain.Time"] = Path.Combine("Platform.Domain", "Time"),
        ["Platform.Application.Validation"] = Path.Combine("Platform.Application", "Validation"),
    };

    private const string CaminhoAdr0009 = "docs/adr/0009-base-compartilhada-fundacao-e-modulos.md";

    /// <summary><c>using</c>, <c>global using</c>, <c>using static</c> e alias; não pega <c>using var</c>.</summary>
    private static readonly Regex DiretivaUsing = new(
        @"^\s*(?:global\s+)?using\s+(?:static\s+)?(?:\w+\s*=\s*)?(?<namespace>[A-Za-z_][\w.]*)\s*;",
        RegexOptions.Multiline);

    private static readonly Regex DeclaracaoNamespace = new(
        @"^\s*namespace\s+(?<namespace>[A-Za-z_][\w.]*)",
        RegexOptions.Multiline);

    private static readonly Regex NamespaceInterno = new(@"^(Platform|App)\.");

    private static readonly Regex NamespaceCitado = new(@"`(?<namespace>Platform\.[A-Za-z.]+)`");

    [Fact]
    public void ArquivosDaBase_NaoUsamNamespaceDeFundacaoNemDeModulo()
    {
        // Arrange
        List<string> violacoes = [];

        // Act
        foreach (string arquivo in ArquivosDaBase())
        {
            violacoes.AddRange(ViolacoesDependencia(CaminhoRelativo(arquivo), File.ReadAllText(arquivo)));
        }

        // Assert
        Assert.True(violacoes.Count == 0, $"Base compartilhada dependendo de fora da base: {string.Join("; ", violacoes)}");
    }

    [Fact]
    public void ArquivosDaBase_DeclaramExatamenteOsNamespacesDaListaFechada()
    {
        // Arrange
        List<string> violacoes = [];
        HashSet<string> declarados = new(StringComparer.Ordinal);

        // Act
        foreach (string arquivo in ArquivosDaBase())
        {
            string conteudo = File.ReadAllText(arquivo);
            violacoes.AddRange(ViolacoesNamespace(CaminhoRelativo(arquivo), conteudo));
            declarados.UnionWith(NamespacesDeclarados(conteudo));
        }

        // Assert
        Assert.True(violacoes.Count == 0, $"Namespace fora da lista fechada da ADR 0009: {string.Join("; ", violacoes)}");
        Assert.Equal(NamespacesBase.Keys.Order(StringComparer.Ordinal), declarados.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ListaFechada_EIgualAoQuadroDaAdr0009()
    {
        // Arrange
        string adr = File.ReadAllText(Path.Combine(CaminhosRepositorio.RaizBackend, "..", CaminhoAdr0009));
        string linhaBase = adr.Split('\n').Single(l => l.StartsWith("| **Base compartilhada**", StringComparison.Ordinal));

        // Act
        string[] citados = NamespaceCitado.Matches(linhaBase).Select(m => m.Groups["namespace"].Value).ToArray();

        // Assert
        Assert.Equal(NamespacesBase.Keys.Order(StringComparer.Ordinal), citados.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("using Platform.Application.Access;", "Platform.Application.Access")]
    [InlineData("global using App.Api.Http;", "App.Api.Http")]
    [InlineData("using static Platform.Infrastructure.Persistence.Exemplo;", "Platform.Infrastructure.Persistence.Exemplo")]
    [InlineData("using Apelido = Platform.Domain.Access.Exemplo;", "Platform.Domain.Access.Exemplo")]
    [InlineData("using Platform.Domain.Results.Extra;", "Platform.Domain.Results.Extra")]
    public void ViolacoesDependencia_UsingForaDaBase_ApontaArquivoENamespace(string diretiva, string namespaceProibido)
    {
        // Arrange
        string conteudo = $"namespace Platform.Domain.Results;\n\nusing System.Text;\n{diretiva}\nusing Platform.Domain.Time;\n";

        // Act
        IReadOnlyList<string> violacoes = ViolacoesDependencia("Platform.Domain/Results/Exemplo.cs", conteudo);

        // Assert
        Assert.Equal([$"Platform.Domain/Results/Exemplo.cs: using {namespaceProibido}"], violacoes);
    }

    [Fact]
    public void ViolacoesDependencia_UsingDaBaseOuDoSistema_NaoApontaNada()
    {
        // Arrange
        const string conteudo =
            "namespace Platform.Application.Validation;\n\nusing System.Text.Json;\nusing Platform.Domain.Results;\n\n"
            + "public static class Exemplo\n{\n    public static void Usar()\n    {\n        using var fluxo = new MemoryStream();\n    }\n}\n";

        // Act
        IReadOnlyList<string> violacoes = ViolacoesDependencia("Platform.Application/Validation/Exemplo.cs", conteudo);

        // Assert
        Assert.Empty(violacoes);
    }

    [Fact]
    public void ViolacoesNamespace_NamespaceNovoNaPastaDaBase_ApontaArquivoENamespace()
    {
        // Arrange
        const string conteudo = "namespace Platform.Domain.Results.Extra;\n\npublic sealed class Exemplo;\n";

        // Act
        IReadOnlyList<string> violacoes = ViolacoesNamespace("Platform.Domain/Results/Extra/Exemplo.cs", conteudo);

        // Assert
        Assert.Equal(["Platform.Domain/Results/Extra/Exemplo.cs: namespace Platform.Domain.Results.Extra"], violacoes);
    }

    /// <summary><c>using</c> de <c>Platform.*</c>/<c>App.*</c> que não é namespace da lista fechada.</summary>
    private static IReadOnlyList<string> ViolacoesDependencia(string caminho, string conteudo) =>
        DiretivaUsing.Matches(conteudo)
            .Select(m => m.Groups["namespace"].Value)
            .Where(ns => NamespaceInterno.IsMatch(ns) && !NamespacesBase.ContainsKey(ns))
            .Select(ns => $"{caminho}: using {ns}")
            .ToList();

    /// <summary>Namespace declarado que não é da lista fechada (inclui sub-namespace de pasta nova na base).</summary>
    private static IReadOnlyList<string> ViolacoesNamespace(string caminho, string conteudo) =>
        NamespacesDeclarados(conteudo)
            .Where(ns => !NamespacesBase.ContainsKey(ns))
            .Select(ns => $"{caminho}: namespace {ns}")
            .ToList();

    private static IEnumerable<string> NamespacesDeclarados(string conteudo) =>
        DeclaracaoNamespace.Matches(conteudo).Select(m => m.Groups["namespace"].Value);

    /// <summary>Fontes das pastas da base, com subpastas (pasta nova dentro da base também é varrida).</summary>
    private static IEnumerable<string> ArquivosDaBase()
    {
        string separador = Path.DirectorySeparatorChar.ToString();
        return NamespacesBase.Values
            .SelectMany(pasta => Directory.EnumerateFiles(
                Path.Combine(CaminhosRepositorio.RaizBackend, "src", pasta), "*.cs", SearchOption.AllDirectories))
            .Where(a => !a.Contains($"{separador}obj{separador}", StringComparison.Ordinal)
                && !a.Contains($"{separador}bin{separador}", StringComparison.Ordinal));
    }

    private static string CaminhoRelativo(string arquivo) =>
        Path.GetRelativePath(Path.Combine(CaminhosRepositorio.RaizBackend, "src"), arquivo).Replace('\\', '/');
}
