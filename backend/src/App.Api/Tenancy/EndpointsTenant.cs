namespace App.Api.Tenancy;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using App.Api.Interface;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Platform.Application.Tenancy;

/// <summary>
/// Corpo de <c>GET /api/v1/tenant</c> (schema <c>PublicTenant</c> do contrato 2.2.0).
/// </summary>
/// <param name="Id">Tenant da instalação.</param>
/// <param name="NomeExibicao">Nome de exibição (1–120).</param>
/// <param name="IdBuild">32 hexadecimais minúsculos do build servido, ou <c>sem-interface</c>.</param>
public sealed record RespostaIdentidadePublicaTenant(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("displayName"), StringLength(120, MinimumLength = 1)] string NomeExibicao,
    [property: JsonPropertyName("buildId"), RegularExpression("^(sem-interface|[0-9a-f]{32})$")] string IdBuild);

/// <summary>
/// <c>GET /api/v1/tenant</c> (D23, operations §7): anônima, fora do <c>X-Tenant-Id</c>, da
/// autenticação e do registro de uso (não carrega o metadado das rotas L2), <c>no-store</c>.
/// </summary>
public static class EndpointsTenant
{
    /// <summary>Rota relativa ao grupo <c>/api/v1</c>.</summary>
    public const string Rota = "/tenant";

    /// <summary>
    /// Registra o caso de uso.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarIdentidadePublicaTenant(this IServiceCollection servicos)
    {
        servicos.AddScoped<ConsultarIdentidadePublicaTenant>();
        return servicos;
    }

    /// <summary>
    /// Mapeia a rota no grupo <c>/api/v1</c>.
    /// </summary>
    /// <param name="grupo">Grupo <c>/api/v1</c>.</param>
    /// <returns>O mesmo grupo.</returns>
    public static RouteGroupBuilder MapearEndpointsTenant(this RouteGroupBuilder grupo)
    {
        grupo.MapGet(Rota, async (
                [FromServices] ConsultarIdentidadePublicaTenant consulta,
                [FromServices] IOptions<OpcoesInterface> interfaceServida,
                HttpContext contexto,
                CancellationToken tokenCancelamento) =>
            {
                IdentidadePublicaTenant identidade = await consulta.ExecutarAsync(interfaceServida.Value.IdBuildServido, tokenCancelamento);
                contexto.Response.Headers.CacheControl = "no-store";
                return Results.Ok(new RespostaIdentidadePublicaTenant(identidade.IdTenant, identidade.NomeExibicao, identidade.IdBuild));
            })
            .WithName("getPublicTenant")
            .WithTags("TenantContext")
            .WithSummary("Consultar a identidade pública da instalação")
            .WithDescription(
                "Anônima: sem X-Tenant-Id (header presente é ignorado) e sem lookup de sessão. Devolve id, nome de exibição e " +
                "buildId da interface servida com a instalação ativa ou inativa, sem revelar o estado. Configuração inválida, " +
                "marcador divergente, cadeia de migrations incompleta ou banco indisponível → 503 genérico. Não emite cookies.")
            .Produces<RespostaIdentidadePublicaTenant>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return grupo;
    }
}
