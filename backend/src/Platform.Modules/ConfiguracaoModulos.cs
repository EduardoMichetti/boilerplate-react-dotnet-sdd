namespace Platform.Modules;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Ports;
using Platform.Modules.Authorization;

/// <summary>
/// Marcador de opções cuja validação na inicialização confere a composição de módulos (D27): a
/// validação roda depois do <c>Build()</c>, quando a fábrica de testes já pode ter acrescentado
/// módulos, e a falha encerra a inicialização com o diagnóstico de <see cref="ExcecaoComposicaoModulos"/>.
/// </summary>
public sealed class OpcoesComposicaoModulos
{
}

/// <summary>
/// Registro, validação e mapeamento dos módulos compostos, usados pelos dois hosts via
/// <c>App.Composition</c>.
/// </summary>
public static class ConfiguracaoModulos
{
    /// <summary>
    /// Registra os módulos, seus serviços, o catálogo efetivo e a validação na inicialização.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <param name="modulos">Módulos da lista única.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarModulos(this IServiceCollection servicos, IEnumerable<IModulo> modulos)
    {
        ArgumentNullException.ThrowIfNull(servicos);
        ArgumentNullException.ThrowIfNull(modulos);
        foreach (IModulo modulo in modulos)
        {
            servicos.AddSingleton(modulo);
            modulo.AdicionarServicos(servicos);
        }

        servicos.TryAddSingleton(provedor => ValidadorComposicaoModulos.Validar(
            provedor.GetServices<IModulo>().Select(m => m.Declaracao).ToArray()));
        servicos.TryAddSingleton<ICatalogoPermissoes>(provedor => provedor.GetRequiredService<CatalogoPermissoesEfetivo>());
        servicos.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OpcoesComposicaoModulos>, ValidadorOpcoesComposicaoModulos>());
        servicos.AddOptions<OpcoesComposicaoModulos>().ValidateOnStart();
        return servicos;
    }

    /// <summary>
    /// Valida a composição registrada (host sem <c>IHost</c>, como o operacional).
    /// </summary>
    /// <param name="provedor">Provedor de serviços.</param>
    /// <returns>Catálogo efetivo.</returns>
    /// <exception cref="ExcecaoComposicaoModulos">Composição inválida.</exception>
    public static CatalogoPermissoesEfetivo ValidarComposicaoModulos(this IServiceProvider provedor)
    {
        ArgumentNullException.ThrowIfNull(provedor);
        return provedor.GetRequiredService<CatalogoPermissoesEfetivo>();
    }

    /// <summary>
    /// Mapeia um grupo <c>/{id}</c> por módulo composto sob <paramref name="raiz"/>: configuração
    /// comum do host → permissão declarada pela rota → conclusão do host → rotas do módulo. Exige,
    /// na inicialização, que toda rota declare uma permissão do próprio módulo.
    /// </summary>
    /// <remarks>
    /// Filtros de grupo rodam antes dos filtros da rota, e convenções <c>Finally</c> não alteram o
    /// pipeline de filtros já montado. Por isso a permissão é conferida no grupo (a partir do metadado
    /// <see cref="PermissaoExigida"/>), antes do que <paramref name="concluirGrupo"/> acrescenta.
    /// </remarks>
    /// <param name="raiz">Grupo raiz dos módulos (ex.: <c>/api/v1/modules</c>).</param>
    /// <param name="configurarGrupo">Filtros e metadados comuns do host, aplicados antes da permissão.</param>
    /// <param name="concluirGrupo">Filtros do host aplicados depois da permissão e imediatamente antes das rotas (ex.: registro de uso).</param>
    /// <returns>O mesmo grupo raiz.</returns>
    public static RouteGroupBuilder MapearModulos(
        this RouteGroupBuilder raiz,
        Action<RouteGroupBuilder> configurarGrupo,
        Action<RouteGroupBuilder> concluirGrupo)
    {
        ArgumentNullException.ThrowIfNull(raiz);
        ArgumentNullException.ThrowIfNull(configurarGrupo);
        ArgumentNullException.ThrowIfNull(concluirGrupo);
        IServiceProvider servicos = ((IEndpointRouteBuilder)raiz).ServiceProvider;
        foreach (IModulo modulo in servicos.GetServices<IModulo>())
        {
            DeclaracaoModulo declaracao = modulo.Declaracao;
            RouteGroupBuilder grupo = raiz.MapGroup($"/{declaracao.IdModulo}");
            configurarGrupo(grupo);
            grupo.AddEndpointFilter(new FiltroPermissaoRotaModulo());
            concluirGrupo(grupo);
            ((IEndpointConventionBuilder)grupo).Finally(rota => ExigirPermissaoDoModulo(declaracao, rota));
            modulo.MapearRotas(grupo);
        }

        return raiz;
    }

    private static void ExigirPermissaoDoModulo(DeclaracaoModulo declaracao, EndpointBuilder rota)
    {
        PermissaoExigida? permissao = rota.Metadata.OfType<PermissaoExigida>().LastOrDefault();
        bool declarada = permissao is not null
            && declaracao.Permissoes.Any(p => string.Equals(p.Codigo, permissao.Codigo, StringComparison.Ordinal));
        if (!declarada)
        {
            throw new InvalidOperationException(
                $"Toda rota do módulo '{declaracao.IdModulo}' deve exigir, com ExigirPermissao, uma permissão declarada pelo próprio módulo.");
        }
    }

    private sealed class ValidadorOpcoesComposicaoModulos(IServiceProvider provedor) : IValidateOptions<OpcoesComposicaoModulos>
    {
        public ValidateOptionsResult Validate(string? name, OpcoesComposicaoModulos options)
        {
            try
            {
                _ = provedor.GetRequiredService<CatalogoPermissoesEfetivo>();
                return ValidateOptionsResult.Success;
            }
            catch (ExcecaoComposicaoModulos ex)
            {
                return ValidateOptionsResult.Fail(ex.Message);
            }
        }
    }
}
