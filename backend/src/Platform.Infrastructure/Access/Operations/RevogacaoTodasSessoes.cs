namespace Platform.Infrastructure.Access.Operations;

using Microsoft.EntityFrameworkCore;
using Platform.Application.Access.Operations.Ports;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Revogação rastreada de todas as sessões não revogadas (<c>sessao revogar-todas</c>, D47): cada sessão é
/// carregada com a <c>Versao</c> esperada, recebe <c>RevogadaEm</c> e perde o ticket; o interceptor de
/// auditoria incrementa a versão e grava a autoria. Uma sessão alterada entre a leitura e o commit gera
/// conflito de concorrência, sem repetição: o caso de uso desfaz a transação inteira.
/// </summary>
public sealed class RevogacaoTodasSessoes(AcessoTenantDbContext contexto) : IRevogacaoTodasSessoes
{
    /// <inheritdoc />
    public async Task<int> RevogarTodasAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default)
    {
        List<SessaoAutenticacao> sessoes = await contexto.Sessoes
            .Where(s => s.RevogadaEm == null)
            .ToListAsync(tokenCancelamento);
        if (sessoes.Count == 0)
        {
            return 0;
        }

        foreach (SessaoAutenticacao sessao in sessoes)
        {
            sessao.RevogadaEm = instante;
            sessao.TicketProtegido = null;
        }

        await contexto.SaveChangesAsync(tokenCancelamento);
        return sessoes.Count;
    }
}
