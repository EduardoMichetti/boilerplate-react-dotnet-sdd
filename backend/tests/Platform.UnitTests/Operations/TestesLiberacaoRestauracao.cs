namespace Platform.UnitTests.Operations;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Auditing;
using Platform.Domain.Tenancy;
using Platform.Operations;
using Xunit;

/// <summary>
/// T233 (D47; operations §10.3; data-model §10.2): <c>sessao revogar-todas</c> e <c>acesso revisar</c> com portas
/// falsas — autorização negada antes de qualquer efeito, <c>INSTALACAO_ATIVA</c> e <c>SESSOES_NAO_REVOGADAS</c>
/// registrados, sucesso com <c>quantidadeRevogada</c> e lista ordenada por email, conflito com rollback — e o
/// interpretador dos dois comandos.
/// </summary>
public sealed class TestesLiberacaoRestauracao
{
    private static readonly Guid Tenant = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid Ambiente = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid IdOperacao = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private const string Login = "operador_um";

    // ---------- sessao revogar-todas ----------

    [Fact]
    public async Task RevogarTodas_AutorizacaoNegada_NenhumEfeito()
    {
        Cenario c = new() { Autorizacao = ResultadoAutorizacaoOperador.Negado(Login, "AUTORIZACAO_NEGADA", "negado") };

        ResultadoOperacao r = await c.RevogarTodas().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal("AUTORIZACAO_NEGADA", r.Codigo);
        Assert.Equal(0, c.Revogacao.Chamadas);
        Assert.Equal(0, c.Registro.TransacoesIniciadas);
        Assert.Empty(c.Registro.Separados);
    }

    [Fact]
    public async Task RevogarTodas_InstalacaoAtiva_NegadoRegistrado_SemRevogar()
    {
        Cenario c = new() { Estado = EstadoTenant.Ativo };

        ResultadoOperacao r = await c.RevogarTodas().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal("INSTALACAO_ATIVA", r.Codigo);
        Assert.Equal(0, c.Revogacao.Chamadas);
        Assert.Equal(0, c.Registro.TransacoesIniciadas);
        AssegurarRegistro(Assert.Single(c.Registro.Separados), TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Negado, "INSTALACAO_ATIVA");
    }

    [Fact]
    public async Task RevogarTodas_Sucesso_QuantidadeRevogadaENaMesmaTransacaoDoRegistro()
    {
        Cenario c = new();
        c.Revogacao.Quantidade = 3;

        ResultadoOperacao r = await c.RevogarTodas().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.True(r.Sucesso);
        Assert.Equal(TipoOperacaoAcesso.RevogarTodasSessoes, r.Operacao);
        Assert.Equal(3, r.QuantidadeRevogada);
        Assert.Null(r.QuantidadeRemovida);
        Assert.Equal(Agora, Assert.Single(c.Revogacao.Instantes));
        Assert.Equal(1, c.Registro.TransacoesIniciadas);
        Assert.True(c.Revogacao.ChamadaDentroDaTransacao);
        AssegurarRegistro(Assert.Single(c.Registro.Confirmados), TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");
        Assert.Equal(0, c.Registro.Desfeitas);
        Assert.Empty(c.Registro.Separados);
    }

    [Fact]
    public async Task RevogarTodas_Conflito_RollbackTotalEFalhaConflitoConcorrenteRegistrada()
    {
        Cenario c = new();
        c.Revogacao.Falha = new ConflitoSintetico();

        ResultadoOperacao r = await c.RevogarTodas().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Falha, r.Resultado);
        Assert.Equal("CONFLITO_CONCORRENTE", r.Codigo);
        Assert.Null(r.QuantidadeRevogada);
        Assert.Equal(1, c.Registro.Desfeitas);
        Assert.Empty(c.Registro.Confirmados);
        AssegurarRegistro(Assert.Single(c.Registro.Separados), TipoOperacaoAcesso.RevogarTodasSessoes, ResultadoOperacaoAcesso.Falha, "CONFLITO_CONCORRENTE");
    }

    // ---------- acesso revisar ----------

