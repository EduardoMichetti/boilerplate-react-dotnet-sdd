namespace Platform.Domain.Access;

/// <summary>
/// Permissão declarada em código pela fundação ou por um módulo, com a descrição pt-BR exibida
/// pela interface (D34). A validade é conferida na inicialização pela composição de módulos.
/// </summary>
/// <param name="Codigo">Código no formato de <see cref="CodigosPermissao.PadraoFormato"/> (1–128).</param>
/// <param name="Descricao">Descrição pt-BR, 1–200 caracteres, sem espaços nas pontas nem caracteres de controle.</param>
public sealed record DefinicaoPermissao(string Codigo, string Descricao)
{
    /// <summary>Tamanho máximo da descrição.</summary>
    public const int TamanhoMaximoDescricao = 200;

    /// <summary>
    /// Indica se a descrição atende D34: presente, 1–200 caracteres, sem espaços nas pontas e sem
    /// caracteres de controle.
    /// </summary>
    /// <param name="descricao">Descrição a verificar.</param>
    /// <returns><c>true</c> quando válida.</returns>
    public static bool DescricaoValida(string? descricao) =>
        descricao is { Length: >= 1 and <= TamanhoMaximoDescricao }
        && !char.IsWhiteSpace(descricao[0])
        && !char.IsWhiteSpace(descricao[^1])
        && !descricao.Any(char.IsControl);
}
