namespace Platform.Operations;

/// <summary>
/// Acesso mínimo ao console para ler a senha (FR-033, G32). Não expõe a saída padrão: prompts vão
/// só para o erro padrão e nenhum valor lido é escrito.
/// </summary>
public interface ITerminalSenha
{
    /// <summary>Se a entrada padrão está redirecionada (pipe ou arquivo do roteiro automatizado).</summary>
    bool EntradaRedirecionada { get; }

    /// <summary>Erro padrão, usado apenas para os prompts.</summary>
    TextWriter Erro { get; }

    /// <summary>Lê uma linha da entrada padrão redirecionada; <c>null</c> no fim da entrada.</summary>
    string? LerLinha();

    /// <summary>Lê uma tecla do terminal interativo sem eco.</summary>
    ConsoleKeyInfo LerTeclaSemEco();
}

/// <summary>Terminal do processo (<see cref="Console"/>).</summary>
internal sealed class TerminalSenhaSistema : ITerminalSenha
{
    public bool EntradaRedirecionada => Console.IsInputRedirected;

    public TextWriter Erro => Console.Error;

    public string? LerLinha() => Console.In.ReadLine();

    public ConsoleKeyInfo LerTeclaSemEco() => Console.ReadKey(intercept: true);
}
