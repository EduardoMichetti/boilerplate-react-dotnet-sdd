namespace Platform.IntegrationTests.Tenancy;

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// T235 (data-model §10.6, G41): a migration inicial fica congelada a partir da v1 publicada. O script SQL
/// idempotente de <c>0</c> até <c>EsquemaInicialAcessoTenant</c> tem o SHA-256 registrado em
/// <c>MigracaoInicialCongelada.sha256</c>; ausente ou divergente → falha pedindo uma migration incremental.
/// </summary>
public sealed partial class TestesMigracaoInicialCongelada
{
    private const string NomeMigracaoInicial = "EsquemaInicialAcessoTenant";
    private const string ArquivoHash = "MigracaoInicialCongelada.sha256";
    private const string MensagemCongelada = "migration inicial congelada desde a primeira publicação: crie uma migration incremental";

    [Fact]
    public void CadeiaDeMigrations_ComecaPelaInicial()
    {
        using AcessoTenantDbContext contexto = CriarContextoSemConexao();

        string? primeira = contexto.Database.GetMigrations().FirstOrDefault();

        Assert.NotNull(primeira);
        Assert.EndsWith($"_{NomeMigracaoInicial}", primeira, StringComparison.Ordinal);
    }

    [Fact]
    public void ScriptIdempotenteDaMigracaoInicial_TemOHashRegistrado()
    {
        using AcessoTenantDbContext contexto = CriarContextoSemConexao();
        string inicial = contexto.Database.GetMigrations().First();
        string script = contexto.GetService<IMigrator>().GenerateScript(
            Migration.InitialDatabase, inicial, MigrationsSqlGenerationOptions.Idempotent);
        string obtido = Sha256(script);

        string caminho = Path.Combine(AppContext.BaseDirectory, "Tenancy", ArquivoHash);
        Assert.True(File.Exists(caminho), $"{MensagemCongelada} ({ArquivoHash} ausente; SHA-256 atual: {obtido}).");
        string registrado = File.ReadAllText(caminho).Trim();

        Assert.True(
            string.Equals(registrado, obtido, StringComparison.Ordinal),
            $"{MensagemCongelada} (registrado: {registrado}; atual: {obtido}).");
    }

    /// <summary>
    /// SHA-256 hexadecimal minúsculo do script com quebras de linha normalizadas para <c>\n</c>
    /// (o mesmo valor no Windows e no Linux do CI) e sem a versão do EF Core que o gerou: o
    /// <c>INSERT</c> em <c>__EFMigrationsHistory</c> grava a versão do runtime do EF, que muda a cada
    /// atualização de patch sem mudar o esquema (G46).
    /// </summary>
    private static string Sha256(string script)
    {
        string normalizado = script.Replace("\r\n", "\n", StringComparison.Ordinal);
        normalizado = VersaoEfNoHistorico().Replace(normalizado, "$1'<versao-ef>');");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizado)));
    }

    /// <summary>Valor de <c>ProductVersion</c> no <c>VALUES</c> do histórico de migrations.</summary>
    [GeneratedRegex(@"(VALUES \('[^']+', )'[0-9]+\.[0-9]+\.[0-9]+[^']*'\);")]
    private static partial Regex VersaoEfNoHistorico();

    /// <summary>Contexto só para gerar o script: nenhuma conexão é aberta.</summary>
    private static AcessoTenantDbContext CriarContextoSemConexao() =>
        BancoTeste.CriarContexto("Host=localhost;Database=congelamento;Username=congelamento");
}
