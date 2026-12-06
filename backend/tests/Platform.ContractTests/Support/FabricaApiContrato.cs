namespace Platform.ContractTests.Support;

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Platform.Application.Configuration;
using Platform.Application.Tenancy;
using Platform.Domain.Tenancy;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// Host da API para os testes de contrato em Production (T119): certificado de teste gerado na
/// execução, diretório temporário de key ring por instância, opções de instalação e verificador
/// do marcador substituíveis, sem banco real.
/// </summary>
public sealed class FabricaApiContrato : WebApplicationFactory<Program>
{
    /// <summary>Ambiente padrão do contrato.</summary>
    public static readonly Guid IdAmbientePadrao = Guid.Parse("11111111-1111-4111-8111-111111111111");

    /// <summary>Tenant padrão do contrato.</summary>
    public static readonly Guid IdTenantPadrao = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");

    /// <summary>Época padrão do marcador.</summary>
    public static readonly Guid EpocaAcessoPadrao = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private readonly CertificadoTeste _certificado = new();
    private readonly string _diretorioChaves = Directory.CreateTempSubdirectory("bps-chaves-contrato-").FullName;
    private readonly OpcoesInstalacaoTenant _opcoes;
    private readonly IVerificadorIdentidadeBancoTenant _verificador;
    private readonly string _ambiente;
    private readonly BuildInterfaceSintetico? _buildProprio;
    private readonly string _diretorioWebRoot;
    private readonly IReadOnlyDictionary<string, string?> _configuracao;

    /// <summary>
    /// Cria a fábrica.
    /// </summary>
    /// <param name="opcoes">Opções da instalação; nulo usa as válidas e ativas.</param>
    /// <param name="verificador">Verificador do marcador; nulo usa um marcador pronto e coincidente.</param>
    /// <param name="ambiente">Ambiente do host (Production por padrão).</param>
    /// <param name="build">Build da interface usado como web root; nulo cria um build sintético completo.</param>
    /// <param name="semBuild">Usa um web root vazio (sem interface), ignorando <paramref name="build"/>.</param>
    /// <param name="configuracao">Chaves de configuração extras (ex.: <c>Publicacao:NaoIndexar</c>), aplicadas por <c>UseSetting</c>.</param>
    public FabricaApiContrato(
        OpcoesInstalacaoTenant? opcoes = null,
        IVerificadorIdentidadeBancoTenant? verificador = null,
        string ambiente = "Production",
        BuildInterfaceSintetico? build = null,
        bool semBuild = false,
        IReadOnlyDictionary<string, string?>? configuracao = null)
    {
        _configuracao = configuracao ?? new Dictionary<string, string?>();
        _opcoes = opcoes ?? CriarOpcoesValidas();
        _verificador = verificador ?? new VerificadorIdentidadeBancoFake(() => Task.FromResult(MarcadorPronto()));
        _ambiente = ambiente;
        if (semBuild)
        {
            _buildProprio = new BuildInterfaceSintetico(comIndex: false, comIdBuild: false);
            _diretorioWebRoot = _buildProprio.Diretorio;
        }
        else
        {
            _buildProprio = build is null ? new BuildInterfaceSintetico() : null;
            _diretorioWebRoot = (build ?? _buildProprio!).Diretorio;
        }
    }

    /// <summary>
    /// Opções válidas da instalação de contrato.
    /// </summary>
    /// <param name="estado">Estado configurado.</param>
    /// <returns>Opções.</returns>
    public static OpcoesInstalacaoTenant CriarOpcoesValidas(EstadoTenant estado = EstadoTenant.Ativo) => new()
    {
        CodigoAplicacao = "boilerplate-react-dotnet-sdd",
        IdAmbiente = IdAmbientePadrao,
        IdTenant = IdTenantPadrao,
        NomeExibicaoTenant = "Cliente de Teste",
        EstadoTenant = estado,
        StringsConexao = new StringsConexaoInstalacao { BancoApp = "Host=localhost;Database=banco_teste;Username=runtime_teste" },
    };

