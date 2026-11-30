namespace Platform.Application.Access.Ports;

using Platform.Domain.Access;

/// <summary>
/// Catálogo efetivo da instalação (D27, D34): permissões da fundação e dos módulos compostos, com
/// descrição pt-BR, e os módulos com seus contratos publicados. Montado e validado na
/// inicialização por <c>Platform.Modules</c>; concessão gravada fora dele é inerte.
/// </summary>
public interface ICatalogoPermissoes
{
    /// <summary>Permissões efetivas, ordenadas por código.</summary>
    IReadOnlyList<DefinicaoPermissao> Definicoes { get; }

    /// <summary>Módulos compostos, ordenados por id.</summary>
    IReadOnlyList<ModuloComposto> Modulos { get; }

    /// <summary>
    /// Indica se o código pertence ao catálogo efetivo (comparação ordinal exata).
    /// </summary>
    /// <param name="codigo">Código.</param>
    /// <returns><c>true</c> quando efetivo.</returns>
    bool Contem(string? codigo);

    /// <summary>
    /// Descrição pt-BR declarada para o código.
    /// </summary>
    /// <param name="codigo">Código.</param>
    /// <returns>Descrição ou nulo quando o código não é efetivo.</returns>
    string? ObterDescricao(string? codigo);
}

/// <summary>
/// Módulo composto anunciado em <c>/context</c>.
/// </summary>
/// <param name="Id">Id do módulo.</param>
/// <param name="Contratos">Contratos publicados, ordenados por id.</param>
public sealed record ModuloComposto(string Id, IReadOnlyList<ContratoComposto> Contratos);

/// <summary>
/// Contrato publicado por um módulo composto.
/// </summary>
/// <param name="Id">Id do contrato (<c>&lt;modulo&gt;.&lt;nome&gt;</c>).</param>
/// <param name="VersaoMaior">Versão maior (≥ 1).</param>
public sealed record ContratoComposto(string Id, int VersaoMaior);
