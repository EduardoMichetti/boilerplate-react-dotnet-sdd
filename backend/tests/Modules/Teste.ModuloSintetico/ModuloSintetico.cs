namespace Teste.ModuloSintetico;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Platform.Modules;
using Teste.ModuloSintetico.Contracts;

/// <summary>
/// Módulo sintético de SC-004 (ADR 0005 §6, D29): uma única operação
/// <c>GET /api/v1/modules/teste-sintetico/eco</c> → <c>{ "eco": "ok" }</c>, protegida pela
/// permissão própria <c>teste-sintetico.eco.ler</c>. Sem dados nem serviços.
/// </summary>
public sealed class ModuloSintetico : IModulo
{
    /// <inheritdoc />
    public DeclaracaoModulo Declaracao => ContratoModuloSintetico.Declaracao;

    /// <inheritdoc />
    public void MapearRotas(RouteGroupBuilder grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        grupo.MapGet(ContratoModuloSintetico.RotaEco, () => TypedResults.Ok(new RespostaEco("ok")))
            .ExigirPermissao(ContratoModuloSintetico.PermissaoEcoLer);
    }
}
