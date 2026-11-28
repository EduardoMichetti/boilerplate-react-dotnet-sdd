namespace App.Api.Interface;

/// <summary>
/// Primeiro do pipeline (D26, operations §8): CSP, <c>X-Content-Type-Options: nosniff</c> e
/// <c>Referrer-Policy: no-referrer</c> em <b>todas</b> as respostas — interface, API, Problem
/// Details, erro do framework, health e OpenAPI. Usa <c>OnStarting</c> para valer também depois
/// que o manipulador de exceções limpa a resposta. Sem HSTS (L4).
/// </summary>
/// <param name="proximo">Próximo middleware.</param>
public sealed class MiddlewareCabecalhosSeguranca(RequestDelegate proximo)
{
    /// <summary>Política de conteúdo única da interface e da API, sem nonce nem <c>unsafe-inline</c>.</summary>
    public const string PoliticaConteudo =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// Registra os cabeçalhos e segue o pipeline.
    /// </summary>
    /// <param name="contexto">Contexto HTTP.</param>
    /// <returns>Tarefa do pipeline.</returns>
    public Task InvokeAsync(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        contexto.Response.OnStarting(
            static estado =>
            {
                IHeaderDictionary cabecalhos = ((HttpResponse)estado).Headers;
                cabecalhos.ContentSecurityPolicy = PoliticaConteudo;
                cabecalhos.XContentTypeOptions = "nosniff";
                cabecalhos["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            },
            contexto.Response);
        return proximo(contexto);
    }
}
