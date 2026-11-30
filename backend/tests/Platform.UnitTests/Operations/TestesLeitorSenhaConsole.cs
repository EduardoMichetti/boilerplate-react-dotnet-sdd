namespace Platform.UnitTests.Operations;

using Platform.Operations;
using Xunit;

/// <summary>
/// Leitura da senha do host operacional (FR-033, G32): prompt sem eco em terminal interativo ou,
/// com a entrada padrão redirecionada, duas linhas da entrada padrão; nada da senha na saída.
/// </summary>
public sealed class TestesLeitorSenhaConsole
{
    private const string SenhaSintetica = "Sintetica#Senha-G32 com espaço";

    [Fact]
    public async Task EntradaRedirecionada_DuasLinhasIguais_DevolveSenhaSemEscreverNaSaida()
    {
        TerminalFalso terminal = TerminalFalso.Redirecionado($"{SenhaSintetica}\n{SenhaSintetica}\n");
        LeitorSenhaConsole leitor = new(terminal);

        string senha = await leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SenhaSintetica, senha);
        terminal.AssegurarSemSenhaNaSaida(SenhaSintetica);
        Assert.Equal(0, terminal.TeclasLidas);
    }

    [Fact]
    public async Task EntradaRedirecionada_FimDeLinhaWindows_DevolveSenhaSemRetornoDeCarro()
    {
        TerminalFalso terminal = TerminalFalso.Redirecionado($"{SenhaSintetica}\r\n{SenhaSintetica}\r\n");
        LeitorSenhaConsole leitor = new(terminal);

        string senha = await leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SenhaSintetica, senha);
    }

    [Fact]
    public async Task EntradaRedirecionada_ConfirmacaoDivergente_Falha()
    {
        TerminalFalso terminal = TerminalFalso.Redirecionado($"{SenhaSintetica}\noutra-senha\n");
        LeitorSenhaConsole leitor = new(terminal);

        InvalidOperationException erro = await Assert.ThrowsAsync<InvalidOperationException>(
            () => leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken));

        Assert.DoesNotContain(SenhaSintetica, erro.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("outra-senha", erro.Message, StringComparison.Ordinal);
        terminal.AssegurarSemSenhaNaSaida(SenhaSintetica);
        terminal.AssegurarSemSenhaNaSaida("outra-senha");
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\n\n")]
    [InlineData("so-uma-linha\n")]
    public async Task EntradaRedirecionada_VaziaOuIncompleta_Falha(string entrada)
    {
        TerminalFalso terminal = TerminalFalso.Redirecionado(entrada);
        LeitorSenhaConsole leitor = new(terminal);

        InvalidOperationException erro = await Assert.ThrowsAsync<InvalidOperationException>(
            () => leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken));

        Assert.DoesNotContain("so-uma-linha", erro.Message, StringComparison.Ordinal);
        terminal.AssegurarSemSenhaNaSaida("so-uma-linha");
    }

    [Fact]
    public async Task Interativo_LeSemEcoComConfirmacao()
    {
        TerminalFalso terminal = TerminalFalso.Interativo($"{SenhaSintetica}\n{SenhaSintetica}\n");
        LeitorSenhaConsole leitor = new(terminal);

        string senha = await leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SenhaSintetica, senha);
        Assert.Equal(0, terminal.LinhasLidas);
        terminal.AssegurarSemSenhaNaSaida(SenhaSintetica);
        Assert.Contains("Senha: ", terminal.TextoErro, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemTerminalESemEntradaRedirecionada_FalhaSegura()
    {
        TerminalFalso terminal = TerminalFalso.SemTerminal();
        LeitorSenhaConsole leitor = new(terminal);

        InvalidOperationException erro = await Assert.ThrowsAsync<InvalidOperationException>(
            () => leitor.ObterSenhaComConfirmacaoAsync(TestContext.Current.CancellationToken));

        Assert.Contains("terminal interativo", erro.Message, StringComparison.Ordinal);
    }

    /// <summary>Terminal sintético: entrada como texto, saída e erro capturados.</summary>
    private sealed class TerminalFalso : ITerminalSenha
    {
        private readonly StringReader _entrada;
        private readonly bool _semTerminal;
        private readonly StringWriter _erro = new();

        private TerminalFalso(string entrada, bool redirecionada, bool semTerminal)
        {
            _entrada = new StringReader(entrada);
            EntradaRedirecionada = redirecionada;
            _semTerminal = semTerminal;
        }

        public bool EntradaRedirecionada { get; }

        public TextWriter Erro => _erro;

        public int TeclasLidas { get; private set; }

        public int LinhasLidas { get; private set; }

        public string TextoErro => _erro.ToString();

        public static TerminalFalso Redirecionado(string entrada) => new(entrada, redirecionada: true, semTerminal: false);

        public static TerminalFalso Interativo(string teclas) => new(teclas, redirecionada: false, semTerminal: false);

        public static TerminalFalso SemTerminal() => new(string.Empty, redirecionada: false, semTerminal: true);

        public string? LerLinha()
        {
            LinhasLidas++;
            return _entrada.ReadLine();
        }

        public ConsoleKeyInfo LerTeclaSemEco()
        {
            if (_semTerminal)
            {
                throw new InvalidOperationException("Sem console (simulado).");
            }

            TeclasLidas++;
            int caractere = _entrada.Read();
            return caractere switch
            {
                -1 or '\n' => new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false),
                _ => new ConsoleKeyInfo((char)caractere, ConsoleKey.A, false, false, false),
            };
        }

        /// <summary>O terminal só expõe o erro padrão para prompts; stdout nem é acessível ao leitor.</summary>
        public void AssegurarSemSenhaNaSaida(string senha)
        {
            Assert.DoesNotContain(senha, _erro.ToString(), StringComparison.Ordinal);
        }
    }
}
