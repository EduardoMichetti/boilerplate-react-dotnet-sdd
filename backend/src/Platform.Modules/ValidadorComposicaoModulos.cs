namespace Platform.Modules;

using System.Text.RegularExpressions;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;

/// <summary>
/// Valida a composição de módulos e a fundação na inicialização dos dois hosts (operations §9,
/// D27, D34) e monta o catálogo efetivo. A primeira falha encontrada interrompe com
/// <see cref="ExcecaoComposicaoModulos"/>: verificações de cada declaração, depois duplicidades
/// globais, dependências e ciclos.
/// </summary>
public static partial class ValidadorComposicaoModulos
{
    /// <summary>Id reservado à fundação.</summary>
    public const string IdFundacao = "foundation";

    /// <summary>
    /// Valida a composição com as permissões da fundação.
    /// </summary>
    /// <param name="modulos">Declarações dos módulos compostos.</param>
    /// <returns>Catálogo efetivo.</returns>
    /// <exception cref="ExcecaoComposicaoModulos">Composição inválida.</exception>
    public static CatalogoPermissoesEfetivo Validar(IReadOnlyList<DeclaracaoModulo> modulos) =>
        Validar(modulos, CodigosPermissao.Definicoes);

    /// <summary>
    /// Valida a composição com as permissões da fundação informadas (testes de arquitetura).
    /// </summary>
    /// <param name="modulos">Declarações dos módulos compostos.</param>
    /// <param name="definicoesFundacao">Permissões da fundação.</param>
    /// <returns>Catálogo efetivo.</returns>
    /// <exception cref="ExcecaoComposicaoModulos">Composição inválida.</exception>
    public static CatalogoPermissoesEfetivo Validar(IReadOnlyList<DeclaracaoModulo> modulos, IReadOnlyList<DefinicaoPermissao> definicoesFundacao)
    {
        ArgumentNullException.ThrowIfNull(modulos);
        ArgumentNullException.ThrowIfNull(definicoesFundacao);

        ValidarPermissoes(IdFundacao, definicoesFundacao);
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (DeclaracaoModulo modulo in modulos)
        {
            ValidarDeclaracao(modulo, ids);
        }

        ValidarPermissoesUnicas(definicoesFundacao.Concat(modulos.SelectMany(m => m.Permissoes)));
        Dictionary<string, (string Provedor, int VersaoMaior)> contratos = MapearContratos(modulos);
        Dictionary<string, HashSet<string>> grafo = ValidarDependencias(modulos, contratos);
        ValidarAciclico(grafo);

        return new CatalogoPermissoesEfetivo(
            definicoesFundacao.Concat(modulos.SelectMany(m => m.Permissoes)),
            modulos.Select(m => new ModuloComposto(
                m.IdModulo,
                m.ContratosPublicados
                    .OrderBy(c => c.Id, StringComparer.Ordinal)
                    .Select(c => new ContratoComposto(c.Id, c.VersaoMaior))
                    .ToArray())));
    }

    private static void ValidarDeclaracao(DeclaracaoModulo modulo, HashSet<string> ids)
    {
        string id = modulo.IdModulo ?? string.Empty;
        if (!FormatoIdModulo().IsMatch(id))
        {
            throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ModuloIdInvalido, id);
        }

