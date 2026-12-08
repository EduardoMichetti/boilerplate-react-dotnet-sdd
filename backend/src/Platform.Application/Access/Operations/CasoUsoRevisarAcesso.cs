namespace Platform.Application.Access.Operations;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;

/// <summary>
/// Caso de uso de <c>acesso revisar</c> (D47, operations §10.3): com a instalação <c>Inativo</c> e nenhuma
/// sessão vigente não revogada, lista contas e permissões (ordenadas por email; <c>efetiva</c> pelo catálogo
/// efetivo) e grava o registro <c>RevisarAcesso</c>. Não altera contas, concessões nem sessões; a lista só
/// vai para o resultado (stdout), nunca para o registro no banco.
/// </summary>
public sealed class CasoUsoRevisarAcesso(
    IVerificadorAutorizacaoOperador verificadorAutorizacao,
    ILeituraRevisaoAcesso leitura,
    IRegistroOperacoesAcesso registroOperacoes,
    ICatalogoPermissoes catalogo,
    IOptions<OpcoesInstalacaoTenant> opcoesInstalacao,
    IContextoOperacao contextoOperacao,
    IClassificadorFalhaPersistencia classificadorFalha)
{
    private const TipoOperacaoAcesso Tipo = TipoOperacaoAcesso.RevisarAcesso;

    /// <summary>
    /// Executa a revisão de acesso.
    /// </summary>
    /// <param name="idTenant">Tenant alvo.</param>
    /// <param name="idAmbiente">Ambiente alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Resultado com <c>Contas</c> no sucesso.</returns>
    public async Task<ResultadoOperacao> ExecutarAsync(Guid idTenant, Guid idAmbiente, CancellationToken tokenCancelamento = default)
    {
        Guid idOperacao = contextoOperacao.IdOperacao;
        DateTimeOffset agora = contextoOperacao.InstanteOperacao;

        ResultadoAutorizacaoOperador autorizacao = (await verificadorAutorizacao.VerificarAutorizacaoAsync(idTenant, idAmbiente, tokenCancelamento))
            .RestringirA(TipoOperacaoAcesso.RevisarAcesso);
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
            return await NegarAsync(
                idOperacao, idTenant, idAmbiente, login, CodigosLiberacao.InstalacaoAtiva, CodigosLiberacao.MensagemInstalacaoAtiva, agora, tokenCancelamento);
        }

        await using ITransacaoOperacaoAcesso transacao = await registroOperacoes.IniciarTransacaoAsync(tokenCancelamento);
        try
        {
            if (await leitura.ExisteSessaoVigenteNaoRevogadaAsync(agora, tokenCancelamento))
            {
                await transacao.DesfazerAsync(tokenCancelamento);
                return await NegarAsync(
                    idOperacao, idTenant, idAmbiente, login, CodigosLiberacao.SessoesNaoRevogadas, CodigosLiberacao.MensagemSessoesNaoRevogadas, agora, tokenCancelamento);
            }

            IReadOnlyList<ContaConcessoes> contas = await leitura.ListarContasAsync(tokenCancelamento);
            List<ContaRevisada> revisadas = [.. contas.OrderBy(c => c.Email, StringComparer.Ordinal).Select(Revisar)];

            DadosRegistroOperacao dadosSucesso = new(
                idOperacao, idTenant, idAmbiente, null, login, Tipo, null, agora, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");
            await transacao.RegistrarSucessoEConfirmarAsync(dadosSucesso, tokenCancelamento);

            return ResultadoOperacao.CriarSucesso(idOperacao, idTenant, idAmbiente, null, login, Tipo, agora)
                with
            { Contas = revisadas };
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

    private ContaRevisada Revisar(ContaConcessoes conta) =>
        new(
            conta.IdUsuario,
            conta.Email,
            conta.NomeExibicao,
            conta.Ativa,
            conta.BloqueadaAte,
            [.. conta.CodigosConcedidos
                .Order(StringComparer.Ordinal)
                .Select(codigo => new PermissaoRevisada(codigo, catalogo.Contem(codigo)))]);

    private async Task<ResultadoOperacao> NegarAsync(
        Guid idOperacao, Guid idTenant, Guid idAmbiente, string loginOperador,
        string codigo, string mensagem, DateTimeOffset agora, CancellationToken tokenCancelamento)
    {
        await RegistrarSeparadoAsync(idOperacao, idTenant, idAmbiente, loginOperador, ResultadoOperacaoAcesso.Negado, codigo, agora, tokenCancelamento);
        return ResultadoOperacao.CriarNegado(idOperacao, idTenant, idAmbiente, null, loginOperador, Tipo, codigo, agora, mensagem);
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
