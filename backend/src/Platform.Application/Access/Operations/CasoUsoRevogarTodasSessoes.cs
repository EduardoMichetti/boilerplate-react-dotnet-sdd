namespace Platform.Application.Access.Operations;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;

/// <summary>
/// Caso de uso de <c>sessao revogar-todas</c> (D47, operations §10.3): com a instalação configurada como
/// <c>Inativo</c>, revoga toda sessão não revogada na mesma transação do registro <c>RevogarTodasSessoes</c>.
/// Conflito de versão durante a revogação desfaz tudo (<c>CONFLITO_CONCORRENTE</c>), sem repetição automática.
/// </summary>
public sealed class CasoUsoRevogarTodasSessoes(
    IVerificadorAutorizacaoOperador verificadorAutorizacao,
    IRevogacaoTodasSessoes revogacao,
    IRegistroOperacoesAcesso registroOperacoes,
    IOptions<OpcoesInstalacaoTenant> opcoesInstalacao,
    IContextoOperacao contextoOperacao,
    IClassificadorFalhaPersistencia classificadorFalha)
{
    private const TipoOperacaoAcesso Tipo = TipoOperacaoAcesso.RevogarTodasSessoes;

    /// <summary>
    /// Executa a revogação de todas as sessões da instalação.
    /// </summary>
    /// <param name="idTenant">Tenant alvo.</param>
    /// <param name="idAmbiente">Ambiente alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Resultado com <c>QuantidadeRevogada</c> no sucesso.</returns>
    public async Task<ResultadoOperacao> ExecutarAsync(Guid idTenant, Guid idAmbiente, CancellationToken tokenCancelamento = default)
    {
        Guid idOperacao = contextoOperacao.IdOperacao;
        DateTimeOffset agora = contextoOperacao.InstanteOperacao;

        ResultadoAutorizacaoOperador autorizacao = (await verificadorAutorizacao.VerificarAutorizacaoAsync(idTenant, idAmbiente, tokenCancelamento))
            .RestringirA(TipoOperacaoAcesso.RevogarTodasSessoes);
        if (!autorizacao.Autorizado)
        {
            return ResultadoOperacao.CriarNegado(
                idOperacao, idTenant, idAmbiente, null, autorizacao.LoginOperador, Tipo,
                autorizacao.CodigoNegacao ?? "AUTORIZACAO_NEGADA", agora,
                autorizacao.MensagemDiagnostico ?? "Operador não autorizado.");
        }

        string login = autorizacao.LoginOperador;
        if (opcoesInstalacao.Value.EstadoTenant is not EstadoTenant.Inativo)
        {
            await RegistrarSeparadoAsync(idOperacao, idTenant, idAmbiente, login, ResultadoOperacaoAcesso.Negado, CodigosLiberacao.InstalacaoAtiva, agora, tokenCancelamento);
            return ResultadoOperacao.CriarNegado(
                idOperacao, idTenant, idAmbiente, null, login, Tipo, CodigosLiberacao.InstalacaoAtiva, agora,
                CodigosLiberacao.MensagemInstalacaoAtiva);
        }

        await using ITransacaoOperacaoAcesso transacao = await registroOperacoes.IniciarTransacaoAsync(tokenCancelamento);
        try
        {
            int quantidade = await revogacao.RevogarTodasAsync(agora, tokenCancelamento);

            DadosRegistroOperacao dadosSucesso = new(
                idOperacao, idTenant, idAmbiente, null, login, Tipo, null, agora, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");
            await transacao.RegistrarSucessoEConfirmarAsync(dadosSucesso, tokenCancelamento);

            return ResultadoOperacao.CriarSucesso(idOperacao, idTenant, idAmbiente, null, login, Tipo, agora)
                with
            { QuantidadeRevogada = quantidade };
        }
        catch (Exception ex)
        {
            await transacao.DesfazerAsync(tokenCancelamento);
            FalhaOperacaoClassificada falha = FalhaOperacaoClassificada.De(ex, classificadorFalha);
            await RegistrarSeparadoAsync(idOperacao, idTenant, idAmbiente, login, ResultadoOperacaoAcesso.Falha, falha.Codigo, agora, tokenCancelamento);
            return ResultadoOperacao.CriarFalha(
                idOperacao, idTenant, idAmbiente, null, login, Tipo, falha.Codigo, agora, falha.MensagemDiagnostico);
        }
    }

    private async Task RegistrarSeparadoAsync(
        Guid idOperacao, Guid idTenant, Guid idAmbiente, string loginOperador,
        ResultadoOperacaoAcesso resultado, string codigo, DateTimeOffset registradaEm, CancellationToken tokenCancelamento)
    {
        try
        {
            DadosRegistroOperacao dados = new(
                idOperacao, idTenant, idAmbiente, null, loginOperador, Tipo, null, registradaEm, resultado, codigo);
            await registroOperacoes.RegistrarFalhaOuNegadoEmTransacaoSeparadaAsync(dados, tokenCancelamento);
        }
        catch
        {
            // Protegido por journal de processo caso o banco falhe
        }
    }
}
