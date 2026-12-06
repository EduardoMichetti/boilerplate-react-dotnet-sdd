namespace App.Api.Diagnostics;

using Microsoft.Extensions.Options;
using Platform.Application.Configuration;

/// <summary>
/// Opções de publicação da API (D41, D44, data-model §10.1) e o log de inicialização
/// <c>EventId(1003, "AplicacaoIniciada")</c> (operations §10.2): versão da imagem e ambiente, uma vez,
/// sem conexão, segredo nem identidade do tenant.
/// </summary>
public static partial class ConfiguracaoPublicacao
{
    /// <summary>
    /// Registra <see cref="OpcoesPublicacao"/> com leitura estrita e validação na inicialização.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarOpcoesPublicacao(this IServiceCollection servicos)
    {
        servicos.AddSingleton<IValidateOptions<OpcoesPublicacao>, ValidadorOpcoesPublicacao>();
        servicos.AddOptions<OpcoesPublicacao>()
            .Configure<IConfiguration>((opcoes, config) =>
            {
                opcoes.NaoIndexarBruto = config[OpcoesPublicacao.ChaveNaoIndexar];
                opcoes.VersaoImagemBruta = config[OpcoesPublicacao.ChaveVersaoImagem];
            })
            .ValidateOnStart();
        return servicos;
    }

    /// <summary>
    /// Registra <c>AplicacaoIniciada</c> quando o host termina de iniciar (depois da validação das opções).
    /// </summary>
    /// <param name="aplicacao">Aplicação construída.</param>
    public static void RegistrarAplicacaoIniciadaAoIniciar(this WebApplication aplicacao)
    {
        ArgumentNullException.ThrowIfNull(aplicacao);
        aplicacao.Lifetime.ApplicationStarted.Register(() =>
        {
            string versao = aplicacao.Services.GetRequiredService<IOptions<OpcoesPublicacao>>().Value.VersaoImagem;
            ILogger registrador = aplicacao.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ConfiguracaoPublicacao).FullName!);
            RegistrarAplicacaoIniciada(registrador, versao, aplicacao.Environment.EnvironmentName);
        });
    }

    [LoggerMessage(EventId = 1003, EventName = "AplicacaoIniciada", Level = LogLevel.Information,
        Message = "Aplicação iniciada. VersaoImagem: {VersaoImagem}; Ambiente: {Ambiente}")]
    private static partial void RegistrarAplicacaoIniciada(ILogger registrador, string versaoImagem, string ambiente);
}
