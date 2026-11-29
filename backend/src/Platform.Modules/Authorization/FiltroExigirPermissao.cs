namespace Platform.Modules.Authorization;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access;
using Platform.Application.Access.Ports;

/// <summary>
/// G31/T161, movido para <c>Platform.Modules</c> na T189 sem alterar o comportamento: exige a
/// concessão <paramref name="codigoPermissao"/> vigente no banco nesta chamada (lida por
/// <see cref="IConsultaContextoAcesso"/>, nunca de claims copiados no login) e presente no catálogo
/// efetivo (<see cref="ICatalogoPermissoes"/>; concessão inerte não autoriza), depois da instalação
/// ativa e antes do registro de uso. Ausente → 403 <c>TENANT_ACCESS_DENIED</c> sem chegar ao handler.
/// </summary>
/// <remarks>
/// As respostas saem pelo esquema de autenticação da sessão, sem depender de <c>App.Api</c>:
/// <see cref="Results.Challenge"/> chega ao ponto único do 401 (<c>OnRedirectToLogin</c>, com o
/// motivo D37 registrado aqui como <see cref="MotivoNegacaoSessao.Invalida"/> quando a autenticação
/// não registrou outro) e <see cref="Results.Forbid"/> ao 403 <c>TENANT_ACCESS_DENIED</c>
/// (<c>OnRedirectToAccessDenied</c>).
/// </remarks>
/// <param name="codigoPermissao">Código da permissão exigida.</param>
public sealed class FiltroExigirPermissao(string codigoPermissao) : IEndpointFilter
{
    /// <summary>
    /// Código da permissão exigida.
    /// </summary>
    public string CodigoPermissao { get; } = !string.IsNullOrWhiteSpace(codigoPermissao)
        ? codigoPermissao
        : throw new ArgumentException("Código de permissão obrigatório.", nameof(codigoPermissao));

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        HttpContext http = context.HttpContext;
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid idUsuario))
        {
            return NaoAutenticado(http);
        }

        IConsultaContextoAcesso consulta = http.RequestServices.GetRequiredService<IConsultaContextoAcesso>();
        DadosContaAcesso? conta = await consulta.ObterContaAsync(idUsuario, http.RequestAborted);
        if (conta is null)
        {
            return NaoAutenticado(http);
        }

        ICatalogoPermissoes catalogo = http.RequestServices.GetRequiredService<ICatalogoPermissoes>();
        if (!catalogo.Contem(CodigoPermissao) || !conta.Permissoes.Contains(CodigoPermissao, StringComparer.Ordinal))
        {
            return Results.Forbid();
        }

        return await next(context);
    }

    private static IResult NaoAutenticado(HttpContext http)
    {
        IContextoNegacaoSessao negacao = http.RequestServices.GetRequiredService<IContextoNegacaoSessao>();
        if (negacao.Motivo is null)
        {
            negacao.Registrar(MotivoNegacaoSessao.Invalida);
        }

        return Results.Challenge();
    }
}

/// <summary>
/// Metadado da permissão exigida por uma rota (usado para conferir que toda rota de módulo declara
/// uma permissão do próprio módulo).
/// </summary>
/// <param name="Codigo">Código exigido.</param>
public sealed record PermissaoExigida(string Codigo);
