namespace Platform.Operations;

using System.Globalization;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Configuration;

/// <summary>
/// Aviso de falha da limpeza agendada pelo Telegram (G43, D51; operations §10.4), com <see cref="HttpClient"/> e
/// sem pacote novo: <c>POST https://api.telegram.org/bot&lt;token&gt;/sendMessage</c> com <c>chat_id</c> e texto
/// fixo, tempo limite de 10 s. O token só aparece no endereço; nunca no corpo nem em stderr. Falha no envio →
/// <c>AVISO_NAO_ENVIADO</c> em stderr, sem detalhes da resposta ou da exceção (podem conter o endereço).
/// </summary>
public sealed class AvisoFalhaTelegram(
    HttpClient cliente,
    IOptions<OpcoesAvisoFalha> opcoes,
    TimeProvider relogio,
    TextWriter erro) : IAvisoFalhaAgendador
{
    /// <summary>
    /// Tempo limite do envio.
    /// </summary>
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Diagnóstico da inicialização: só para <c>sessao limpar</c> sem as duas chaves configuradas; cita apenas
    /// os nomes das chaves.
    /// </summary>
    /// <param name="opcoes">Opções do aviso.</param>
    /// <param name="tipo">Comando em execução.</param>
    /// <returns>O texto para stderr, ou <see langword="null"/> quando não há o que avisar.</returns>
    public static string? DiagnosticoInicializacao(OpcoesAvisoFalha opcoes, TipoComandoOperacao tipo)
    {
        ArgumentNullException.ThrowIfNull(opcoes);

        if (tipo != TipoComandoOperacao.SessaoLimpar || opcoes.Configurado)
        {
            return null;
        }

        return $"[AVISO_FALHA_NAO_CONFIGURADO] {OpcoesAvisoFalha.ChaveTokenBotTelegram} e {OpcoesAvisoFalha.ChaveIdChatTelegram} " +
            "não estão ambos definidos: falhas de sessao limpar não serão avisadas (esperado fora do container agendador).";
    }

    /// <inheritdoc />
    public async Task<bool> AvisarAsync(string codigo, Guid idTenant, Guid idOperacao, CancellationToken tokenCancelamento = default)
    {
        OpcoesAvisoFalha configuracao = opcoes.Value;
        if (!configuracao.Configurado)
        {
            return false;
        }

        using CancellationTokenSource tempoLimite = new(TempoLimite, relogio);
        using CancellationTokenSource ligado = CancellationTokenSource.CreateLinkedTokenSource(tempoLimite.Token, tokenCancelamento);

        Dictionary<string, string> corpo = new(StringComparer.Ordinal)
        {
            ["chat_id"] = configuracao.IdChatTelegram!.Trim(),
            ["text"] = string.Create(
                CultureInfo.InvariantCulture,
                $"Falha na limpeza agendada de sessões — tenant {idTenant}, código {codigo}, operação {idOperacao}"),
        };

        try
        {
            using HttpRequestMessage requisicao = new(
                HttpMethod.Post,
                new Uri($"https://api.telegram.org/bot{configuracao.TokenBotTelegram!.Trim()}/sendMessage"))
            {
                Content = JsonContent.Create(corpo),
            };

            using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, ligado.Token);
            if (resposta.IsSuccessStatusCode)
            {
                return true;
            }

            EscreverNaoEnviado(codigo, idOperacao, string.Create(CultureInfo.InvariantCulture, $"HTTP {(int)resposta.StatusCode}"));
            return false;
        }
        catch (OperationCanceledException) when (tempoLimite.IsCancellationRequested)
        {
            EscreverNaoEnviado(codigo, idOperacao, "tempo limite de 10 s");
            return false;
        }
        catch (Exception ex)
        {
            // Só o tipo: a mensagem pode conter o endereço com o token.
            EscreverNaoEnviado(codigo, idOperacao, ex.GetType().Name);
            return false;
        }
    }

    private void EscreverNaoEnviado(string codigo, Guid idOperacao, string motivo) =>
        erro.WriteLine($"[AVISO_NAO_ENVIADO] Aviso de falha ({codigo}, operação {idOperacao}) não enviado ao Telegram: {motivo}.");
}