    [Fact]
    public async Task Revisar_AutorizacaoNegada_NadaLidoNemRegistrado()
    {
        Cenario c = new() { Autorizacao = ResultadoAutorizacaoOperador.Negado(Login, "AUTORIZACAO_NEGADA", "negado") };

        ResultadoOperacao r = await c.Revisar().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal("AUTORIZACAO_NEGADA", r.Codigo);
        Assert.Null(r.Contas);
        Assert.Equal(0, c.Leitura.ConsultasSessao);
        Assert.Equal(0, c.Leitura.ListagensContas);
        Assert.Equal(0, c.Registro.TransacoesIniciadas);
        Assert.Empty(c.Registro.Separados);
    }

    [Fact]
    public async Task Revisar_InstalacaoAtiva_NegadoRegistrado_SemLerContas()
    {
        Cenario c = new() { Estado = EstadoTenant.Ativo };

        ResultadoOperacao r = await c.Revisar().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal("INSTALACAO_ATIVA", r.Codigo);
        Assert.Null(r.Contas);
        Assert.Equal(0, c.Leitura.ListagensContas);
        AssegurarRegistro(Assert.Single(c.Registro.Separados), TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Negado, "INSTALACAO_ATIVA");
    }

    [Fact]
    public async Task Revisar_ComSessaoVigenteNaoRevogada_NegadoSessoesNaoRevogadasRegistrado()
    {
        Cenario c = new();
        c.Leitura.ExisteSessaoVigente = true;

        ResultadoOperacao r = await c.Revisar().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
        Assert.Equal("SESSOES_NAO_REVOGADAS", r.Codigo);
        Assert.Null(r.Contas);
        Assert.Equal(Agora, Assert.Single(c.Leitura.InstantesConsultados));
        Assert.Equal(0, c.Leitura.ListagensContas);
        AssegurarRegistro(Assert.Single(c.Registro.Separados), TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Negado, "SESSOES_NAO_REVOGADAS");
    }

    [Fact]
    public async Task Revisar_Sucesso_ContasOrdenadasPorEmail_EfetivaPeloCatalogo_RegistroSemDadosPessoais()
    {
        Guid idB = Guid.Parse("bbbbbbbb-bbbb-7bbb-8bbb-bbbbbbbbbbbb");
        Guid idA = Guid.Parse("aaaaaaaa-aaaa-7aaa-8aaa-aaaaaaaaaaaa");
        Guid idC = Guid.Parse("cccccccc-cccc-7ccc-8ccc-cccccccccccc");
        DateTimeOffset bloqueio = Agora.AddMinutes(10);
        Cenario c = new();
        c.Leitura.Contas =
        [
            new(idB, "pessoa.b@teste.local", "Pessoa B", true, null, ["outro-modulo.x.ler", CodigosPermissao.FundacaoContextoLer]),
            new(idC, "pessoa.c@teste.local", "Pessoa C", false, bloqueio, []),
            new(idA, "pessoa.a@teste.local", "Pessoa A", true, null, [CodigosPermissao.FundacaoContextoLer]),
        ];

        ResultadoOperacao r = await c.Revisar().ExecutarAsync(Tenant, Ambiente, TestContext.Current.CancellationToken);

        Assert.True(r.Sucesso);
        Assert.Equal(TipoOperacaoAcesso.RevisarAcesso, r.Operacao);
        Assert.NotNull(r.Contas);
        Assert.Equal(["pessoa.a@teste.local", "pessoa.b@teste.local", "pessoa.c@teste.local"], r.Contas.Select(x => x.Email));

        ContaRevisada b = r.Contas[1];
        Assert.Equal(idB, b.IdUsuario);
        Assert.Equal("Pessoa B", b.NomeExibicao);
        Assert.Equal(
            [new PermissaoRevisada(CodigosPermissao.FundacaoContextoLer, true), new PermissaoRevisada("outro-modulo.x.ler", false)],
            b.Permissoes);

        ContaRevisada cc = r.Contas[2];
        Assert.False(cc.Ativa);
        Assert.Equal(bloqueio, cc.BloqueadaAte);
        Assert.Empty(cc.Permissoes);

        DadosRegistroOperacao registro = Assert.Single(c.Registro.Confirmados);
        AssegurarRegistro(registro, TipoOperacaoAcesso.RevisarAcesso, ResultadoOperacaoAcesso.Sucesso, "SUCESSO");
        Assert.DoesNotContain("pessoa", registro.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(c.Registro.Separados);
    }

    // ---------- interpretador ----------

    [Theory]
    [InlineData("sessao", "revogar-todas", TipoComandoOperacao.SessaoRevogarTodas)]
    [InlineData("acesso", "revisar", TipoComandoOperacao.AcessoRevisar)]
    public void Interpretador_AceitaOsDoisComandos(string verbo, string acao, TipoComandoOperacao esperado)
    {
        RequisicaoComando comando = InterpretadorComandos.Interpretar(
            [verbo, acao, "--id-tenant", Tenant.ToString(), "--id-ambiente", Ambiente.ToString()]);

        Assert.Equal(esperado, comando.Tipo);
        Assert.Equal(Tenant, comando.IdTenant);
        Assert.Equal(Ambiente, comando.IdAmbiente);
        Assert.Null(comando.IdUsuario);
    }

    [Theory]
    [InlineData("sessao", "revogar-todas", "--id-usuario")]
    [InlineData("acesso", "revisar", "--id-usuario")]
    [InlineData("acesso", "revisar", "--codigo")]
    [InlineData("sessao", "revogar-todas", "--qualquer")]
    public void Interpretador_RejeitaParametroDesconhecido(string verbo, string acao, string parametro)
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(
            [verbo, acao, "--id-tenant", Tenant.ToString(), "--id-ambiente", Ambiente.ToString(), parametro, "valor"]));

