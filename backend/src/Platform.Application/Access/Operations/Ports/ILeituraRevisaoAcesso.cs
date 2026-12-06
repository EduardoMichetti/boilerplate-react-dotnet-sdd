namespace Platform.Application.Access.Operations.Ports;

/// <summary>
/// Conta e códigos concedidos lidos para <c>acesso revisar</c>, sem interpretação do catálogo.
/// </summary>
/// <param name="IdUsuario">Id da conta.</param>
/// <param name="Email">Email da conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Ativa">Conta ativa.</param>
/// <param name="BloqueadaAte">Fim do bloqueio por tentativas, quando houver.</param>
/// <param name="CodigosConcedidos">Códigos de permissão concedidos (efetivos ou inertes).</param>
public sealed record ContaConcessoes(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    bool Ativa,
    DateTimeOffset? BloqueadaAte,
    IReadOnlyList<string> CodigosConcedidos);

/// <summary>
/// Porta de leitura para <c>acesso revisar</c> (D47, operations §10.3): pré-condição de sessões e lista de
/// contas com concessões. Não altera nada.
/// </summary>
public interface ILeituraRevisaoAcesso
{
    /// <summary>
    /// Indica se existe sessão com <c>RevogadaEm</c> nulo e expiração efetiva futura em relação ao instante.
    /// </summary>
    /// <param name="instante">Instante da operação.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns><c>true</c> quando há sessão vigente não revogada.</returns>
    Task<bool> ExisteSessaoVigenteNaoRevogadaAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Lista as contas da instalação com os códigos concedidos.
    /// </summary>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Contas, em qualquer ordem.</returns>
    Task<IReadOnlyList<ContaConcessoes>> ListarContasAsync(CancellationToken tokenCancelamento = default);
}