    /// <summary>
    /// Marcador coincidente com cadeia de migrations completa.
    /// </summary>
    /// <returns>Snapshot.</returns>
    public static IdentidadeBancoTenantSnapshot MarcadorPronto() =>
        new(IdTenantPadrao, IdAmbientePadrao, EpocaAcessoPadrao, PossuiVersaoMigracaoEsperada: true);

    /// <summary>
    /// Cliente HTTPS (cookies Secure em Production).
    /// </summary>
    /// <returns>Cliente.</returns>
    public HttpClient CriarCliente() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    /// <summary>Mensagens e exceções registradas pelo host (todas as categorias).</summary>
    public ConcurrentQueue<string> Logs { get; } = new();

    /// <summary>
    /// Exige que a API não inicialize e devolve o diagnóstico: a exceção recebida mais os logs
    /// capturados (G30: a causa pode chegar só pelo log quando o host já foi descartado).
    /// </summary>
    /// <returns>Texto da exceção seguido dos logs.</returns>
    public string ExigirFalhaInicializacao()
    {
        Exception erro = Assert.ThrowsAny<Exception>(() => CreateClient());
        return erro + Environment.NewLine + string.Join(Environment.NewLine, Logs);
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment(_ambiente);
        builder.UseSetting(WebHostDefaults.WebRootKey, _diretorioWebRoot);
        builder.UseSetting("ProtecaoDados:DiretorioChaves", _diretorioChaves);
        builder.UseSetting("ProtecaoDados:ArquivoCertificado", _certificado.ArquivoCertificado);
        builder.UseSetting("ProtecaoDados:ArquivoSenhaCertificado", _certificado.ArquivoSenha);
        builder.UseSetting("Sessao:InatividadeMinutos", "30");
        builder.UseSetting("Sessao:TetoAbsolutoMinutos", "600");
        foreach ((string chave, string? valor) in _configuracao)
        {
            builder.UseSetting(chave, valor);
        }

        builder.ConfigureLogging(registro => registro.AddProvider(new ProvedorLogsContrato(Logs)));
        builder.ConfigureTestServices(servicos =>
        {
            servicos.RemoveAll<IOptions<OpcoesInstalacaoTenant>>();
            servicos.AddSingleton(Options.Create(_opcoes));
            servicos.RemoveAll<IVerificadorIdentidadeBancoTenant>();
            servicos.AddScoped(_ => _verificador);
        });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _certificado.Dispose();
            _buildProprio?.Dispose();
            try
            {
                Directory.Delete(_diretorioChaves, recursive: true);
            }
            catch (IOException)
            {
                // Diretório temporário: limpeza best effort.
            }
        }
    }
}

/// <summary>
/// Verificador do marcador controlado pelo teste.
/// </summary>
/// <param name="acaoLeitura">Leitura simulada.</param>
public sealed class VerificadorIdentidadeBancoFake(Func<Task<IdentidadeBancoTenantSnapshot>> acaoLeitura) : IVerificadorIdentidadeBancoTenant
{
    private int _leituras;

    /// <summary>Quantidade de leituras do marcador.</summary>
    public int Leituras => Volatile.Read(ref _leituras);

    /// <inheritdoc />
    public Task<IdentidadeBancoTenantSnapshot> LerAsync(CancellationToken tokenCancelamento = default)
    {
        Interlocked.Increment(ref _leituras);
        return acaoLeitura();
    }
}

/// <summary>
/// Provedor de log que guarda mensagem e exceção de cada entrada (diagnóstico de inicialização).
/// </summary>
/// <param name="destino">Fila de destino.</param>
public sealed class ProvedorLogsContrato(ConcurrentQueue<string> destino) : ILoggerProvider
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new Registrador(categoryName, destino);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class Registrador(string categoria, ConcurrentQueue<string> destino) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            destino.Enqueue($"{categoria}|{logLevel}|{formatter(state, exception)}|{exception}");
    }
}
