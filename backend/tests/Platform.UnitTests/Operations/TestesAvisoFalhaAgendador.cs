namespace Platform.UnitTests.Operations;

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Auditing;
using Platform.Operations;
using Xunit;

/// <summary>
/// T256 (G43, D51; operations §10.4): aviso de falha da limpeza agendada. No caso de uso <c>sessao limpar</c>,
/// com portas falsas: resultado diferente de <c>sucesso</c> avisa, inclusive falhas antes da auditoria (conexão e
/// autenticação chegam como negação sem papel; <c>RETENCAO_INVALIDA</c> antes de conectar); <c>sucesso</c> e papel
/// <c>Operador</c> nunca avisam; aviso não enviado não muda o resultado. Na implementação Telegram, com
/// <see cref="HttpMessageHandler"/> falso: um <c>POST</c> com <c>chat_id</c> e texto fixo, sem token no corpo;
/// configuração ausente não envia e gera aviso na inicialização; falha HTTP, de rede ou tempo limite de 10 s →
/// <c>AVISO_NAO_ENVIADO</c> em stderr, sem token.
/// </summary>
/// <remarks>
/// O papel só é conhecido depois da verificação de autorização; antes dela (ou sem papel definido), o caso de uso
/// chama a porta, e a porta só envia se a configuração existir — ela é posta apenas no container
/// <c>agendador</c> (D51).
/// </remarks>
public sealed class TestesAvisoFalhaAgendador
{
    private const string Login = "instalacao_agendador_1";
    private const string Token = "123456789:SEGREDO-DO-BOT-NAO-PODE-VAZAR";
    private const string Chat = "-1009876543210";
    private const string EmailNaExcecao = "pessoa.real@exemplo.com";

