namespace Platform.Modules;

using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Application.Configuration;
using Platform.Modules.Authorization;

/// <summary>
/// Contrato da fundação para módulos — <c>foundation.autorizacao</c> v1 (operations §9): identidade
/// do usuário corrente (id, tenant) e <see cref="ExigirPermissao{TConstrutor}"/> em endpoints do grupo
/// do módulo, avaliada contra a concessão atual e o catálogo efetivo. Mudança incompatível
/// incrementa a versão maior (FR-021).
/// </summary>
public static class ContratoFundacaoAutorizacao
{
    /// <summary>Id do contrato.</summary>
    public const string Id = "foundation.autorizacao";

    /// <summary>Versão maior publicada.</summary>
    public const int VersaoMaior = 1;

    /// <summary>
    /// Exige a permissão vigente no banco e presente no catálogo efetivo (403 <c>TENANT_ACCESS_DENIED</c>).
    /// </summary>
    /// <typeparam name="TConstrutor">Endpoint ou grupo.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <param name="codigoPermissao">Código da permissão exigida.</param>
    /// <returns>O mesmo construtor.</returns>
    public static TConstrutor ExigirPermissao<TConstrutor>(this TConstrutor construtor, string codigoPermissao)
        where TConstrutor : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(construtor);
        construtor.AddEndpointFilter(new FiltroExigirPermissao(codigoPermissao));
        construtor.WithMetadata(new PermissaoExigida(codigoPermissao));
        return construtor;
    }

    /// <summary>
    /// Identidade do usuário corrente da sessão autenticada.
    /// </summary>
    /// <param name="contexto">Contexto HTTP da rota do módulo.</param>
    /// <returns>Identidade, ou nulo fora de uma sessão autenticada.</returns>
    public static IdentidadeCorrenteModulo? ObterIdentidadeCorrente(this HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (!Guid.TryParse(contexto.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid idUsuario))
        {
            return null;
        }

        Guid idTenant = contexto.RequestServices.GetRequiredService<IOptions<OpcoesInstalacaoTenant>>().Value.IdTenant;
        return new IdentidadeCorrenteModulo(idUsuario, idTenant);
    }
}

/// <summary>
/// Identidade corrente exposta a módulos pelo contrato <c>foundation.autorizacao</c> v1.
/// </summary>
/// <param name="IdUsuario">Conta da sessão.</param>
/// <param name="IdTenant">Tenant da instalação.</param>
public sealed record IdentidadeCorrenteModulo(Guid IdUsuario, Guid IdTenant);
