namespace Platform.Modules;

using Platform.Domain.Access;

/// <summary>
/// Declaração estática de um módulo de negócio (ADR 0005, D27), conferida na inicialização pelo
/// <see cref="ValidadorComposicaoModulos"/>.
/// </summary>
/// <param name="IdModulo">Id <c>^[a-z][a-z0-9-]{1,31}$</c>, igual no backend, no frontend e na API; <c>foundation</c> é reservado.</param>
/// <param name="Responsabilidade">Capacidade de negócio do módulo (1–500 caracteres).</param>
/// <param name="DadosGerenciados">Dados próprios do módulo; na L3 DEVE ser vazia.</param>
/// <param name="ContratosPublicados">Contratos públicos (<c>&lt;id&gt;.&lt;nome&gt;</c>, versão maior ≥ 1).</param>
/// <param name="Dependencias">Contratos exigidos de outros módulos ou da fundação.</param>
/// <param name="Permissoes">Permissões com prefixo <c>&lt;id&gt;.</c> e descrição pt-BR.</param>
public sealed record DeclaracaoModulo(
    string IdModulo,
    string Responsabilidade,
    IReadOnlyList<string> DadosGerenciados,
    IReadOnlyList<ContratoModulo> ContratosPublicados,
    IReadOnlyList<DependenciaContrato> Dependencias,
    IReadOnlyList<DefinicaoPermissao> Permissoes);
