namespace Platform.Modules.Authorization;

using Microsoft.AspNetCore.Http;

/// <summary>
/// Filtro do grupo de cada módulo (operations §7): confere, com <see cref="FiltroExigirPermissao"/>,
/// a permissão declarada pela rota (metadado <see cref="PermissaoExigida"/> de
/// <see cref="ContratoFundacaoAutorizacao.ExigirPermissao{TConstrutor}"/>) antes dos filtros que o
/// host acrescenta depois dele no grupo (registro de uso). Os filtros de grupo rodam antes dos da
/// rota e convenções <c>Finally</c> não alteram o pipeline já montado, por isso a permissão também é
/// conferida aqui. O filtro da própria rota reaproveita a conferência da requisição.
/// </summary>
internal sealed class FiltroPermissaoRotaModulo : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        // A inicialização garante o metadado em toda rota de módulo; ausente → nega (fail closed).
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<PermissaoExigida>() is not { } permissao)
        {
            return Results.Forbid();
        }

        return await new FiltroExigirPermissao(permissao.Codigo).ConferirAsync(context.HttpContext) ?? await next(context);
    }
}
