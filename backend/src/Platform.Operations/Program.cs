using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Tenancy;
using Platform.Infrastructure;
using Platform.Operations;

// 1. Interpretação dos comandos e argumentos
RequisicaoComando comando;
try
{
    comando = InterpretadorComandos.Interpretar(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[ARGUMENTO_INVALIDO] {ex.Message}");
    return 1;
}

// 2. Construção da configuração e serviços DI (sem servidor HTTP)
Dictionary<string, string?> variaveisAmbiente = new(StringComparer.OrdinalIgnoreCase);
foreach (System.Collections.DictionaryEntry entrada in Environment.GetEnvironmentVariables())
{
    if (entrada.Key is string chave && entrada.Value is string valor)
    {
        variaveisAmbiente[chave] = valor;
        if (chave.Contains("__", StringComparison.Ordinal))
        {
            variaveisAmbiente[chave.Replace("__", ":", StringComparison.Ordinal)] = valor;
        }
    }
}

IConfiguration configuracao = new ConfigurationBuilder()
    .AddInMemoryCollection(variaveisAmbiente)
    .Build();

ServiceCollection servicosColecao = new();
servicosColecao.AddSingleton(configuracao);

servicosColecao.AddOptions<OpcoesInstalacaoTenant>()
    .Configure<IConfiguration>((opcoes, config) =>
    {
        opcoes.CodigoAplicacao = config["CodigoAplicacao"];
        _ = Guid.TryParse(config["IdAmbiente"], out Guid idAmbiente);
        _ = Guid.TryParse(config["IdTenant"], out Guid idTenant);
        opcoes.IdAmbiente = idAmbiente;
        opcoes.IdTenant = idTenant;
        opcoes.NomeExibicaoTenant = config["NomeExibicaoTenant"];
        opcoes.EstadoTenant = Enum.TryParse<EstadoTenant>(config["EstadoTenant"], true, out EstadoTenant est) ? est : null;
        opcoes.StringsConexao = new StringsConexaoInstalacao
        {
            BancoApp = config["StringsConexao:BancoApp"] ?? config["StringsConexao__BancoApp"]
        };
    })
    .PostConfigure(opcoes => opcoes.Validar());

servicosColecao.AddOptions<OpcoesOperacaoAcesso>()
    .Configure<IConfiguration>((opcoes, config) =>
    {
        opcoes.LoginAutorizado = config[OpcoesOperacaoAcesso.ChaveLoginAutorizado] ?? config["OperacaoAcesso__LoginAutorizado"];
        opcoes.RetencaoSessoesDiasBruto = config[OpcoesOperacaoAcesso.ChaveRetencaoSessoesDias] ?? config["OperacaoAcesso__RetencaoSessoesDias"];
    });
servicosColecao.AddSingleton<IValidateOptions<OpcoesOperacaoAcesso>, ValidadorOpcoesOperacaoAcesso>();

// Aviso de falha da limpeza agendada (D51): definido só no container agendador.
servicosColecao.AddOptions<OpcoesAvisoFalha>()
    .Configure<IConfiguration>((opcoes, config) =>
    {
        opcoes.TokenBotTelegram = config[OpcoesAvisoFalha.ChaveTokenBotTelegram];
        opcoes.IdChatTelegram = config[OpcoesAvisoFalha.ChaveIdChatTelegram];
    });

servicosColecao.AddSingleton(TimeProvider.System);
servicosColecao.AddSingleton<IProvedorSenha>(_ => new LeitorSenhaConsole());

servicosColecao.AddMemoryCache();
servicosColecao.AdicionarServicosHostOperacoes();

ServiceProvider provedor = servicosColecao.BuildServiceProvider();

// Composição de módulos validada antes de qualquer conexão (D27, operations §9).
if (ServicosHostOperacoes.ValidarComposicaoModulos(provedor, Console.Error) != 0)
{
    await AvisarFalhaDaLimpezaAsync("COMPOSICAO_INVALIDA", null);
    return 1;
}

// Validação antecipada das opções antes de conectar
try
{
    _ = provedor.GetRequiredService<IOptions<OpcoesInstalacaoTenant>>().Value;
    _ = provedor.GetRequiredService<IOptions<OpcoesOperacaoAcesso>>().Value;
}
catch (OptionsValidationException ex)
{
    foreach (string falha in ex.Failures)
    {
        Console.Error.WriteLine($"[CONFIGURACAO_INVALIDA] {falha}");
    }

    // Retenção inválida chega aqui antes do caso de uso; o aviso usa o código do contrato (operations §5).
    bool retencaoValida = new OpcoesOperacaoAcesso
    {
        RetencaoSessoesDiasBruto = configuracao[OpcoesOperacaoAcesso.ChaveRetencaoSessoesDias],
    }.RetencaoValida;
    await AvisarFalhaDaLimpezaAsync(retencaoValida ? "CONFIGURACAO_INVALIDA" : "RETENCAO_INVALIDA", null);
    return 1;
}

// EventId 1003 (operations §10.2): versão da imagem e ambiente, em stderr (stdout é só o JSON), antes de conectar.
try
{
    Console.Error.WriteLine(RegistroAplicacaoIniciada.Formatar(
        configuracao[OpcoesPublicacao.ChaveVersaoImagem],
        RegistroAplicacaoIniciada.AmbienteDoProcesso(Environment.GetEnvironmentVariable)));
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine($"[CONFIGURACAO_INVALIDA] {ex.Message}");
    await AvisarFalhaDaLimpezaAsync("CONFIGURACAO_INVALIDA", null);
    return 1;
}

// Sem a configuração do aviso, "sessao limpar" avisa na inicialização que falhas não serão avisadas (D51).
string? diagnosticoAviso = AvisoFalhaTelegram.DiagnosticoInicializacao(
    provedor.GetRequiredService<IOptions<OpcoesAvisoFalha>>().Value, comando.Tipo);
if (diagnosticoAviso is not null)
{
    Console.Error.WriteLine(diagnosticoAviso);
}

// 3. Execução do comando via DI scope
using IServiceScope escopo = provedor.CreateScope();
IServiceProvider servicos = escopo.ServiceProvider;

ResultadoOperacao resultado;
bool limpezaIniciada = false;
try
{
    resultado = comando.Tipo switch
    {
        TipoComandoOperacao.ContaCriar => await servicos.GetRequiredService<CasoUsoCriarConta>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.Email!, comando.NomeExibicao!),
        TipoComandoOperacao.ContaDesativar => await servicos.GetRequiredService<CasoUsoDesativarConta>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value),
        TipoComandoOperacao.ContaReativar => await servicos.GetRequiredService<CasoUsoReativarConta>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value),
        TipoComandoOperacao.ContaRedefinirSenha => await servicos.GetRequiredService<CasoUsoRedefinirSenha>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value),
        TipoComandoOperacao.ContaRevogarSessoes => await servicos.GetRequiredService<CasoUsoRevogarSessoes>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value),
        TipoComandoOperacao.PermissaoConceder => await servicos.GetRequiredService<CasoUsoConcederPermissao>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value, comando.CodigoPermissao!),
        TipoComandoOperacao.PermissaoRevogar => await servicos.GetRequiredService<CasoUsoRevogarPermissao>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente, comando.IdUsuario!.Value, comando.CodigoPermissao!),
        TipoComandoOperacao.SessaoLimpar => await ExecutarLimpezaAsync(servicos),
        TipoComandoOperacao.SessaoRevogarTodas => await servicos.GetRequiredService<CasoUsoRevogarTodasSessoes>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente),
        TipoComandoOperacao.AcessoRevisar => await servicos.GetRequiredService<CasoUsoRevisarAcesso>()
            .ExecutarAsync(comando.IdTenant, comando.IdAmbiente),
        _ => throw new InvalidOperationException($"Tipo de comando '{comando.Tipo}' não mapeado.")
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[FALHA_OPERACAO] {ex.Message}");

    // Depois de iniciada, a própria limpeza já avisou a exceção.
    if (!limpezaIniciada)
    {
        await AvisarFalhaDaLimpezaAsync(CasoUsoLimparSessoes.CodigoFalhaOperacao, servicos);
    }

    return 1;
}

