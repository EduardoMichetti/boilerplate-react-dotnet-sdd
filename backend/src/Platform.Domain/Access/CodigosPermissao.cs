namespace Platform.Domain.Access;

using System.Text.RegularExpressions;

/// <summary>
/// Catálogo fechado das permissões da fundação, declarado no código-fonte e versionado com o
/// produto, e o formato comum a fundação e módulos. Código publicado nunca é reutilizado nem
/// renomeado sem migration de dados. O catálogo efetivo (fundação + módulos compostos) é montado
/// por <c>Platform.Modules</c>.
/// </summary>
public static partial class CodigosPermissao
{
    /// <summary>
    /// Formato obrigatório dos códigos (G7, revisto em D34 com hífen no primeiro segmento para o
    /// prefixo de módulo), também validado por CHECK no banco.
    /// </summary>
    public const string PadraoFormato = @"^[a-z][a-z0-9-]*(\.[a-z][a-z0-9]*)+$";

    /// <summary>Tamanho máximo do código.</summary>
    public const int TamanhoMaximo = 128;

    /// <summary>
    /// Permite consultar o próprio contexto de acesso no tenant (<c>GET /api/v1/context</c>).
    /// </summary>
    public const string FundacaoContextoLer = "foundation.context.read";

    /// <summary>
    /// Permissões da fundação com a descrição pt-BR (D34).
    /// </summary>
    public static IReadOnlyList<DefinicaoPermissao> Definicoes { get; } =
    [
        new(FundacaoContextoLer, "Consultar o próprio contexto de acesso"),
    ];

    /// <summary>
    /// Todos os códigos da fundação.
    /// </summary>
    public static IReadOnlyList<string> Todos { get; } = Definicoes.Select(d => d.Codigo).ToArray();

    /// <summary>
    /// Indica se o código pertence ao catálogo da fundação (comparação ordinal exata).
    /// </summary>
    /// <param name="codigo">Código a verificar.</param>
    /// <returns><c>true</c> somente para código da fundação.</returns>
    public static bool EhConhecido(string? codigo) =>
        codigo is not null && Todos.Contains(codigo, StringComparer.Ordinal);

    /// <summary>
    /// Indica se o código respeita o formato e o tamanho (1–128).
    /// </summary>
    /// <param name="codigo">Código a verificar.</param>
    /// <returns><c>true</c> quando o formato é válido.</returns>
    public static bool FormatoValido(string? codigo) =>
        codigo is { Length: >= 1 and <= TamanhoMaximo } && ExpressaoFormato().IsMatch(codigo);

    [GeneratedRegex(PadraoFormato, RegexOptions.CultureInvariant)]
    private static partial Regex ExpressaoFormato();
}
