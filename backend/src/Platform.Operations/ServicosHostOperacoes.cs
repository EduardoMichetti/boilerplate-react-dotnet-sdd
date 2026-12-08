namespace Platform.Operations;

using App.Composition;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Infrastructure;
using Platform.Modules;

/// <summary>
/// Composição de serviços do host operacional, compartilhada pelo <c>Program.cs</c> e pelos
/// testes de integração para que ambos exercitem a mesma configuração.
/// O chamador fornece <see cref="TimeProvider"/>, <c>IProvedorSenha</c> e as opções da instalação.
/// </summary>
public static class ServicosHostOperacoes
{
    /// <summary>
    /// Registra o contexto de operação do operador (uma instância por escopo, exposta como
    /// <see cref="IContextoOperacao"/> e <see cref="IRegistroOperadorVerificado"/>), a
    /// infraestrutura de acesso e os casos de uso de operações restritas.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarServicosHostOperacoes(this IServiceCollection servicos)
    {
        ArgumentNullException.ThrowIfNull(servicos);

        servicos.AddScoped<ContextoOperacaoOperador>();
        servicos.AddScoped<IContextoOperacao>(p => p.GetRequiredService<ContextoOperacaoOperador>());
        servicos.AddScoped<IRegistroOperadorVerificado>(p => p.GetRequiredService<ContextoOperacaoOperador>());

        servicos.AdicionarInfraestruturaAcesso();
        servicos.AdicionarCasosUsoOperacoes();

        // Aviso de falha da limpeza agendada (D51): sem configuração (fora do container agendador), não envia.
        servicos.AddOptions<OpcoesAvisoFalha>();
        servicos.AddSingleton<IAvisoFalhaAgendador>(p => new AvisoFalhaTelegram(
            new HttpClient(),
            p.GetRequiredService<IOptions<OpcoesAvisoFalha>>(),
            p.GetRequiredService<TimeProvider>(),
            Console.Error));

        // Mesma lista única de módulos da API (D27): o catálogo efetivo decide o que pode ser concedido.
        servicos.AdicionarComposicaoModulos();

        return servicos;
    }

    /// <summary>
    /// Valida a composição de módulos antes de conectar ao banco (operations §9). Falha escreve só o
    /// código e os ids declarados em <paramref name="saidaErro"/> e devolve exit code não zero.
    /// </summary>
    /// <param name="provedor">Provedor com a composição do host.</param>
    /// <param name="saidaErro">Saída de erro do processo.</param>
    /// <returns>0 quando válida; 1 quando inválida.</returns>
    public static int ValidarComposicaoModulos(IServiceProvider provedor, TextWriter saidaErro)
    {
        ArgumentNullException.ThrowIfNull(provedor);
        ArgumentNullException.ThrowIfNull(saidaErro);
        try
        {
            _ = provedor.ValidarComposicaoModulos();
            return 0;
        }
        catch (ExcecaoComposicaoModulos ex)
        {
            saidaErro.WriteLine($"[COMPOSICAO_INVALIDA] {ex.Message}");
            return 1;
        }
    }
}
