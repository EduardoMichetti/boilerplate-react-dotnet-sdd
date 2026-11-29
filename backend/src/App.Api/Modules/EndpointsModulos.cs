namespace App.Api.Modules;

using App.Api.Access;
using App.Api.Diagnostics;
using Microsoft.AspNetCore.Antiforgery;
using Platform.Modules;

/// <summary>
/// Rotas dos módulos compostos (operations §7, D27): um grupo <c>/api/v1/modules/{idModulo}</c> por
/// módulo, fora do documento OpenAPI servido, <c>no-store</c> (prefixo <c>/api</c>), na ordem
/// tenant (400/403) → marcador (503) → sessão (401) → corpo/validação → CSRF nos métodos não
/// seguros (400) → instalação ativa (409) → permissão declarada vigente no catálogo efetivo (403)
/// → registro de uso da sessão → handler. Módulo omitido: rota inexistente → 404 JSON.
/// </summary>
public static class EndpointsModulos
{
    /// <summary>Rota relativa ao grupo <c>/api/v1</c>.</summary>
    public const string Rota = "/modules";

    /// <summary>
    /// Mapeia os grupos dos módulos compostos.
    /// </summary>
    /// <param name="grupoV1">Grupo <c>/api/v1</c> (com a validação de corpo).</param>
    /// <returns>O mesmo grupo.</returns>
    public static RouteGroupBuilder MapearEndpointsModulos(this RouteGroupBuilder grupoV1)
    {
        ArgumentNullException.ThrowIfNull(grupoV1);
        grupoV1.MapGroup(Rota)
            .ExcludeFromDescription()
            .MapearModulos(
                configurarGrupo: grupo => grupo
                    // Mesmo fluxo das rotas de acesso: tenant, marcador e autenticação de cookie.
                    .WithMetadata(new RotaAcessoL2())
                    .RequireAuthorization(ConfiguracaoAutenticacaoSessao.PoliticaRecursoProprio)
                    .AddEndpointFilter<RouteGroupBuilder, FiltroCsrfMetodosNaoSeguros>()
                    .ExigirInstalacaoAtiva(),
                // Registro de uso por último, imediatamente antes do handler e depois da permissão da rota.
                concluirRota: rota => rota.FilterFactories.Add((_, proximo) =>
                {
                    ObjectFactory fabrica = ActivatorUtilities.CreateFactory(typeof(FiltroRegistroUsoSessao), Type.EmptyTypes);
                    return invocacao => ((IEndpointFilter)fabrica(invocacao.HttpContext.RequestServices, null)).InvokeAsync(invocacao, proximo);
                }));
        return grupoV1;
    }
}

/// <summary>
/// CSRF explícito nos métodos não seguros das rotas de módulo: token antiforgery ausente ou
/// inválido para a identidade corrente → 400 <c>CSRF_INVALID</c>.
/// </summary>
/// <param name="antiforgery">Serviço antiforgery.</param>
public sealed class FiltroCsrfMetodosNaoSeguros(IAntiforgery antiforgery) : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        string metodo = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo) || HttpMethods.IsTrace(metodo))
        {
            return await next(context);
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return ConfiguracaoProblemDetails.Resultado(ConfiguracaoProblemDetails.CsrfInvalido());
        }

        return await next(context);
    }
}