        Assert.Contains("Parâmetro não reconhecido", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sessao", "revogar-todas")]
    [InlineData("acesso", "revisar")]
    public void Interpretador_RejeitaParametroDuplicado(string verbo, string acao)
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(
            [verbo, acao, "--id-tenant", Tenant.ToString(), "--id-ambiente", Ambiente.ToString(), "--id-ambiente", Ambiente.ToString()]));

        Assert.Contains("mais de uma vez", ex.Message, StringComparison.Ordinal);
    }

    private static void AssegurarRegistro(DadosRegistroOperacao registro, TipoOperacaoAcesso tipo, ResultadoOperacaoAcesso resultado, string codigo)
    {
        Assert.Equal(IdOperacao, registro.IdOperacao);
        Assert.Equal(Tenant, registro.IdTenant);
        Assert.Equal(Ambiente, registro.IdAmbiente);
        Assert.Equal(Login, registro.LoginOperador);
        Assert.Equal(tipo, registro.TipoOperacao);
        Assert.Equal(resultado, registro.Resultado);
        Assert.Equal(codigo, registro.CodigoResultado);
        Assert.Equal(Agora, registro.RegistradaEm);
        Assert.Null(registro.IdUsuarioAlvo);
        Assert.Null(registro.CodigoPermissao);
        Assert.Null(registro.RetencaoDias);
        Assert.Null(registro.InstanteCorte);
        Assert.Null(registro.QuantidadeRemovida);
    }

    private sealed class Cenario
    {
        public ResultadoAutorizacaoOperador Autorizacao { get; init; } = ResultadoAutorizacaoOperador.Sucesso(Login);

        public EstadoTenant Estado { get; init; } = EstadoTenant.Inativo;

        public RegistroFalso Registro { get; } = new();

        public RevogacaoFalsa Revogacao { get; }

        public LeituraFalsa Leitura { get; } = new();

        public Cenario() => Revogacao = new RevogacaoFalsa(Registro);

        public CasoUsoRevogarTodasSessoes RevogarTodas() =>
            new(new VerificadorFalso(Autorizacao), Revogacao, Registro, Opcoes(), new ContextoFalso(), new ClassificadorFalso());

        public CasoUsoRevisarAcesso Revisar() =>
            new(new VerificadorFalso(Autorizacao), Leitura, Registro, new CatalogoFalso(), Opcoes(), new ContextoFalso(), new ClassificadorFalso());

        private IOptions<OpcoesInstalacaoTenant> Opcoes() => Options.Create(new OpcoesInstalacaoTenant { EstadoTenant = Estado });
    }

    private sealed class VerificadorFalso(ResultadoAutorizacaoOperador resultado) : IVerificadorAutorizacaoOperador
    {
        public Task<ResultadoAutorizacaoOperador> VerificarAutorizacaoAsync(Guid idTenant, Guid idAmbiente, CancellationToken tokenCancelamento = default) =>
            Task.FromResult(resultado);
    }

    private sealed class ContextoFalso : IContextoOperacao
    {
        public Guid IdOperacao => TestesLiberacaoRestauracao.IdOperacao;

        public TipoAutor TipoAutor => TipoAutor.Operador;

        public string? Autor => Login;

        public DateTimeOffset InstanteOperacao => Agora;
    }

    private sealed class ConflitoSintetico() : Exception("Conflito sintético.");

    private sealed class ClassificadorFalso : IClassificadorFalhaPersistencia
    {
        public bool EhConflitoConcorrente(Exception excecao) => excecao is ConflitoSintetico;
    }

    private sealed class CatalogoFalso : ICatalogoPermissoes
    {
        public IReadOnlyList<DefinicaoPermissao> Definicoes { get; } = [new(CodigosPermissao.FundacaoContextoLer, "Ler o contexto.")];

        public IReadOnlyList<ModuloComposto> Modulos { get; } = [];

        public bool Contem(string? codigo) => string.Equals(codigo, CodigosPermissao.FundacaoContextoLer, StringComparison.Ordinal);

        public string? ObterDescricao(string? codigo) => Contem(codigo) ? "Ler o contexto." : null;
    }

    private sealed class RegistroFalso : IRegistroOperacoesAcesso
    {
        public int TransacoesIniciadas { get; private set; }

        public int Desfeitas { get; private set; }

        public bool TransacaoAberta { get; private set; }

        public List<DadosRegistroOperacao> Confirmados { get; } = [];

        public List<DadosRegistroOperacao> Separados { get; } = [];

        public Task<ITransacaoOperacaoAcesso> IniciarTransacaoAsync(CancellationToken tokenCancelamento = default)
        {
            TransacoesIniciadas++;
            TransacaoAberta = true;
            return Task.FromResult<ITransacaoOperacaoAcesso>(new Transacao(this));
        }

        public Task RegistrarFalhaOuNegadoEmTransacaoSeparadaAsync(DadosRegistroOperacao registro, CancellationToken tokenCancelamento = default)
        {
            Separados.Add(registro);
            return Task.CompletedTask;
        }

        private sealed class Transacao(RegistroFalso dono) : ITransacaoOperacaoAcesso
        {
            public Task RegistrarSucessoEConfirmarAsync(DadosRegistroOperacao registro, CancellationToken tokenCancelamento = default)
            {
                dono.Confirmados.Add(registro);
                dono.TransacaoAberta = false;
                return Task.CompletedTask;
            }

            public Task DesfazerAsync(CancellationToken tokenCancelamento = default)
            {
                dono.Desfeitas++;
                dono.TransacaoAberta = false;
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                dono.TransacaoAberta = false;
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class RevogacaoFalsa(RegistroFalso registro) : IRevogacaoTodasSessoes
    {
        public int Quantidade { get; set; }

        public Exception? Falha { get; set; }

        public int Chamadas => Instantes.Count;

        public List<DateTimeOffset> Instantes { get; } = [];

        public bool ChamadaDentroDaTransacao { get; private set; }

        public Task<int> RevogarTodasAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default)
        {
            Instantes.Add(instante);
            ChamadaDentroDaTransacao = registro.TransacaoAberta;
            return Falha is null ? Task.FromResult(Quantidade) : Task.FromException<int>(Falha);
        }
    }

    private sealed class LeituraFalsa : ILeituraRevisaoAcesso
    {
        public bool ExisteSessaoVigente { get; set; }

        public IReadOnlyList<ContaConcessoes> Contas { get; set; } = [];

        public int ConsultasSessao => InstantesConsultados.Count;

        public List<DateTimeOffset> InstantesConsultados { get; } = [];

        public int ListagensContas { get; private set; }

        public Task<bool> ExisteSessaoVigenteNaoRevogadaAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default)
        {
            InstantesConsultados.Add(instante);
            return Task.FromResult(ExisteSessaoVigente);
        }

        public Task<IReadOnlyList<ContaConcessoes>> ListarContasAsync(CancellationToken tokenCancelamento = default)
        {
            ListagensContas++;
            return Task.FromResult(Contas);
        }
    }
}
