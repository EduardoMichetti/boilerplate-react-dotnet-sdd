namespace Platform.Application.Access.UseCases;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Ports;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Results;
using Platform.Domain.Tenancy;

/// <summary>
/// <c>GET /api/v1/context</c>: estado da instalação (409) antes da autorização; exige
/// <c>foundation.context.read</c> vigente no banco nesta chamada (403). Anuncia os módulos
/// compostos e as concessões efetivas com a descrição pt-BR (T192, D34); concessão inerte é omitida.
/// </summary>
/// <param name="instalacao">Configuração da instalação.</param>
/// <param name="consulta">Leitura da conta e concessões no banco.</param>
/// <param name="catalogo">Catálogo efetivo da composição.</param>
public sealed class CasoUsoConsultarContexto(IOptions<OpcoesInstalacaoTenant> instalacao, IConsultaContextoAcesso consulta, ICatalogoPermissoes catalogo)
{
    /// <summary>
    /// Lê o contexto de acesso corrente.
    /// </summary>
    /// <param name="atual">Sessão autenticada.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Contexto, <c>TENANT_UNAVAILABLE</c>, <c>AUTH_REQUIRED</c> ou <c>TENANT_ACCESS_DENIED</c>.</returns>
    public async Task<Resultado<ContextoAcesso>> ExecutarAsync(SessaoCorrente atual, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        OpcoesInstalacaoTenant config = instalacao.Value;
        if (config.EstadoTenant != EstadoTenant.Ativo)
        {
            return ErrosAcesso.TenantIndisponivel;
        }

        DadosContaAcesso? conta = await consulta.ObterContaAsync(atual.IdUsuario, tokenCancelamento);
        if (conta is null)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        // Defesa em profundidade: a consulta já filtra pelo catálogo efetivo.
        string[] permissoes = conta.Permissoes.Where(catalogo.Contem).Order(StringComparer.Ordinal).ToArray();
        if (!permissoes.Contains(CodigosPermissao.FundacaoContextoLer, StringComparer.Ordinal))
        {
            return ErrosAcesso.AcessoTenantNegado;
        }

        IdentidadeAtual usuario = new(conta.IdUsuario, config.IdTenant, conta.Email, conta.NomeExibicao, atual.TetoAbsolutoEm, atual.JanelaInatividadeMinutos);
        DefinicaoPermissao[] detalhes = permissoes.Select(c => new DefinicaoPermissao(c, catalogo.ObterDescricao(c)!)).ToArray();
        return new ContextoAcesso(usuario, config.IdTenant, config.NomeExibicaoTenant!, permissoes, catalogo.Modulos, detalhes);
    }
}
