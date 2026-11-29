namespace Platform.IntegrationTests.Support;

using Platform.Modules;

/// <summary>
/// Módulo só com declaração (sem serviços nem rotas), usado para provar a validação da composição
/// nos dois hosts (T186). Registrado pela fábrica de testes, nunca pela composição distribuída.
/// </summary>
/// <param name="declaracao">Declaração sintética.</param>
public sealed class ModuloDeclarativoTeste(DeclaracaoModulo declaracao) : IModulo
{
    /// <inheritdoc />
    public DeclaracaoModulo Declaracao { get; } = declaracao;

    /// <summary>
    /// Declaração sintética mínima com o id informado.
    /// </summary>
    /// <param name="id">Id do módulo.</param>
    /// <returns>Módulo.</returns>
    public static ModuloDeclarativoTeste ComId(string id) => new(new DeclaracaoModulo(
        IdModulo: id,
        Responsabilidade: "Módulo declarativo de teste.",
        DadosGerenciados: [],
        ContratosPublicados: [],
        Dependencias: [new DependenciaContrato(ContratoFundacaoAutorizacao.Id, ContratoFundacaoAutorizacao.VersaoMaior)],
        Permissoes: []));
}
