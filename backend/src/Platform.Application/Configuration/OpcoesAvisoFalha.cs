namespace Platform.Application.Configuration;

/// <summary>
/// Aviso de falha da limpeza agendada (G43, D51; operations §10.4). Definido só no container
/// <c>agendador</c>; sem as duas chaves, nenhum aviso é enviado.
/// </summary>
public sealed class OpcoesAvisoFalha
{
    /// <summary>
    /// Chave do token do bot do Telegram (segredo).
    /// </summary>
    public const string ChaveTokenBotTelegram = "AvisoFalha:TokenBotTelegram";

    /// <summary>
    /// Chave do identificador do chat que recebe o aviso.
    /// </summary>
    public const string ChaveIdChatTelegram = "AvisoFalha:IdChatTelegram";

    /// <summary>
    /// Token do bot do Telegram. Nunca vai para corpo, log ou stderr.
    /// </summary>
    public string? TokenBotTelegram { get; set; }

    /// <summary>
    /// Identificador do chat do Telegram.
    /// </summary>
    public string? IdChatTelegram { get; set; }

    /// <summary>
    /// Indica se as duas chaves estão definidas (não vazias nem só com espaços).
    /// </summary>
    public bool Configurado => !string.IsNullOrWhiteSpace(TokenBotTelegram) && !string.IsNullOrWhiteSpace(IdChatTelegram);
}
