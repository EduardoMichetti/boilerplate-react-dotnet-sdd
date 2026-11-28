namespace App.Api.Interface;

using System.Text.RegularExpressions;
using App.Api.Diagnostics;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

/// <summary>
/// Estado do build da interface no web root, lido uma vez na inicialização (D22, D23).
/// </summary>
public sealed class OpcoesInterface
{
    /// <summary><c>buildId</c> anunciado quando não há build (somente Development/Testes).</summary>
    public const string SemInterface = "sem-interface";

    /// <summary>Há <c>index.html</c> no web root.</summary>
    public bool PossuiIndex { get; set; }

    /// <summary>Conteúdo válido de <c>.vite/id-build.txt</c> (32 hexadecimais minúsculos) ou nulo.</summary>
    public string? IdBuild { get; set; }

    /// <summary>O ambiente exige build completo para iniciar (todo ambiente exceto Development/Testes).</summary>
    public bool Obrigatoria { get; set; }

    /// <summary>Build completo: a interface é servida.</summary>
    public bool Disponivel => PossuiIndex && IdBuild is not null;

    /// <summary><c>buildId</c> de <c>GET /api/v1/tenant</c>.</summary>
    public string IdBuildServido => Disponivel ? IdBuild! : SemInterface;
}

/// <summary>
/// Falha a inicialização quando o ambiente exige a interface e o build está incompleto, com
/// diagnóstico sem caminho absoluto (operations §8).
/// </summary>
public sealed class ValidadorOpcoesInterface : IValidateOptions<OpcoesInterface>
{
    /// <summary>Diagnóstico seguro da falha (sem caminho absoluto).</summary>
    public const string MensagemBuildAusente =
        "Build da interface ausente ou incompleto no web root: index.html e .vite/id-build.txt " +
        "(32 hexadecimais minúsculos) são obrigatórios fora de Development/Testes.";

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OpcoesInterface options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Obrigatoria && !options.Disponivel
            ? ValidateOptionsResult.Fail(MensagemBuildAusente)
            : ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Leitura do <c>buildId</c> gravado pelo plugin do Vite em <c>.vite/id-build.txt</c>. O arquivo
/// tem ponto inicial e por isso nunca é servido; a leitura é pelo caminho físico.
/// </summary>
public static partial class LeitorIdBuild
{
    /// <summary>Caminho relativo ao web root.</summary>
    public const string CaminhoRelativo = ".vite/id-build.txt";