SaidaResultadoJson.Escrever(resultado);
return resultado.Sucesso ? 0 : 1;

async Task<ResultadoOperacao> ExecutarLimpezaAsync(IServiceProvider servicosEscopo)
{
    CasoUsoLimparSessoes casoUso = servicosEscopo.GetRequiredService<CasoUsoLimparSessoes>();
    limpezaIniciada = true;
    return await casoUso.ExecutarAsync(comando.IdTenant, comando.IdAmbiente);
}

// Falhas de "sessao limpar" antes do caso de uso (composição, configuração, resolução) também avisam (D51):
// o papel ainda é desconhecido, e a porta só envia onde a configuração existe (container agendador).
async Task AvisarFalhaDaLimpezaAsync(string codigo, IServiceProvider? servicosEscopo)
{
    if (comando.Tipo != TipoComandoOperacao.SessaoLimpar)
    {
        return;
    }

    try
    {
        using IServiceScope? escopoProprio = servicosEscopo is null ? provedor.CreateScope() : null;
        IServiceProvider servicosAviso = servicosEscopo ?? escopoProprio!.ServiceProvider;
        Guid idOperacao = servicosAviso.GetRequiredService<IContextoOperacao>().IdOperacao;
        _ = await servicosAviso.GetRequiredService<IAvisoFalhaAgendador>().AvisarAsync(codigo, comando.IdTenant, idOperacao);
    }
    catch (Exception)
    {
        // O código de saída continua não zero; o aviso é só uma tentativa.
    }
}


/// <summary>
/// Ponto de entrada do host operacional. Declarado <c>internal</c> de propósito: com o framework
/// ASP.NET Core vindo de <c>Platform.Modules</c> (ADR 0005), o gerador do SDK tornaria o
/// <c>Program</c> de instruções de nível superior público, e ele colidiria com o <c>Program</c> da
/// API nos projetos de teste que referenciam os dois hosts.
/// </summary>
internal partial class Program;
