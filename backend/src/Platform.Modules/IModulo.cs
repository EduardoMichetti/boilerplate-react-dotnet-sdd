namespace Platform.Modules;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Módulo de negócio incluído no produto em compilação pela lista única de <c>App.Composition</c>
/// (ADR 0005). A implementação só referencia <c>Platform.Modules</c>, <c>Platform.Application</c>,
/// <c>Platform.Domain</c> e <c>*.Contracts</c> de outros módulos.
/// </summary>
public interface IModulo
{
    /// <summary>Declaração estática validada na inicialização.</summary>
    DeclaracaoModulo Declaracao { get; }

    /// <summary>
    /// Registra os serviços do módulo nos dois hosts.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    void AdicionarServicos(IServiceCollection servicos)
    {
    }

    /// <summary>
    /// Mapeia as rotas do módulo no grupo <c>/api/v1/modules/{id}</c>, já protegido por tenant,
    /// marcador, sessão, CSRF e instalação ativa. Cada rota declara a permissão exigida com
    /// <see cref="ContratoFundacaoAutorizacao.ExigirPermissao{TConstrutor}"/>.
    /// </summary>
    /// <param name="grupo">Grupo do módulo.</param>
    void MapearRotas(RouteGroupBuilder grupo)
    {
    }
}
