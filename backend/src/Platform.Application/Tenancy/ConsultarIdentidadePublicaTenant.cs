namespace Platform.Application.Tenancy;

using Microsoft.Extensions.Options;
using Platform.Application.Configuration;

/// <summary>
/// Identidade pública da instalação (D23): só o necessário para a interface chamar as rotas que
/// exigem <c>X-Tenant-Id</c> e detectar um build novo. Não revela estado, versão nem ambiente.
/// </summary>
/// <param name="IdTenant">Tenant da instalação.</param>
/// <param name="NomeExibicao">Nome de exibição (1–120).</param>
/// <param name="IdBuild">Identificador do build da interface servida, ou <c>sem-interface</c>.</param>
public sealed record IdentidadePublicaTenant(Guid IdTenant, string NomeExibicao, string IdBuild);

/// <summary>
/// Consulta anônima da identidade pública (operations §7): configuração → marcador/versão do
/// banco → resposta, com instalação ativa ou inativa. Configuração inválida, marcador divergente,
/// cadeia de migrations incompleta ou banco indisponível viram falha de dependência (503 genérico
/// na App.Api). Não consulta contas nem sessões.
/// </summary>
/// <param name="instalacao">Configuração da instalação.</param>
/// <param name="verificador">Leitura do marcador e da cadeia de migrations.</param>
public sealed class ConsultarIdentidadePublicaTenant(
    IOptions<OpcoesInstalacaoTenant> instalacao,
    IVerificadorIdentidadeBancoTenant verificador)
{
    /// <summary>
    /// Executa a consulta.
    /// </summary>
    /// <param name="idBuild">Identificador do build da interface servida pelo host.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Identidade pública.</returns>
    /// <exception cref="ExcecaoConfiguracaoInstalacao">Configuração da instalação inválida.</exception>
    /// <exception cref="ExcecaoDependenciaIndisponivel">Marcador divergente, migrations fora da cadeia ou banco indisponível.</exception>
    public async Task<IdentidadePublicaTenant> ExecutarAsync(string idBuild, CancellationToken tokenCancelamento = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idBuild);
        OpcoesInstalacaoTenant config = instalacao.Value;
        config.Validar();

        IdentidadeBancoTenantSnapshot marcador;
        try
        {
            marcador = await verificador.LerAsync(tokenCancelamento);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ExcecaoDependenciaIndisponivel)
        {
            throw new ExcecaoDependenciaIndisponivel("Falha ao ler o marcador da instalação.", ex);
        }

        if (marcador.IdTenant != config.IdTenant || marcador.IdAmbiente != config.IdAmbiente)
        {
            throw new ExcecaoDependenciaIndisponivel("Marcador da instalação divergente da configuração.");
        }

        if (!marcador.PossuiVersaoMigracaoEsperada)
        {
            throw new ExcecaoDependenciaIndisponivel("Histórico de migrations fora da cadeia conhecida.");
        }

        return new IdentidadePublicaTenant(config.IdTenant, config.NomeExibicaoTenant!, idBuild);
    }
}
