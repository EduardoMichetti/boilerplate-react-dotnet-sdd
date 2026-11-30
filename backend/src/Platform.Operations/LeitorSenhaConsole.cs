namespace Platform.Operations;

using System.Text;
using Platform.Application.Access.Operations.Ports;

/// <summary>
/// Provedor de leitura de senha do host operacional (FR-033). Em terminal interativo, lê por
/// prompt sem eco; com a entrada padrão redirecionada (G32 — roteiro automatizado do SC-001/E2E),
/// lê duas linhas da entrada padrão (senha e confirmação). Exige as duas idênticas, nunca escreve a
/// senha em stdout/stderr e nunca aceita senha por argumento, variável de ambiente ou arquivo.
/// </summary>
public sealed class LeitorSenhaConsole : IProvedorSenha
{
    private readonly ITerminalSenha _terminal;

    /// <summary>Leitor sobre o console do processo.</summary>
    public LeitorSenhaConsole()
        : this(new TerminalSenhaSistema())
    {
    }

    /// <summary>Leitor sobre um terminal fornecido (testes com entrada sintética).</summary>
    public LeitorSenhaConsole(ITerminalSenha terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        _terminal = terminal;
    }

    /// <inheritdoc />
    public Task<string> ObterSenhaComConfirmacaoAsync(CancellationToken tokenCancelamento = default)
    {
        tokenCancelamento.ThrowIfCancellationRequested();

        string senha;
        string confirmacao;
        if (_terminal.EntradaRedirecionada)
        {
            senha = LerLinhaObrigatoria();
            confirmacao = LerLinhaObrigatoria();
        }
        else
        {
            senha = LerComPrompt("Senha: ");
            confirmacao = LerComPrompt("Confirmação da senha: ");
        }

        if (!string.Equals(senha, confirmacao, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("A senha e a confirmação informadas não conferem.");
        }

        return Task.FromResult(senha);
    }

    private string LerLinhaObrigatoria()
    {
        string? linha = _terminal.LerLinha();
        if (string.IsNullOrEmpty(linha))
        {
            throw new InvalidOperationException(
                "A entrada padrão redirecionada deve conter duas linhas não vazias: senha e confirmação.");
        }

        return linha;
    }

    private string LerComPrompt(string prompt)
    {
        _terminal.Erro.Write(prompt);
        string valor = LerSemEco();
        _terminal.Erro.WriteLine();
        return valor;
    }

    private string LerSemEco()
    {
        StringBuilder construtor = new();
        while (true)
        {
            ConsoleKeyInfo tecla;
            try
            {
                tecla = _terminal.LerTeclaSemEco();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                // Sem TTY e sem entrada redirecionada: falha segura, sem alternativa de leitura.
                throw new InvalidOperationException(
                    "A leitura da senha exige um terminal interativo ou a entrada padrão redirecionada.", ex);
            }

            if (tecla.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (construtor.Length > 0)
                {
                    construtor.Length--;
                }
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                construtor.Append(tecla.KeyChar);
            }
        }

        return construtor.ToString();
    }
}
