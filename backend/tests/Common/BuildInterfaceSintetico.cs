namespace Platform.Tests.Common;

/// <summary>
/// Build sintético da interface (T176/T177) num diretório temporário usado como <c>wwwroot</c>:
/// <c>index.html</c>, um chunk com hash em <c>assets/</c>, um arquivo estático na raiz e o
/// <c>.vite/id-build.txt</c> com 32 hexadecimais minúsculos, no mesmo formato do build do Vite.
/// </summary>
public sealed class BuildInterfaceSintetico : IDisposable
{
    /// <summary>Identificador de build gravado em <c>.vite/id-build.txt</c>.</summary>
    public const string IdBuildPadrao = "0123456789abcdef0123456789abcdef";

    /// <summary>Caminho público do chunk com hash.</summary>
    public const string CaminhoChunk = "/assets/app-3f9a1c2b.js";

    /// <summary>Caminho público do arquivo estático da raiz.</summary>
    public const string CaminhoArquivoRaiz = "/robots.txt";

    /// <summary>Marca presente no <c>index.html</c> sintético.</summary>
    public const string MarcaIndex = "<!-- interface-sintetica -->";

    /// <summary>
    /// Cria o build.
    /// </summary>
    /// <param name="comIndex">Grava <c>index.html</c>.</param>
    /// <param name="comIdBuild">Grava <c>.vite/id-build.txt</c>.</param>
    /// <param name="idBuild">Conteúdo do identificador.</param>
    public BuildInterfaceSintetico(bool comIndex = true, bool comIdBuild = true, string idBuild = IdBuildPadrao)
    {
        Diretorio = Directory.CreateTempSubdirectory("bps-wwwroot-").FullName;
        Directory.CreateDirectory(Path.Combine(Diretorio, "assets"));
        Directory.CreateDirectory(Path.Combine(Diretorio, ".vite"));
        if (comIndex)
        {
            File.WriteAllText(
                Path.Combine(Diretorio, "index.html"),
                $"<!doctype html><html lang=\"pt-BR\"><head><title>Teste</title></head><body>{MarcaIndex}<div id=\"raiz\"></div></body></html>");
        }

        if (comIdBuild)
        {
            File.WriteAllText(Path.Combine(Diretorio, ".vite", "id-build.txt"), idBuild);
        }

        File.WriteAllText(Path.Combine(Diretorio, "assets", Path.GetFileName(CaminhoChunk)), "console.log('chunk');");
        File.WriteAllText(Path.Combine(Diretorio, Path.GetFileName(CaminhoArquivoRaiz)), "User-agent: *");
    }

    /// <summary>Diretório absoluto do build (usado como web root).</summary>
    public string Diretorio { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(Diretorio, recursive: true);
        }
        catch (IOException)
        {
            // Diretório temporário: limpeza best effort.
        }
    }
}
