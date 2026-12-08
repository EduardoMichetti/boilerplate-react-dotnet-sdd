namespace Platform.Domain.Access;

/// <summary>
/// Papel de quem executou a operação restrita (data-model §10.3), determinado pelo grupo PostgreSQL do login
/// conectado (<c>&lt;banco&gt;_operador</c> ou <c>&lt;banco&gt;_agendador</c>), nunca por argumento.
/// </summary>
public enum PapelExecutorOperacao
{
    /// <summary>Operador humano, membro de <c>&lt;banco&gt;_operador</c>.</summary>
    Operador = 0,

    /// <summary>Login do agendador, membro de <c>&lt;banco&gt;_agendador</c>; só executa <c>sessao limpar</c>.</summary>
    Agendador = 1
}

/// <summary>
/// Regra do papel do executor (operations §10.4), a mesma do CHECK <c>ck_operacoes_acesso_papel_executor</c>.
/// </summary>
public static class RegrasPapelExecutor
{
    /// <summary>
    /// Indica se o papel pode executar a operação: <c>Operador</c> executa todas; <c>Agendador</c>, só
    /// <see cref="TipoOperacaoAcesso.LimparSessoes"/>.
    /// </summary>
    /// <param name="papel">Papel do executor.</param>
    /// <param name="tipo">Operação pretendida.</param>
    /// <returns><see langword="true"/> quando o papel é conhecido e admite a operação.</returns>
    public static bool PodeExecutar(this PapelExecutorOperacao papel, TipoOperacaoAcesso tipo) =>
        papel switch
        {
            PapelExecutorOperacao.Operador => true,
            PapelExecutorOperacao.Agendador => tipo == TipoOperacaoAcesso.LimparSessoes,
            _ => false,
        };
}
