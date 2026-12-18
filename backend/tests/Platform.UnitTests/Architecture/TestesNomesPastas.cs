namespace Platform.UnitTests.Architecture;

using Xunit;

/// <summary>
/// T226 (G40, Constituição IX): toda pasta física sob <c>backend/src/**</c> e
/// <c>backend/tests/**</c> pertence a uma lista fechada de nomes em inglês. Pasta nova exige
/// acrescentar o nome à lista na revisão. Exceções: <c>bin</c>, <c>obj</c>, <c>Properties</c> e
/// <c>Migrations</c> (com seu conteúdo) e as pastas nomeadas pelo próprio módulo de negócio — os
/// filhos diretos de <c>Modules/</c> (<c>&lt;Modulo&gt;</c> e <c>&lt;Modulo&gt;.Contracts</c>), cujo
/// nome não é traduzido; as subpastas dentro delas seguem a lista. Tipos e membros continuam em
/// Português Técnico; a regra é só de pasta.
/// </summary>
public sealed class TestesNomesPastas
{
    private static readonly HashSet<string> PastasIgnoradas = new(StringComparer.Ordinal)
    {
        "bin",
        "obj",
        "Properties",
        "Migrations",
    };

    /// <summary>Pasta cujos filhos diretos levam o nome do módulo de negócio (ADR 0005/0007).</summary>
    private const string PastaModulos = "Modules";

    private static readonly HashSet<string> NomesPermitidos = new(StringComparer.Ordinal)
    {
        // Projetos (pastas de primeiro nível de src/ e tests/).
        "App.Api",
        "App.Composition",
        "Platform.Application",
        "Platform.Domain",
        "Platform.Infrastructure",
        "Platform.Modules",
        "Platform.Operations",
        "Platform.ContractTests",
        "Platform.IntegrationTests",
        "Platform.UnitTests",
        PastaModulos,

        // Pastas internas.
        "Access",
        "Accounts",
        "Architecture",
        "Auditing",
        "Authorization",
        "Common",
        "Configuration",
        "Configurations",
        "Consumer",
        "Contracts",

        // Contrato OpenAPI versionado de um módulo: <Modulo>.Contracts/contracts/openapi.json (ADR 0005 §6, D29).
        "contracts",
        "DesignTime",
        "Diagnostics",
        "Entities",
        "Fixtures",
        "Foundation",
        "Health",
        "Http",
        "Identifiers",
        "Interface",
        "Load",
        "Model",
        "OpenApi",
        "Operations",
        "Persistence",
        "Ports",
        "Results",
        "Support",
        "TenantAccess",
        "Tenancy",
        "Testing",
        "Time",
        "UseCases",
        "Validation",
    };

    [Fact]
    public void PastasDoBackend_PertencemAListaFechadaDeNomesEmIngles()
    {
        string raizBackend = ObterCaminhoRaizBackend();
        List<string> violacoes = [];

        foreach (string raiz in new[] { "src", "tests" })
        {
            Verificar(Path.Combine(raizBackend, raiz), raizBackend, violacoes);
        }

        Assert.True(
            violacoes.Count == 0,
            "Pastas fora da lista fechada de nomes em inglês (Constituição IX, G40/T226); renomeie ou, "
            + "se o nome em inglês for novo, acrescente-o a TestesNomesPastas.NomesPermitidos na revisão:"
            + Environment.NewLine + string.Join(Environment.NewLine, violacoes));
    }

    private static void Verificar(string diretorio, string raizBackend, List<string> violacoes)
    {
        bool filhosNomeadosPeloModulo = Path.GetFileName(diretorio) == PastaModulos;

        foreach (string subdiretorio in Directory.EnumerateDirectories(diretorio).Order(StringComparer.Ordinal))
        {
            string nome = Path.GetFileName(subdiretorio);
            if (PastasIgnoradas.Contains(nome))
            {
                continue;
            }

            if (!filhosNomeadosPeloModulo && !NomesPermitidos.Contains(nome))
            {
                violacoes.Add(Path.GetRelativePath(raizBackend, subdiretorio).Replace('\\', '/'));
            }

            Verificar(subdiretorio, raizBackend, violacoes);
        }
    }

    private static string ObterCaminhoRaizBackend()
    {
        string? diretorioAtual = AppContext.BaseDirectory;
        while (diretorioAtual is not null)
        {
            string possivelCaminho = Path.Combine(diretorioAtual, "backend");
            if (Directory.Exists(possivelCaminho) && File.Exists(Path.Combine(possivelCaminho, "Boilerplate.slnx")))
            {
                return possivelCaminho;
            }

            diretorioAtual = Directory.GetParent(diretorioAtual)?.FullName;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "backend"));
    }
}
