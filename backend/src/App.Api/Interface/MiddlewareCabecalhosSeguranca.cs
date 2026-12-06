namespace App.Api.Interface;

using Microsoft.Extensions.Options;
using Platform.Application.Configuration;

/// <summary>
/// Primeiro do pipeline (D26, D44, operations §8 e §10.1): CSP, <c>X-Content-Type-Options: nosniff</c> e
/// <c>Referrer-Policy: no-referrer</c> em <b>todas</b> as respostas — interface, API, Problem
/// Details, erro do framework, health e OpenAPI. Fora de <c>Development</c>, também
/// <c>Strict-Transport-Security: max-age=31536000</c> (sem depender do esquema da requisição, que atrás
/// do proxy chega em HTTP); com <c>Publicacao:NaoIndexar=true</c>, em qualquer ambiente,
/// <c>X-Robots-Tag: noindex, nofollow</c>. Usa <c>OnStarting</c> para valer também depois que o
/// manipulador de exceções limpa a resposta.
/// </summary>
public sealed class MiddlewareCabecalhosSeguranca
{
    /// <summary>Política de conteúdo única da interface e da API, sem nonce nem <c>unsafe-inline</c>.</summary>
    public const string PoliticaConteudo =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Valor do HSTS fora de <c>Development</c> (um ano, sem <c>includeSubDomains</c> nem <c>preload</c>).</summary>
    public const string ValorHsts = "max-age=31536000";

    /// <summary>Valor do <c>X-Robots-Tag</c> com <c>Publicacao:NaoIndexar=true</c>.</summary>
    public const string ValorNaoIndexar = "noindex, nofollow";

    private readonly RequestDelegate _proximo;
    private readonly Func<object, Task> _aoIniciar;

    /// <summary>
    /// Cria o middleware com a política resolvida uma vez a partir do ambiente e das opções de publicação.
    /// </summary>
    /// <param name="proximo">Próximo middleware.</param>
    /// <param name="ambiente">Ambiente do host.</param>
    /// <param name="opcoesPublicacao">Opções de publicação validadas na inicialização.</param>
    public MiddlewareCabecalhosSeguranca(RequestDelegate proximo, IHostEnvironment ambiente, IOptions<OpcoesPublicacao> opcoesPublicacao)
    {
        ArgumentNullException.ThrowIfNull(ambiente);
        ArgumentNullException.ThrowIfNull(opcoesPublicacao);
        _proximo = proximo;
        bool hsts = !ambiente.IsDevelopment();
        bool naoIndexar = opcoesPublicacao.Value.NaoIndexar;
        _aoIniciar = estado =>
        {
            IHeaderDictionary cabecalhos = ((HttpResponse)estado).Headers;
            cabecalhos.ContentSecurityPolicy = PoliticaConteudo;
            cabecalhos.XContentTypeOptions = "nosniff";
            cabecalhos["Referrer-Policy"] = "no-referrer";
            if (hsts)
            {
                cabecalhos.StrictTransportSecurity = ValorHsts;
            }

            if (naoIndexar)
            {
                cabecalhos["X-Robots-Tag"] = ValorNaoIndexar;
            }

            return Task.CompletedTask;
        };
    }

    /// <summary>
    /// Registra os cabeçalhos e segue o pipeline.
    /// </summary>
    /// <param name="contexto">Contexto HTTP.</param>
    /// <returns>Tarefa do pipeline.</returns>
    public Task InvokeAsync(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        contexto.Response.OnStarting(_aoIniciar, contexto.Response);
        return _proximo(contexto);
    }
}
