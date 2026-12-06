namespace Platform.Application.Configuration;

/// <summary>
/// Linha <c>EventId 1003 AplicacaoIniciada</c> dos processos sem pipeline de log (operations §10.2):
/// <c>Platform.Operations</c> e a factory de design das migrations escrevem em stderr, uma vez ao iniciar,
/// só a versão da imagem e o ambiente — sem conexão, segredo, <c>IdTenant</c> nem endereço.
/// </summary>
public static class RegistroAplicacaoIniciada
{
    /// <summary>
    /// Id do evento (o mesmo do log da API).
    /// </summary>
    public const int IdEvento = 1003;

    /// <summary>
    /// Nome do evento.
    /// </summary>
    public const string NomeEvento = "AplicacaoIniciada";

    /// <summary>
    /// Ambiente quando nenhuma variável o define (o padrão do host .NET).
    /// </summary>
    public const string AmbientePadrao = "Production";

    /// <summary>
    /// Nome do ambiente do processo: <c>DOTNET_ENVIRONMENT</c>, depois <c>ASPNETCORE_ENVIRONMENT</c>,
    /// senão <see cref="AmbientePadrao"/>.
    /// </summary>
    /// <param name="lerVariavel">Leitor de variável de ambiente.</param>
    /// <returns>Nome do ambiente.</returns>
    public static string AmbienteDoProcesso(Func<string, string?> lerVariavel)
    {
        ArgumentNullException.ThrowIfNull(lerVariavel);
        string? dotnet = lerVariavel("DOTNET_ENVIRONMENT");
        if (!string.IsNullOrEmpty(dotnet))
        {
            return dotnet;
        }

        string? aspnet = lerVariavel("ASPNETCORE_ENVIRONMENT");
        return string.IsNullOrEmpty(aspnet) ? AmbientePadrao : aspnet;
    }

    /// <summary>
    /// Formata a linha com a versão lida de forma estrita (<see cref="OpcoesPublicacao.VersaoImagem"/>).
    /// </summary>
    /// <param name="versaoImagemBruta">Texto bruto de <c>Publicacao:VersaoImagem</c>.</param>
    /// <param name="ambiente">Nome do ambiente.</param>
    /// <returns>Linha para stderr.</returns>
    /// <exception cref="InvalidOperationException">Versão fora do formato (a mensagem cita só a chave).</exception>
    public static string Formatar(string? versaoImagemBruta, string ambiente)
    {
        string versao = new OpcoesPublicacao { VersaoImagemBruta = versaoImagemBruta }.VersaoImagem;
        return $"[{NomeEvento}] EventId={IdEvento}; VersaoImagem={versao}; Ambiente={ambiente}";
    }
}
