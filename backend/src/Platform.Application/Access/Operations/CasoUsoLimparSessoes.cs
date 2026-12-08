namespace Platform.Application.Access.Operations;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso para limpeza em lote de sessões encerradas além da retenção configurada (FR-033: <c>sessao limpar</c>).
/// A retenção conta da expiração efetiva (inatividade ou teto, o que ocorrer primeiro) ou da revogação (L2.1, D31);
/// o corte é <c>InstanteOperacao − RetencaoSessoesDias</c>, e cada execução gera um único registro de operação.
/// Resultado diferente de <c>sucesso</c> fora do papel <c>Operador</c> — inclusive antes de conhecer o papel
/// (retenção inválida, conexão, autenticação) ou por exceção — aciona o aviso de falha (G43, D51; operations §10.4).
/// </summary>
public sealed class CasoUsoLimparSessoes(
    IVerificadorAutorizacaoOperador verificadorAutorizacao,
    IRepositorioLimpezaSessoes repositorioLimpeza,
    IRegistroOperacoesAcesso registroOperacoes,
    IOptions<OpcoesOperacaoAcesso> opcoesOperacao,
    IContextoOperacao contextoOperacao,
    IAvisoFalhaAgendador avisoFalha)
{
    /// <summary>
    /// Código avisado quando a limpeza termina por exceção (o host a reporta como <c>FALHA_OPERACAO</c>).
    /// </summary>
    public const string CodigoFalhaOperacao = "FALHA_OPERACAO";

    /// <summary>
    /// Executa a limpeza de sessões expiradas (por inatividade ou teto) ou revogadas antes do corte.
    /// </summary>
    public async Task<ResultadoOperacao> ExecutarAsync(
        Guid idTenant,
        Guid idAmbiente,
        CancellationToken tokenCancelamento = default)
    {
        ResultadoOperacao resultado;
        try
        {
            resultado = await ExecutarSemAvisoAsync(idTenant, idAmbiente, tokenCancelamento);
        }
        catch (Exception)
        {
            await AvisarAsync(CodigoFalhaOperacao, idTenant);
            throw;
        }

        if (!resultado.Sucesso && resultado.PapelExecutor is not PapelExecutorOperacao.Operador)
        {
            await AvisarAsync(resultado.Codigo, idTenant);
        }

        return resultado;
    }

    private async Task<ResultadoOperacao> ExecutarSemAvisoAsync(
        Guid idTenant,
        Guid idAmbiente,
        CancellationToken tokenCancelamento)
    {
        Guid idOperacao = contextoOperacao.IdOperacao;
        DateTimeOffset agora = contextoOperacao.InstanteOperacao;

        OpcoesOperacaoAcesso config = opcoesOperacao.Value;
        if (!config.RetencaoValida)
        {
            return ResultadoOperacao.CriarFalha(
                idOperacao, idTenant, idAmbiente, null, string.Empty,
                TipoOperacaoAcesso.LimparSessoes, "RETENCAO_INVALIDA", agora,
                "A retenção configurada é inválida (deve ser um número inteiro entre 1 e 365 dias).");
        }

        int retencaoDias = config.RetencaoSessoesDias;
        DateTimeOffset instanteCorte = agora.AddDays(-retencaoDias);

        var autorizacao = (await verificadorAutorizacao.VerificarAutorizacaoAsync(idTenant, idAmbiente, tokenCancelamento))
            .RestringirA(TipoOperacaoAcesso.LimparSessoes);
        if (!autorizacao.Autorizado)
        {
            return ResultadoOperacao.CriarNegado(
                idOperacao, idTenant, idAmbiente, null, autorizacao.LoginOperador,
                TipoOperacaoAcesso.LimparSessoes, autorizacao.CodigoNegacao ?? "AUTORIZACAO_NEGADA",
                agora, autorizacao.MensagemDiagnostico ?? "Operador não autorizado.");
        }

        PapelExecutorOperacao papel = autorizacao.Papel
            ?? throw new InvalidOperationException("Autorização concedida sem o papel do executor.");

        await using var transacao = await registroOperacoes.IniciarTransacaoAsync(tokenCancelamento);
        try
        {
            int quantidadeRemovida = await repositorioLimpeza.LimparSessoesEncerradasAsync(instanteCorte, tokenCancelamento);

            DadosRegistroOperacao dadosSucesso = new(
                idOperacao, idTenant, idAmbiente, null, autorizacao.LoginOperador,
                TipoOperacaoAcesso.LimparSessoes, null, agora, ResultadoOperacaoAcesso.Sucesso, "SUCESSO",
                retencaoDias, instanteCorte, quantidadeRemovida, papel);

            await transacao.RegistrarSucessoEConfirmarAsync(dadosSucesso, tokenCancelamento);
            return ResultadoOperacao.CriarSucesso(
                idOperacao, idTenant, idAmbiente, null, autorizacao.LoginOperador,
                TipoOperacaoAcesso.LimparSessoes, agora, retencaoDias, instanteCorte, quantidadeRemovida)
                with
            { PapelExecutor = papel };
        }
        catch (Exception ex)
        {
            await transacao.DesfazerAsync(tokenCancelamento);
            await RegistrarFalhaAsync(idOperacao, idTenant, idAmbiente, autorizacao.LoginOperador, papel, "FALHA_LIMPEZA", agora, retencaoDias, instanteCorte, tokenCancelamento);
            return ResultadoOperacao.CriarFalha(
                idOperacao, idTenant, idAmbiente, null, autorizacao.LoginOperador,
                TipoOperacaoAcesso.LimparSessoes, "FALHA_LIMPEZA", agora, ex.Message,
                retencaoDias, instanteCorte, 0)
                with
            { PapelExecutor = papel };
        }
    }

    private async Task RegistrarFalhaAsync(
        Guid idOperacao, Guid idTenant, Guid idAmbiente, string loginOperador, PapelExecutorOperacao papel,
        string codigo, DateTimeOffset registradaEm, int retencaoDias, DateTimeOffset instanteCorte, CancellationToken tokenCancelamento)
    {
        try
        {
            DadosRegistroOperacao dadosFalha = new(
                idOperacao, idTenant, idAmbiente, null, loginOperador, TipoOperacaoAcesso.LimparSessoes,
                null, registradaEm, ResultadoOperacaoAcesso.Falha, codigo,
                retencaoDias, instanteCorte, 0, papel);
            await registroOperacoes.RegistrarFalhaOuNegadoEmTransacaoSeparadaAsync(dadosFalha, tokenCancelamento);
        }
        catch
        {
            // Protegido por journal de processo caso o banco falhe
        }
    }

    /// <summary>
    /// O aviso nunca muda o resultado: a porta já escreve <c>AVISO_NAO_ENVIADO</c> quando o envio falha, e
    /// exceção dela é ignorada aqui. Sem o token do chamador, para que o cancelamento da operação não impeça o
    /// aviso (a porta tem tempo limite próprio).
    /// </summary>
    private async Task AvisarAsync(string codigo, Guid idTenant)
    {
        try
        {
            _ = await avisoFalha.AvisarAsync(codigo, idTenant, contextoOperacao.IdOperacao, CancellationToken.None);
        }
        catch (Exception)
        {
            // O código de saída continua não zero; o aviso é só uma tentativa.
        }
    }
}
