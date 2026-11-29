namespace Platform.Modules;

using Platform.Application.Access.Ports;
using Platform.Domain.Access;

/// <summary>
/// Catálogo efetivo validado: permissões da fundação e dos módulos compostos (ordenadas por código)
/// e os módulos com seus contratos (ordenados por id). Imutável depois da inicialização.
/// </summary>
public sealed class CatalogoPermissoesEfetivo : ICatalogoPermissoes
{
    private readonly Dictionary<string, string> _descricoes;

    /// <summary>
    /// Cria o catálogo a partir de declarações já validadas.
    /// </summary>
    /// <param name="definicoes">Permissões da fundação e dos módulos.</param>
    /// <param name="modulos">Módulos compostos.</param>
    internal CatalogoPermissoesEfetivo(IEnumerable<DefinicaoPermissao> definicoes, IEnumerable<ModuloComposto> modulos)
    {
        Definicoes = definicoes.OrderBy(d => d.Codigo, StringComparer.Ordinal).ToArray();
        Modulos = modulos.OrderBy(m => m.Id, StringComparer.Ordinal).ToArray();
        _descricoes = Definicoes.ToDictionary(d => d.Codigo, d => d.Descricao, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public IReadOnlyList<DefinicaoPermissao> Definicoes { get; }

    /// <inheritdoc />
    public IReadOnlyList<ModuloComposto> Modulos { get; }

    /// <inheritdoc />
    public bool Contem(string? codigo) => codigo is not null && _descricoes.ContainsKey(codigo);

    /// <inheritdoc />
    public string? ObterDescricao(string? codigo) =>
        codigo is not null && _descricoes.TryGetValue(codigo, out string? descricao) ? descricao : null;
}
