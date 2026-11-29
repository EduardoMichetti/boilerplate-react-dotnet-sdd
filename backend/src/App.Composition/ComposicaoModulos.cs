namespace App.Composition;

using Microsoft.Extensions.DependencyInjection;
using Platform.Modules;

/// <summary>
/// Lista única dos módulos do produto (ADR 0005, D27) — vazia na base. Incluir um módulo =
/// referenciar seus projetos em <c>App.Composition.csproj</c> e acrescentar a instância aqui;
/// omitir = remover a referência. Sem ativação por configuração. Usada pelos dois hosts
/// (<c>App.Api</c> e <c>Platform.Operations</c>); a validação roda depois do <c>Build()</c>
/// (na API, ao iniciar o host; no operacional, antes de conectar) e a falha encerra a inicialização.
/// </summary>
public static class ComposicaoModulos
{
    /// <summary>Módulos compostos no produto.</summary>
    public static IReadOnlyList<IModulo> Modulos { get; } = [];

    /// <summary>
    /// Registra os módulos da lista única, o catálogo efetivo e a validação da composição.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarComposicaoModulos(this IServiceCollection servicos) =>
        servicos.AdicionarModulos(Modulos);
}
