namespace Platform.Application.Access.Operations.Ports;

/// <summary>
/// Porta para <c>sessao revogar-todas</c> (D47, operations §10.3): revoga, na transação corrente da operação,
/// toda sessão com <c>RevogadaEm</c> nulo, rastreada com a <c>Versao</c> esperada (ticket descartado, sem
/// atualização em lote direta no banco). Conflito de versão sobe como exceção, classificada pelo caso de uso.
/// </summary>
public interface IRevogacaoTodasSessoes
{
    /// <summary>
    /// Revoga todas as sessões não revogadas no instante informado.
    /// </summary>
    /// <param name="instante">Instante da operação, gravado em <c>RevogadaEm</c>.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Quantidade de sessões revogadas.</returns>
    Task<int> RevogarTodasAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default);
}