    /// <summary>
    /// Lê e valida o identificador.
    /// </summary>
    /// <param name="raizWeb">Caminho físico do web root (pode ser nulo).</param>
    /// <returns>Identificador válido ou nulo.</returns>
    public static string? Ler(string? raizWeb)
    {
        if (string.IsNullOrEmpty(raizWeb))
        {
            return null;
        }

        try
        {
            string conteudo = File.ReadAllText(Path.Combine(raizWeb, ".vite", "id-build.txt")).Trim();
            return FormatoIdBuild().IsMatch(conteudo) ? conteudo : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoIdBuild();
}

/// <summary>
/// Interface servida pela API na mesma origem (D22, D26, operations §7–§8): arquivos estáticos
/// do web root com cache por tipo, fallback restrito <c>{*path:nonfile}</c> para
/// <c>index.html</c> depois de todas as rotas, 404 Problem Details sob <c>/api</c>,
/// <c>/openapi</c> e <c>/health</c> e <c>no-store</c> em toda resposta desses prefixos. Nada
/// aqui autentica cookie nem consulta banco.
/// </summary>
public static class ConfiguracaoInterface
{
    /// <summary>Cache dos chunks com hash em <c>/assets</c>.</summary>
    public const string CacheImutavel = "public, max-age=31536000, immutable";

    private static readonly string[] PrefixosReservados = ["/api", "/openapi", "/health"];

    /// <summary>
    /// Registra o estado do build e a validação na inicialização.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarInterface(this IServiceCollection servicos)
    {
        servicos.AddSingleton<IValidateOptions<OpcoesInterface>, ValidadorOpcoesInterface>();
        servicos.AddOptions<OpcoesInterface>()
            .Configure<IWebHostEnvironment>((opcoes, ambiente) =>
            {
                OpcoesInterface lidas = Ler(ambiente);
                opcoes.PossuiIndex = lidas.PossuiIndex;
                opcoes.IdBuild = lidas.IdBuild;
                opcoes.Obrigatoria = lidas.Obrigatoria;
            })
            .ValidateOnStart();
        return servicos;
    }

    /// <summary>
    /// Lê o estado do build no web root do ambiente, sem validar.
    /// </summary>
    /// <param name="ambiente">Ambiente do host.</param>
    /// <returns>Estado lido.</returns>
    public static OpcoesInterface Ler(IWebHostEnvironment ambiente)
    {
        ArgumentNullException.ThrowIfNull(ambiente);
        string? raiz = ambiente.WebRootPath;
        return new OpcoesInterface
        {
            PossuiIndex = !string.IsNullOrEmpty(raiz) && File.Exists(Path.Combine(raiz, "index.html")),
            IdBuild = LeitorIdBuild.Ler(raiz),
            Obrigatoria = !(ambiente.IsDevelopment() || ambiente.IsEnvironment("Testes")),
        };
    }

    /// <summary>
    /// <c>Cache-Control: no-store</c> em toda resposta de <c>/api/*</c>, <c>/openapi/*</c> e
    /// <c>/health*</c>, inclusive erro do framework e 404.
    /// </summary>
    /// <param name="app">Pipeline.</param>
    /// <returns>O mesmo pipeline.</returns>
    public static IApplicationBuilder UsarSemCacheNaApi(this IApplicationBuilder app) =>
        app.Use((contexto, proximo) =>
        {
            if (EhPrefixoReservado(contexto.Request.Path))
            {
                contexto.Response.OnStarting(
                    static estado =>
                    {
                        ((HttpResponse)estado).Headers.CacheControl = "no-store";
                        return Task.CompletedTask;
                    },
                    contexto.Response);
            }

            return proximo(contexto);
        });

    /// <summary>
    /// Arquivos estáticos do build, só quando há build completo: <c>/assets/*</c> imutável por um
    /// ano, demais arquivos <c>no-store</c>; arquivos com ponto inicial não são servidos.
    /// </summary>
    /// <param name="app">Aplicação.</param>
    /// <returns>A mesma aplicação.</returns>
    public static WebApplication UsarArquivosInterface(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!Ler(app.Environment).Disponivel)
        {
            return app;
        }

        // O provedor físico só exclui arquivos com ponto inicial, não arquivos dentro de pastas com
        // ponto (ex.: .vite/id-build.txt, .vite/manifest.json): qualquer segmento oculto → 404.
        app.Use((contexto, proximo) => PossuiSegmentoOculto(contexto.Request.Path)
            ? EscreverNaoEncontradoAsync(contexto)
            : proximo(contexto));

        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = contexto => contexto.Context.Response.Headers.CacheControl =
                contexto.Context.Request.Path.StartsWithSegments("/assets", StringComparison.Ordinal) ? CacheImutavel : "no-store",
        });
        return app;
    }

    /// <summary>
    /// Mapeia, depois de todas as rotas, o 404 dos prefixos reservados e o fallback de navegação.
    /// </summary>
    /// <param name="app">Aplicação.</param>
    /// <returns>A mesma aplicação.</returns>
    public static WebApplication MapearInterface(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        foreach (string prefixo in PrefixosReservados)
        {
            app.Map($"{prefixo}/{{**resto}}", EscreverNaoEncontradoAsync).ExcludeFromDescription();
        }

        app.MapMethods("{*caminho:nonfile}", [HttpMethods.Get, HttpMethods.Head], ServirIndexAsync)
            .WithOrder(int.MaxValue)
            .ExcludeFromDescription();
        return app;
    }

    private static bool EhPrefixoReservado(PathString caminho) =>
        PrefixosReservados.Any(prefixo => caminho.StartsWithSegments(prefixo, StringComparison.OrdinalIgnoreCase));

    private static bool PossuiSegmentoOculto(PathString caminho) =>
        caminho.Value is { } valor && valor.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(s => s.StartsWith('.'));

    private static Task EscreverNaoEncontradoAsync(HttpContext contexto) =>
        ConfiguracaoProblemDetails.EscreverAsync(contexto, StatusCodes.Status404NotFound);

    private static Task ServirIndexAsync(HttpContext contexto)
    {
        OpcoesInterface opcoes = contexto.RequestServices.GetRequiredService<IOptions<OpcoesInterface>>().Value;
        if (EhPrefixoReservado(contexto.Request.Path) || !opcoes.Disponivel)
        {
            return EscreverNaoEncontradoAsync(contexto);
        }

        IFileInfo index = contexto.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider.GetFileInfo("index.html");
        if (!index.Exists)
        {
            return EscreverNaoEncontradoAsync(contexto);
        }

        contexto.Response.StatusCode = StatusCodes.Status200OK;
        contexto.Response.ContentType = "text/html; charset=utf-8";
        contexto.Response.Headers.CacheControl = "no-store";
        contexto.Response.ContentLength = index.Length;
        return HttpMethods.IsHead(contexto.Request.Method)
            ? Task.CompletedTask
            : contexto.Response.SendFileAsync(index, contexto.RequestAborted);
    }
}
