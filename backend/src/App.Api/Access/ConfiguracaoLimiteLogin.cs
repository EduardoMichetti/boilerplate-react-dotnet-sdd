namespace App.Api.Access;

using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using App.Api.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using IPNetwork = System.Net.IPNetwork;

/// <summary>
/// Proxies confiáveis lidos de <c>CabecalhosEncaminhados:ProxiesConfiaveis</c>: endereços IP
/// (<c>KnownProxies</c>) e redes CIDR (<c>KnownIPNetworks</c>, D45). Vazio = não processar <c>X-Forwarded-*</c>.
/// </summary>
/// <param name="Enderecos">Endereços IP individuais.</param>
/// <param name="Redes">Redes em notação CIDR.</param>
public sealed record ProxiesConfiaveis(IReadOnlyList<IPAddress> Enderecos, IReadOnlyList<IPNetwork> Redes)
{
    /// <summary>Nenhum endereço nem rede configurados.</summary>
    public bool Vazio => Enderecos.Count == 0 && Redes.Count == 0;
}

/// <summary>
/// Parâmetros do limiter de login. Em produção são fixos (5 por minuto, janela fixa, fila zero);
/// não vêm de configuração. Somente a fábrica de testes substitui a instância (G11).
/// </summary>
public sealed class OpcoesLimiteLogin
{
    /// <summary>Requisições permitidas por janela e partição.</summary>
    public int Limite { get; init; } = 5;

    /// <summary>Duração da janela fixa.</summary>
    public TimeSpan Janela { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Limiter nativo do login particionado pelo IP efetivo e forwarded headers condicionais (G7, G11).
/// </summary>
public static class ConfiguracaoLimiteLogin
{
    /// <summary>Política aplicada somente a <c>POST /api/v1/sessions</c>.</summary>
    public const string PoliticaLogin = "LimiteLogin";

    /// <summary>Chave de configuração dos proxies confiáveis.</summary>
    public const string ChaveProxiesConfiaveis = "CabecalhosEncaminhados:ProxiesConfiaveis";

    /// <summary>
    /// Partição única e fixa para requisições sem <c>RemoteIpAddress</c> (nunca isenção).
    /// </summary>
    public const string ParticaoSemIp = "sem-ip";

    /// <summary>
    /// Registra o limiter de login: janela fixa, fila zero, 429 <c>RATE_LIMITED</c> com <c>Retry-After</c>.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarLimiteLogin(this IServiceCollection servicos)
    {
        servicos.AddSingleton<OpcoesLimiteLogin>();
        servicos.AddRateLimiter(opcoes =>
        {
            opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opcoes.OnRejected = (contexto, _) =>
            {
                int segundos = contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan espera)
                    ? Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds))
                    : (int)contexto.HttpContext.RequestServices.GetRequiredService<OpcoesLimiteLogin>().Janela.TotalSeconds;
                return new ValueTask(ConfiguracaoProblemDetails.EscreverAsync(
                    contexto.HttpContext, ConfiguracaoProblemDetails.LimiteExcedido(), segundos));
            };
            opcoes.AddPolicy(PoliticaLogin, contexto =>
            {
                OpcoesLimiteLogin limite = contexto.RequestServices.GetRequiredService<OpcoesLimiteLogin>();
                string particao = contexto.Connection.RemoteIpAddress?.ToString() ?? ParticaoSemIp;
                return RateLimitPartition.GetFixedWindowLimiter(particao, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limite.Limite,
                    Window = limite.Janela,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    AutoReplenishment = true,
                });
            });
        });

        return servicos;
    }

    /// <summary>
    /// Lê os proxies confiáveis: cada item é um endereço IP ou uma rede CIDR (D45, por exemplo a rede do
    /// proxy do Dokploy em <c>REDE_PROXY_CIDR</c>); vazio ou ausente (padrão L2) significa não processar
    /// <c>X-Forwarded-*</c>.
    /// </summary>
    /// <param name="configuracao">Configuração.</param>
    /// <returns>Endereços e redes confiáveis.</returns>
    /// <exception cref="InvalidOperationException">Item que não é IP nem CIDR válido (a mensagem cita só a chave).</exception>
    public static ProxiesConfiaveis LerProxiesConfiaveis(IConfiguration configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        IConfigurationSection secao = configuracao.GetSection(ChaveProxiesConfiaveis);
        IEnumerable<string> valores = secao.GetChildren().Any()
            ? secao.GetChildren().Select(c => c.Value ?? string.Empty)
            : (secao.Value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        List<IPAddress> enderecos = [];
        List<IPNetwork> redes = [];
        foreach (string valor in valores.Where(v => v.Length > 0))
        {
            if (valor.Contains('/', StringComparison.Ordinal))
            {
                redes.Add(IPNetwork.TryParse(valor, out IPNetwork rede) ? rede : throw ItemInvalido());
            }
            else
            {
                enderecos.Add(IPAddress.TryParse(valor, out IPAddress? endereco) ? endereco : throw ItemInvalido());
            }
        }

        return new ProxiesConfiaveis(enderecos, redes);

        static InvalidOperationException ItemInvalido() =>
            new(string.Create(CultureInfo.InvariantCulture, $"{ChaveProxiesConfiaveis} contém endereço ou rede CIDR inválidos."));
    }

    /// <summary>
    /// Registra forwarded headers somente quando há proxies confiáveis configurados.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <param name="proxies">Proxies confiáveis.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarCabecalhosEncaminhados(this IServiceCollection servicos, ProxiesConfiaveis proxies)
    {
        ArgumentNullException.ThrowIfNull(proxies);
        if (proxies.Vazio)
        {
            return servicos;
        }

        servicos.Configure<ForwardedHeadersOptions>(opcoes =>
        {
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            opcoes.KnownProxies.Clear();
            opcoes.KnownIPNetworks.Clear();
            foreach (IPAddress proxy in proxies.Enderecos)
            {
                opcoes.KnownProxies.Add(proxy);
            }

            foreach (IPNetwork rede in proxies.Redes)
            {
                opcoes.KnownIPNetworks.Add(rede);
            }
        });
        return servicos;
    }
}
