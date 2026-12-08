namespace Platform.Application.Access.Operations.Ports;

using Platform.Domain.Access;

/// <summary>
/// Resultado da verificação de autorização do executor contra o banco PostgreSQL.
/// </summary>
/// <param name="Autorizado">Indica se o executor está autorizado.</param>
/// <param name="LoginOperador">Login individual verificado.</param>
/// <param name="CodigoNegacao">Código de negação quando não autorizado (ex.: AUTORIZACAO_NEGADA, ALVO_DIVERGENTE, PAPEL_AMBIGUO).</param>
/// <param name="MensagemDiagnostico">Mensagem segura de diagnóstico para stderr.</param>
/// <param name="Papel">
/// Papel do executor, pelo grupo PostgreSQL do login (operations §10.4); nulo quando a negação veio antes de
/// conhecê-lo.
/// </param>
public sealed record ResultadoAutorizacaoOperador(
    bool Autorizado,
    string LoginOperador,
    string? CodigoNegacao = null,
    string? MensagemDiagnostico = null,
    PapelExecutorOperacao? Papel = null)
{
    /// <summary>
    /// Autorizado com sucesso, no papel determinado pelo grupo do login.
    /// </summary>
    public static ResultadoAutorizacaoOperador Sucesso(string loginOperador, PapelExecutorOperacao papel = PapelExecutorOperacao.Operador) =>
        new(true, loginOperador, Papel: papel);

    /// <summary>
    /// Negado por divergência de alvo ou autorização.
    /// </summary>
    public static ResultadoAutorizacaoOperador Negado(string loginOperador, string codigoNegacao, string mensagemDiagnostico) =>
        new(false, loginOperador, codigoNegacao, mensagemDiagnostico);

    /// <summary>
    /// Restringe a autorização à operação pretendida (operations §10.4): o papel <c>Agendador</c> só executa
    /// <c>sessao limpar</c>; nas demais, a autorização vira <c>negado AUTORIZACAO_NEGADA</c>, que o caso de uso
    /// devolve sem gravar (o CHECK do papel não admite <c>Agendador</c> fora da limpeza). Negação existente é
    /// mantida.
    /// </summary>
    /// <param name="tipo">Operação pretendida.</param>
    /// <returns>Esta autorização, ou a negação pelo papel.</returns>
    public ResultadoAutorizacaoOperador RestringirA(TipoOperacaoAcesso tipo)
    {
        if (!Autorizado || (Papel is { } papel && papel.PodeExecutar(tipo)))
        {
            return this;
        }

        return new(
            false,
            LoginOperador,
            "AUTORIZACAO_NEGADA",
            $"O papel '{Papel}' do login '{LoginOperador}' não executa a operação {tipo}.",
            Papel);
    }
}

/// <summary>
/// Porta para verificar se a conexão corrente do executor no PostgreSQL é válida e autorizada
/// (<c>session_user = current_user</c>, login configurado, membro de exatamente um dos grupos operador ou
/// agendador, preflight de marcador e migrations).
/// </summary>
public interface IVerificadorAutorizacaoOperador
{
    /// <summary>
    /// Verifica a autorização do executor no banco e o preflight do tenant/ambiente alvo.
    /// </summary>
    /// <param name="idTenant">UUID do tenant alvo.</param>
    /// <param name="idAmbiente">UUID do ambiente alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>O resultado da verificação, com o papel quando autorizado.</returns>
    Task<ResultadoAutorizacaoOperador> VerificarAutorizacaoAsync(
        Guid idTenant,
        Guid idAmbiente,
        CancellationToken tokenCancelamento = default);
}
