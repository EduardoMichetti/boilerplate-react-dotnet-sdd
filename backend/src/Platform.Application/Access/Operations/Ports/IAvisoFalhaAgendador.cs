namespace Platform.Application.Access.Operations.Ports;

/// <summary>
/// Aviso de falha da limpeza agendada de sessões (G43, D51; operations §10.4): mensagem fixa com o código, o
/// tenant e a operação, sem segredo, email, nome ou mensagem de exceção.
/// </summary>
public interface IAvisoFalhaAgendador
{
    /// <summary>
    /// Envia o aviso, se configurado. Falha no envio não muda o resultado da operação.
    /// </summary>
    /// <param name="codigo">Código estável do resultado (ex.: <c>FALHA_LIMPEZA</c>).</param>
    /// <param name="idTenant">Tenant alvo.</param>
    /// <param name="idOperacao">Correlação da operação.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns><see langword="true"/> quando o aviso foi aceito pelo destino.</returns>
    Task<bool> AvisarAsync(string codigo, Guid idTenant, Guid idOperacao, CancellationToken tokenCancelamento = default);
}