        if (string.Equals(id, IdFundacao, StringComparison.Ordinal))
        {
            throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ModuloIdReservado, id);
        }

        if (!ids.Add(id))
        {
            throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ModuloDuplicado, id);
        }

        if (modulo.DadosGerenciados is { Count: > 0 })
        {
            throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ModuloDadosNaoSuportados, id);
        }

        ValidarPermissoes(id, modulo.Permissoes ?? []);

        foreach (ContratoModulo contrato in modulo.ContratosPublicados ?? [])
        {
            string idContrato = contrato.Id ?? string.Empty;
            bool formatoValido = idContrato.StartsWith($"{id}.", StringComparison.Ordinal)
                && FormatoNomeContrato().IsMatch(idContrato[(id.Length + 1)..]);
            if (!formatoValido || contrato.VersaoMaior < 1)
            {
                throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ContratoInvalido, id, idContrato);
            }
        }
    }

    private static void ValidarPermissoes(string id, IReadOnlyList<DefinicaoPermissao> permissoes)
    {
        foreach (DefinicaoPermissao permissao in permissoes)
        {
            string codigo = permissao.Codigo ?? string.Empty;
            if (!CodigosPermissao.FormatoValido(codigo) || !codigo.StartsWith($"{id}.", StringComparison.Ordinal))
            {
                throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.PermissaoPrefixoInvalido, id, codigo);
            }

            if (!DefinicaoPermissao.DescricaoValida(permissao.Descricao))
            {
                throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.PermissaoDescricaoInvalida, id, codigo);
            }
        }
    }

    private static void ValidarPermissoesUnicas(IEnumerable<DefinicaoPermissao> permissoes)
    {
        HashSet<string> codigos = new(StringComparer.Ordinal);
        foreach (DefinicaoPermissao permissao in permissoes)
        {
            if (!codigos.Add(permissao.Codigo))
            {
                throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.PermissaoDuplicada, permissao.Codigo);
            }
        }
    }

    private static Dictionary<string, (string Provedor, int VersaoMaior)> MapearContratos(IReadOnlyList<DeclaracaoModulo> modulos)
    {
        Dictionary<string, (string Provedor, int VersaoMaior)> contratos = new(StringComparer.Ordinal)
        {
            [ContratoFundacaoAutorizacao.Id] = (IdFundacao, ContratoFundacaoAutorizacao.VersaoMaior),
        };
        foreach (DeclaracaoModulo modulo in modulos)
        {
            foreach (ContratoModulo contrato in modulo.ContratosPublicados ?? [])
            {
                if (!contratos.TryAdd(contrato.Id, (modulo.IdModulo, contrato.VersaoMaior)))
                {
                    throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.ContratoDuplicado, contrato.Id);
                }
            }
        }

        return contratos;
    }

    private static Dictionary<string, HashSet<string>> ValidarDependencias(
        IReadOnlyList<DeclaracaoModulo> modulos,
        Dictionary<string, (string Provedor, int VersaoMaior)> contratos)
    {
        Dictionary<string, HashSet<string>> grafo = new(StringComparer.Ordinal);
        foreach (DeclaracaoModulo modulo in modulos)
        {
            HashSet<string> dependeDe = new(StringComparer.Ordinal);
            foreach (DependenciaContrato dependencia in modulo.Dependencias ?? [])
            {
                if (!contratos.TryGetValue(dependencia.IdContrato ?? string.Empty, out (string Provedor, int VersaoMaior) contrato))
                {
                    throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.DependenciaNaoAtendida, modulo.IdModulo, dependencia.IdContrato ?? string.Empty);
                }

                if (string.Equals(contrato.Provedor, modulo.IdModulo, StringComparison.Ordinal))
                {
                    throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.DependenciaCiclica, modulo.IdModulo);
                }

                if (contrato.VersaoMaior != dependencia.VersaoMaior)
                {
                    throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.DependenciaNaoAtendida, modulo.IdModulo, dependencia.IdContrato!);
                }

                if (!string.Equals(contrato.Provedor, IdFundacao, StringComparison.Ordinal))
                {
                    dependeDe.Add(contrato.Provedor);
                }
            }

            grafo[modulo.IdModulo] = dependeDe;
        }

        return grafo;
    }

    private static void ValidarAciclico(Dictionary<string, HashSet<string>> grafo)
    {
        HashSet<string> concluidos = new(StringComparer.Ordinal);
        List<string> caminho = [];
        foreach (string modulo in grafo.Keys.Order(StringComparer.Ordinal))
        {
            Visitar(modulo, grafo, concluidos, caminho);
        }
    }

    private static void Visitar(string modulo, Dictionary<string, HashSet<string>> grafo, HashSet<string> concluidos, List<string> caminho)
    {
        if (concluidos.Contains(modulo))
        {
            return;
        }

        int indice = caminho.IndexOf(modulo);
        if (indice >= 0)
        {
            throw new ExcecaoComposicaoModulos(CodigosComposicaoModulos.DependenciaCiclica, [.. caminho[indice..]]);
        }

        caminho.Add(modulo);
        foreach (string dependencia in grafo[modulo].Order(StringComparer.Ordinal))
        {
            Visitar(dependencia, grafo, concluidos, caminho);
        }

        caminho.RemoveAt(caminho.Count - 1);
        concluidos.Add(modulo);
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{1,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoIdModulo();

    [GeneratedRegex("^[a-z][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoNomeContrato();
}
