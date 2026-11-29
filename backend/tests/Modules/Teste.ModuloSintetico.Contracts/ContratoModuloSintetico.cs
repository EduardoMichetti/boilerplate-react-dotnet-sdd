namespace Teste.ModuloSintetico.Contracts;

using Platform.Domain.Access;
using Platform.Modules;

/// <summary>
/// Contrato público <c>teste-sintetico.eco</c> v1 do módulo sintético de SC-004 (ADR 0005 §6,
/// D29): declaração do módulo, permissão e formato da resposta. Descrito em
/// <c>contracts/openapi.json</c>, que não é servido pela instância.
/// </summary>
public static class ContratoModuloSintetico
{
    /// <summary>Id do módulo.</summary>
    public const string IdModulo = "teste-sintetico";

    /// <summary>Id do contrato publicado.</summary>
    public const string IdContrato = "teste-sintetico.eco";

    /// <summary>Versão maior do contrato publicado.</summary>
    public const int VersaoMaior = 1;

    /// <summary>Permissão exigida pela operação de eco.</summary>
    public const string PermissaoEcoLer = "teste-sintetico.eco.ler";

    /// <summary>Descrição pt-BR da permissão.</summary>
    public const string DescricaoPermissaoEcoLer = "Ler o eco sintético de teste";

    /// <summary>Rota da operação, relativa ao grupo <c>/api/v1/modules/teste-sintetico</c>.</summary>
    public const string RotaEco = "/eco";

    /// <summary>Declaração estática validada na inicialização dos dois hosts.</summary>
    public static DeclaracaoModulo Declaracao { get; } = new(
        IdModulo: IdModulo,
        Responsabilidade: "Módulo sintético de teste que prova a inclusão e a omissão de módulos (SC-004).",
        DadosGerenciados: [],
        ContratosPublicados: [new ContratoModulo(IdContrato, VersaoMaior)],
        Dependencias: [new DependenciaContrato(ContratoFundacaoAutorizacao.Id, ContratoFundacaoAutorizacao.VersaoMaior)],
        Permissoes: [new DefinicaoPermissao(PermissaoEcoLer, DescricaoPermissaoEcoLer)]);
}

/// <summary>
/// Resposta de <c>GET /api/v1/modules/teste-sintetico/eco</c> (<c>{ "eco": "ok" }</c>).
/// </summary>
/// <param name="Eco">Valor fixo <c>ok</c>.</param>
public sealed record RespostaEco(string Eco);