    private static readonly Guid Tenant = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid Ambiente = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid IdOperacao = Guid.Parse("01900000-0000-7000-8000-000000000056");
    private static readonly DateTimeOffset Agora = new(2026, 12, 8, 7, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    // ---------- caso de uso sessao limpar ----------

    [Fact]
    public async Task Agendador_FalhaNaLimpeza_AvisaUmaVezComCodigoTenantEOperacao_SemDadosDaExcecao()
    {
        Cenario c = new()
        {
            Autorizacao = ResultadoAutorizacaoOperador.Sucesso(Login, PapelExecutorOperacao.Agendador),
            FalhaLimpeza = new InvalidOperationException($"Falha sintética com {EmailNaExcecao} e Pessoa Sintética."),
        };

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.Equal(ResultadoOperacaoAcesso.Falha, r.Resultado);
        Assert.Equal("FALHA_LIMPEZA", r.Codigo);
        AvisoEnviado aviso = Assert.Single(c.Aviso.Chamadas);
        Assert.Equal(new AvisoEnviado("FALHA_LIMPEZA", Tenant, IdOperacao), aviso);
    }

    [Theory]
    [InlineData("ALVO_DIVERGENTE")]
    [InlineData("AUTORIZACAO_NEGADA")]
    [InlineData("PAPEL_AMBIGUO")]
    public async Task NegadoAntesDeConhecerOPapel_ConexaoAutenticacaoOuAmbiguo_Avisa(string codigo)
    {
        // Falha de conexão ou de autenticação chega do verificador como negação sem login e sem papel.
        Cenario c = new() { Autorizacao = ResultadoAutorizacaoOperador.Negado(string.Empty, codigo, "negado") };

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal(new AvisoEnviado(codigo, Tenant, IdOperacao), Assert.Single(c.Aviso.Chamadas));
        Assert.Equal(0, c.Limpeza.Chamadas);
    }

    [Fact]
    public async Task RetencaoInvalida_AntesDeConectar_Avisa()
    {
        Cenario c = new() { RetencaoBruta = "366" };

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.Equal("RETENCAO_INVALIDA", r.Codigo);
        Assert.Equal(0, c.Verificador.Chamadas);
        Assert.Equal(new AvisoEnviado("RETENCAO_INVALIDA", Tenant, IdOperacao), Assert.Single(c.Aviso.Chamadas));
    }

    [Fact]
    public async Task Agendador_Sucesso_NaoAvisa()
    {
        Cenario c = new() { Autorizacao = ResultadoAutorizacaoOperador.Sucesso(Login, PapelExecutorOperacao.Agendador) };

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.True(r.Sucesso, $"{r.Codigo} - {r.MensagemDiagnostico}");
        Assert.Empty(c.Aviso.Chamadas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Operador_NuncaAvisa(bool falhar)
    {
        Cenario c = new()
        {
            Autorizacao = ResultadoAutorizacaoOperador.Sucesso("operador_um", PapelExecutorOperacao.Operador),
            FalhaLimpeza = falhar ? new InvalidOperationException("Falha sintética.") : null,
        };

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.Equal(!falhar, r.Sucesso);
        Assert.Empty(c.Aviso.Chamadas);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AvisoNaoEnviado_ResultadoContinuaFalha(bool portaLanca)
    {
        Cenario c = new()
        {
            Autorizacao = ResultadoAutorizacaoOperador.Sucesso(Login, PapelExecutorOperacao.Agendador),
            FalhaLimpeza = new InvalidOperationException("Falha sintética."),
        };
        c.Aviso.Enviar = false;
        c.Aviso.Lancar = portaLanca;

        ResultadoOperacao r = await c.Limpar().ExecutarAsync(Tenant, Ambiente, Cancelamento);

        Assert.False(r.Sucesso);
        Assert.Equal(ResultadoOperacaoAcesso.Falha, r.Resultado);
        Assert.Equal("FALHA_LIMPEZA", r.Codigo);
        Assert.Single(c.Aviso.Chamadas);
    }

    // ---------- implementação Telegram ----------

    [Fact]
    public async Task Telegram_Configurado_UmPostComChatETextoFixo_SemTokenNoCorpo()
    {
        ManipuladorFalso manipulador = new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using StringWriter erro = new();

        bool enviado = await CriarAviso(manipulador, Configurada(), erro).AvisarAsync("FALHA_LIMPEZA", Tenant, IdOperacao, Cancelamento);

        Assert.True(enviado);
        Assert.Equal(string.Empty, erro.ToString());
        RequisicaoCapturada requisicao = Assert.Single(manipulador.Requisicoes);
        Assert.Equal(HttpMethod.Post, requisicao.Metodo);
        Assert.Equal(new Uri($"https://api.telegram.org/bot{Token}/sendMessage"), requisicao.Uri);
        Assert.Equal("application/json", requisicao.TipoConteudo);
        Assert.DoesNotContain(Token, requisicao.Corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("SEGREDO", requisicao.Corpo, StringComparison.Ordinal);

        using JsonDocument json = JsonDocument.Parse(requisicao.Corpo);
        Assert.Equal(["chat_id", "text"], json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        JsonElement chat = json.RootElement.GetProperty("chat_id");
        Assert.Equal(Chat, chat.ValueKind == JsonValueKind.String ? chat.GetString() : chat.GetRawText());
        Assert.Equal(
            $"Falha na limpeza agendada de sessões — tenant {Tenant}, código FALHA_LIMPEZA, operação {IdOperacao}",
            json.RootElement.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(Token, null)]
    [InlineData(null, Chat)]
    [InlineData("   ", Chat)]
    [InlineData(Token, "")]
    public async Task Telegram_ConfiguracaoAusenteOuIncompleta_NaoEnvia(string? token, string? chat)
    {
        ManipuladorFalso manipulador = new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using StringWriter erro = new();
        OpcoesAvisoFalha opcoes = new() { TokenBotTelegram = token, IdChatTelegram = chat };

        bool enviado = await CriarAviso(manipulador, opcoes, erro).AvisarAsync("FALHA_LIMPEZA", Tenant, IdOperacao, Cancelamento);

        Assert.False(opcoes.Configurado);
        Assert.False(enviado);
        Assert.Empty(manipulador.Requisicoes);
        Assert.Equal(string.Empty, erro.ToString());
    }

    [Fact]
    public void Inicializacao_SessaoLimparSemConfiguracao_AvisaCitandoSoAsChaves()
    {
        OpcoesAvisoFalha incompleta = new() { TokenBotTelegram = Token };

        string? diagnostico = AvisoFalhaTelegram.DiagnosticoInicializacao(incompleta, TipoComandoOperacao.SessaoLimpar);

        Assert.NotNull(diagnostico);
        Assert.Contains(OpcoesAvisoFalha.ChaveTokenBotTelegram, diagnostico, StringComparison.Ordinal);
        Assert.Contains(OpcoesAvisoFalha.ChaveIdChatTelegram, diagnostico, StringComparison.Ordinal);
        Assert.Equal("AvisoFalha:TokenBotTelegram", OpcoesAvisoFalha.ChaveTokenBotTelegram);
        Assert.Equal("AvisoFalha:IdChatTelegram", OpcoesAvisoFalha.ChaveIdChatTelegram);
        Assert.DoesNotContain("SEGREDO", diagnostico, StringComparison.Ordinal);
    }

    [Fact]
    public void Inicializacao_ConfiguradoOuOutroComando_SemAviso()
    {
        Assert.Null(AvisoFalhaTelegram.DiagnosticoInicializacao(Configurada(), TipoComandoOperacao.SessaoLimpar));
        Assert.Null(AvisoFalhaTelegram.DiagnosticoInicializacao(new OpcoesAvisoFalha(), TipoComandoOperacao.ContaCriar));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Telegram_RespostaDeErro_AvisoNaoEnviadoEmStderr_SemToken(HttpStatusCode status)
    {
        ManipuladorFalso manipulador = new(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent($"{{\"ok\":false,\"description\":\"bot{Token} recusado\"}}"),
        }));
        using StringWriter erro = new();

        bool enviado = await CriarAviso(manipulador, Configurada(), erro).AvisarAsync("FALHA_LIMPEZA", Tenant, IdOperacao, Cancelamento);

        Assert.False(enviado);
        AssegurarAvisoNaoEnviado(erro.ToString());
    }

    [Fact]
    public async Task Telegram_FalhaDeRede_AvisoNaoEnviadoEmStderr_SemToken()
    {
        ManipuladorFalso manipulador = new(_ => throw new HttpRequestException(
            $"Falha ao conectar em https://api.telegram.org/bot{Token}/sendMessage"));
        using StringWriter erro = new();

        bool enviado = await CriarAviso(manipulador, Configurada(), erro).AvisarAsync("FALHA_LIMPEZA", Tenant, IdOperacao, Cancelamento);

        Assert.False(enviado);
        AssegurarAvisoNaoEnviado(erro.ToString());
    }

    [Fact]
    public async Task Telegram_SemRespostaEm10Segundos_CancelaEAvisoNaoEnviadoEmStderr()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), AvisoFalhaTelegram.TempoLimite);

        RelogioDisparaTempoLimite relogio = new();
        ManipuladorFalso manipulador = new(async requisicao =>
        {
            await Task.Delay(Timeout.Infinite, requisicao.Cancelamento);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using StringWriter erro = new();

        bool enviado = await CriarAviso(manipulador, Configurada(), erro, relogio)
            .AvisarAsync("FALHA_LIMPEZA", Tenant, IdOperacao, Cancelamento)
            .WaitAsync(TimeSpan.FromSeconds(30), Cancelamento);

        Assert.False(enviado);
        Assert.Contains(AvisoFalhaTelegram.TempoLimite, relogio.TemporizadoresCriados);
        AssegurarAvisoNaoEnviado(erro.ToString());
    }

    private static void AssegurarAvisoNaoEnviado(string stderr)
    {
        Assert.Contains("AVISO_NAO_ENVIADO", stderr, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("SEGREDO", stderr, StringComparison.Ordinal);
    }

    private static OpcoesAvisoFalha Configurada() => new() { TokenBotTelegram = Token, IdChatTelegram = Chat };

    private static AvisoFalhaTelegram CriarAviso(
        ManipuladorFalso manipulador, OpcoesAvisoFalha opcoes, TextWriter erro, TimeProvider? relogio = null) =>
        new(new HttpClient(manipulador), Options.Create(opcoes), relogio ?? TimeProvider.System, erro);

    private sealed record AvisoEnviado(string Codigo, Guid IdTenant, Guid IdOperacao);

    private sealed record RequisicaoCapturada(HttpMethod Metodo, Uri? Uri, string? TipoConteudo, string Corpo, CancellationToken Cancelamento);

    private sealed class ManipuladorFalso(Func<RequisicaoCapturada, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<RequisicaoCapturada> Requisicoes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string corpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            RequisicaoCapturada capturada = new(
                request.Method, request.RequestUri, request.Content?.Headers.ContentType?.MediaType, corpo, cancellationToken);
            Requisicoes.Add(capturada);
            return await responder(capturada);
        }
    }

    /// <summary>
    /// Relógio que registra os temporizadores pedidos e dispara na hora o de <see cref="AvisoFalhaTelegram.TempoLimite"/>,
    /// para provar o tempo limite sem esperar 10 s.
    /// </summary>
    private sealed class RelogioDisparaTempoLimite : TimeProvider
    {
        private readonly Lock _trava = new();
        private readonly List<TimeSpan> _temporizadores = [];

        public IReadOnlyList<TimeSpan> TemporizadoresCriados
        {
            get
            {
                lock (_trava)
                {
                    return [.. _temporizadores];
                }
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            lock (_trava)
            {
                _temporizadores.Add(dueTime);
            }

            if (dueTime == AvisoFalhaTelegram.TempoLimite)
            {
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }

            return new TemporizadorInerte();
        }

        private sealed class TemporizadorInerte : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class Cenario
    {
        public ResultadoAutorizacaoOperador Autorizacao { get; init; } =
            ResultadoAutorizacaoOperador.Sucesso(Login, PapelExecutorOperacao.Agendador);

        public Exception? FalhaLimpeza { get; init; }

        public string RetencaoBruta { get; init; } = "30";

        public AvisoFalso Aviso { get; } = new();

        public LimpezaFalsa Limpeza { get; } = new();

        public VerificadorFalso Verificador { get; private set; } = null!;

        public CasoUsoLimparSessoes Limpar()
        {
            Verificador = new VerificadorFalso(Autorizacao);
            Limpeza.Falha = FalhaLimpeza;
            return new CasoUsoLimparSessoes(
                Verificador,
                Limpeza,
                new RegistroFalso(),
                Options.Create(new OpcoesOperacaoAcesso { LoginAutorizado = Login, RetencaoSessoesDiasBruto = RetencaoBruta }),
                new ContextoFalso(),
                Aviso);
        }
    }

    private sealed class AvisoFalso : IAvisoFalhaAgendador
    {
        public bool Enviar { get; set; } = true;

        public bool Lancar { get; set; }

        public List<AvisoEnviado> Chamadas { get; } = [];

        public Task<bool> AvisarAsync(string codigo, Guid idTenant, Guid idOperacao, CancellationToken tokenCancelamento = default)
        {
            Chamadas.Add(new AvisoEnviado(codigo, idTenant, idOperacao));
            return Lancar ? Task.FromException<bool>(new HttpRequestException("Falha sintética no envio.")) : Task.FromResult(Enviar);
        }
    }

    private sealed class VerificadorFalso(ResultadoAutorizacaoOperador resultado) : IVerificadorAutorizacaoOperador
    {
        public int Chamadas { get; private set; }

        public Task<ResultadoAutorizacaoOperador> VerificarAutorizacaoAsync(Guid idTenant, Guid idAmbiente, CancellationToken tokenCancelamento = default)
        {
            Chamadas++;
            return Task.FromResult(resultado);
        }
    }

    private sealed class LimpezaFalsa : IRepositorioLimpezaSessoes
    {
        public Exception? Falha { get; set; }

        public int Chamadas { get; private set; }

        public Task<int> LimparSessoesEncerradasAsync(DateTimeOffset instanteCorte, CancellationToken tokenCancelamento = default)
        {
            Chamadas++;
            return Falha is null ? Task.FromResult(2) : Task.FromException<int>(Falha);
        }
    }

    private sealed class ContextoFalso : IContextoOperacao
    {
        public Guid IdOperacao => TestesAvisoFalhaAgendador.IdOperacao;

        public TipoAutor TipoAutor => TipoAutor.Operador;

        public string? Autor => Login;

        public DateTimeOffset InstanteOperacao => Agora;
    }

    private sealed class RegistroFalso : IRegistroOperacoesAcesso
    {
        public Task<ITransacaoOperacaoAcesso> IniciarTransacaoAsync(CancellationToken tokenCancelamento = default) =>
            Task.FromResult<ITransacaoOperacaoAcesso>(new Transacao());

        public Task RegistrarFalhaOuNegadoEmTransacaoSeparadaAsync(DadosRegistroOperacao registro, CancellationToken tokenCancelamento = default) =>
            Task.CompletedTask;

        private sealed class Transacao : ITransacaoOperacaoAcesso
        {
            public Task RegistrarSucessoEConfirmarAsync(DadosRegistroOperacao registro, CancellationToken tokenCancelamento = default) =>
                Task.CompletedTask;

            public Task DesfazerAsync(CancellationToken tokenCancelamento = default) => Task.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
