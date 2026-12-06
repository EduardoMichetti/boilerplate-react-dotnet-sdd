namespace Platform.IntegrationTests.Support;

using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access.Operations;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Configuration;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.IntegrationTests.Fixtures;
using Platform.Modules;
using Platform.Operations;
using Platform.Tests.Common;
using Teste.ModuloSintetico;

/// <summary>
/// Provedor sintético de senha para testes de operações (sem console interativo).
/// </summary>
public sealed class ProvedorSenhaSintetico(string senha) : IProvedorSenha
{
    public Task<string> ObterSenhaComConfirmacaoAsync(CancellationToken tokenCancelamento = default) =>
        Task.FromResult(senha);
}

/// <summary>
/// Escopo de DI com serviços de infraestrutura e casos de uso de operações restritas (FR-033).
/// </summary>
public sealed class EscopoOperacoesTeste : IAsyncDisposable
{
    private readonly ServiceProvider _provedor;
    private readonly IServiceScope _escopo;

    private EscopoOperacoesTeste(ServiceProvider provedor, IServiceScope escopo)
    {
        _provedor = provedor;
        _escopo = escopo;
    }

    /// <summary>
    /// Provedor de serviços com escopo ativo.
    /// </summary>
    public IServiceProvider Servicos => _escopo.ServiceProvider;

    /// <summary>
    /// DbContext da instalação no escopo.
    /// </summary>
    public AcessoTenantDbContext Contexto => Servicos.GetRequiredService<AcessoTenantDbContext>();

    /// <summary>
    /// Cria o escopo para testes de operações restritas; <paramref name="substituirServicos"/> permite
    /// trocar um registro depois da composição real do host; <paramref name="estado"/> é o <c>EstadoTenant</c>
    /// configurado no host (L4: <c>Inativo</c> para os comandos de liberação após restauração).
    /// </summary>
    public static EscopoOperacoesTeste Criar(
        InstalacaoTestePostgres tenant,
        string stringConexao,
        string loginAutorizado,
        RelogioControlavel relogio,
        string senhaSintetica = "SenhaSegura123!",
        string? retencaoDiasBruto = "30",
        Guid? overrideIdTenant = null,
        Guid? overrideIdAmbiente = null,
        Action<IServiceCollection>? substituirServicos = null,
        bool comModuloSintetico = false,
        EstadoTenant estado = EstadoTenant.Ativo)
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddMemoryCache();
        servicos.AddSingleton<TimeProvider>(relogio);
        servicos.AddSingleton<IProvedorSenha>(new ProvedorSenhaSintetico(senhaSintetica));

        servicos.Configure<OpcoesInstalacaoTenant>(opcoes =>
        {
            opcoes.CodigoAplicacao = "app-teste";
            opcoes.IdTenant = overrideIdTenant ?? tenant.IdTenant;
            opcoes.IdAmbiente = overrideIdAmbiente ?? tenant.IdAmbiente;
            opcoes.NomeExibicaoTenant = "Tenant Teste";
            opcoes.EstadoTenant = estado;
            opcoes.StringsConexao = new StringsConexaoInstalacao
            {
                BancoApp = stringConexao,
            };
        });

        servicos.Configure<OpcoesOperacaoAcesso>(opcoes =>
        {
            opcoes.LoginAutorizado = loginAutorizado;
            opcoes.RetencaoSessoesDiasBruto = retencaoDiasBruto;
        });

        // Mesma composição do Program.cs do host: o autor vem do verificador, não da fixture.
        servicos.AdicionarServicosHostOperacoes();

        // SC-004 (T197): módulo sintético acrescentado à composição antes da validação (catálogo efetivo).
        if (comModuloSintetico)
        {
            servicos.AdicionarModulos([new ModuloSintetico()]);
        }

        // Substituição pontual (ex.: falha injetada) aplicada depois da composição real.
        substituirServicos?.Invoke(servicos);

        ServiceProvider provedor = servicos.BuildServiceProvider();
        IServiceScope escopo = provedor.CreateScope();
        return new EscopoOperacoesTeste(provedor, escopo);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _escopo.Dispose();
        await _provedor.DisposeAsync();
    }
}
