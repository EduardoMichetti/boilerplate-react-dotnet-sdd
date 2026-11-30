namespace Platform.UnitTests.Architecture;

using System.Text.RegularExpressions;
using System.Xml.Linq;
using Platform.Domain.Access;
using Platform.Modules;
using Xunit;

/// <summary>
/// T185 (operations §9, ADR 0005): referências permitidas entre a abstração de módulos, a lista
/// única de composição, os hosts e os projetos de módulo; nada de <c>backend/src/**</c> referencia
/// <c>backend/tests/**</c>; o host operacional não inicia servidor HTTP; descrições da fundação válidas.
/// </summary>
public sealed class TestesArquiteturaModulos
{
    private static readonly string RaizBackend = ObterRaizBackend();

    private static readonly Regex ServidorHttp = new(
        @"\bWebApplication\b|\bWebHost\b|\bUseKestrel\b|\bConfigureWebHost(Defaults)?\b|\.Map(Get|Post|Put|Patch|Delete|Methods|Group|Fallback)\s*\(|\.Run(Async)?\s*\(",
        RegexOptions.CultureInvariant);

    [Fact]
    public void PlatformModules_ReferenciaSoApplicationDomainEOFrameworkAspNetCore()
    {
        XDocument projeto = Carregar("src", "Platform.Modules", "Platform.Modules.csproj");

        Assert.Equal(["Platform.Application", "Platform.Domain"], Referencias(projeto));
        Assert.Equal(
            ["Microsoft.AspNetCore.App"],
            projeto.Descendants("FrameworkReference").Select(f => f.Attribute("Include")?.Value ?? string.Empty));
        Assert.Empty(projeto.Descendants("PackageReference"));
    }

    [Fact]
    public void AppComposition_ReferenciaSoPlatformModulesEProjetosDeModulo()
    {
        XDocument projeto = Carregar("src", "App.Composition", "App.Composition.csproj");

        Assert.Contains("Platform.Modules", Referencias(projeto));
        Assert.All(
            projeto.Descendants("ProjectReference").Select(r => r.Attribute("Include")?.Value ?? string.Empty),
            include => Assert.True(
                NomeProjeto(include) == "Platform.Modules" || Normalizar(include).Contains("/Modules/", StringComparison.Ordinal),
                $"App.Composition só referencia Platform.Modules e projetos de módulo: {include}"));
    }

    [Theory]
    [InlineData("App.Api")]
    [InlineData("Platform.Operations")]
    public void Hosts_ReferenciamAppComposition(string host)
    {
        Assert.Contains("App.Composition", Referencias(Carregar("src", host, $"{host}.csproj")));
    }

    [Fact]
    public void NenhumProjetoDeSrc_ReferenciaProjetoDeTests()
    {
        string raizTestes = Path.GetFullPath(Path.Combine(RaizBackend, "tests")) + Path.DirectorySeparatorChar;
        foreach (string csproj in Directory.EnumerateFiles(Path.Combine(RaizBackend, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            foreach (string include in XDocument.Load(csproj).Descendants("ProjectReference").Select(r => r.Attribute("Include")?.Value ?? string.Empty))
            {
                string alvo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(csproj)!, Normalizar(include)));
                Assert.False(
                    alvo.StartsWith(raizTestes, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(csproj)} referencia um projeto de backend/tests: {include}");
            }
        }
    }

    [Fact]
    public void ImplementacaoDeModulo_ReferenciaSoAbstracaoCamadasEContratosDeOutrosModulos()
    {
        string[] permitidos = ["Platform.Modules", "Platform.Application", "Platform.Domain"];
        foreach (string raiz in new[] { "src", "tests" })
        {
            string pastaModulos = Path.Combine(RaizBackend, raiz, "Modules");
            if (!Directory.Exists(pastaModulos))
            {
                continue;
            }

            foreach (string csproj in Directory.EnumerateFiles(pastaModulos, "*.csproj", SearchOption.AllDirectories))
            {
                string nome = Path.GetFileNameWithoutExtension(csproj);
                foreach (string referencia in Referencias(XDocument.Load(csproj)))
                {
                    bool contratoDeOutroModulo = referencia.EndsWith(".Contracts", StringComparison.Ordinal)
                        && !string.Equals(referencia, nome, StringComparison.Ordinal);
                    Assert.True(
                        permitidos.Contains(referencia, StringComparer.Ordinal) || contratoDeOutroModulo,
                        $"{nome} referencia {referencia}: módulo só referencia Platform.Modules, Application, Domain e *.Contracts.");
                }
            }
        }
    }

    [Fact]
    public void PlatformOperations_NaoIniciaServidorHttp()
    {
        string pasta = Path.Combine(RaizBackend, "src", "Platform.Operations");
        List<string> ocorrencias = [];
        foreach (string arquivo in Directory.EnumerateFiles(pasta, "*.cs", SearchOption.AllDirectories)
            .Where(a => !a.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !a.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            foreach ((string linha, int numero) in File.ReadLines(arquivo).Select((l, i) => (l, i + 1)))
            {
                string codigo = linha.TrimStart();
                if (!codigo.StartsWith("//", StringComparison.Ordinal) && ServidorHttp.IsMatch(codigo))
                {
                    ocorrencias.Add($"{Path.GetFileName(arquivo)}:{numero}: {codigo}");
                }
            }
        }

        Assert.True(ocorrencias.Count == 0, "Platform.Operations não inicia servidor HTTP:" + Environment.NewLine + string.Join(Environment.NewLine, ocorrencias));
    }

    [Fact]
    public void DescricoesDaFundacao_SaoValidasEAComposicaoVaziaValida()
    {
        Assert.All(CodigosPermissao.Definicoes, d => Assert.True(DefinicaoPermissao.DescricaoValida(d.Descricao), d.Codigo));
        CatalogoPermissoesEfetivo catalogo = ValidadorComposicaoModulos.Validar([]);
        Assert.All(CodigosPermissao.Todos, codigo => Assert.True(catalogo.Contem(codigo)));
    }

    private static XDocument Carregar(params string[] partes) => XDocument.Load(Path.Combine([RaizBackend, .. partes]));

    private static List<string> Referencias(XDocument projeto) =>
        projeto.Descendants("ProjectReference")
            .Select(r => NomeProjeto(r.Attribute("Include")?.Value ?? string.Empty))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static string Normalizar(string include) => include.Replace('\\', '/');

    private static string NomeProjeto(string include) => Path.GetFileNameWithoutExtension(Normalizar(include));

    private static string ObterRaizBackend()
    {
        string? diretorio = AppContext.BaseDirectory;
        while (diretorio is not null)
        {
            string candidato = Path.Combine(diretorio, "backend");
            if (File.Exists(Path.Combine(candidato, "Boilerplate.slnx")))
            {
                return candidato;
            }

            diretorio = Directory.GetParent(diretorio)?.FullName;
        }

        throw new InvalidOperationException("Raiz do backend não localizada.");
    }
}
