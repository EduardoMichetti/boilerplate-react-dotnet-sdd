namespace Platform.Infrastructure.Access.Operations;

using Microsoft.EntityFrameworkCore;
using Platform.Application.Access.Operations.Ports;
using Platform.Infrastructure.Persistence.TenantAccess;

/// <summary>
/// Leituras de <c>acesso revisar</c> (D47), sem rastreamento e sem alterar nada: existência de sessão
/// vigente não revogada e a lista de contas com os códigos concedidos.
/// </summary>
public sealed class LeituraRevisaoAcesso(AcessoTenantDbContext contexto) : ILeituraRevisaoAcesso
{
    /// <inheritdoc />
    /// <remarks>
    /// Expiração efetiva = <c>LEAST(UltimoUsoEm + JanelaInatividadeMinutos, TetoAbsolutoEm)</c> (L2.1, D31),
    /// calculada no SQL com <paramref name="instante"/> como parâmetro (sem relógio do banco).
    /// </remarks>
    public Task<bool> ExisteSessaoVigenteNaoRevogadaAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default) =>
        contexto.Sessoes
            .AsNoTracking()
            .AnyAsync(
                s => s.RevogadaEm == null
                     && s.TetoAbsolutoEm > instante
                     && EF.Functions.Least(s.UltimoUsoEm.AddMinutes(s.JanelaInatividadeMinutos), s.TetoAbsolutoEm) > instante,
                tokenCancelamento);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContaConcessoes>> ListarContasAsync(CancellationToken tokenCancelamento = default)
    {
        var contas = await contexto.Users
            .AsNoTracking()
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.NomeExibicao,
                u.EstaAtivo,
                u.LockoutEnd,
                Codigos = u.Permissoes.Select(p => p.CodigoPermissao).ToList(),
            })
            .ToListAsync(tokenCancelamento);

        return [.. contas.Select(c => new ContaConcessoes(c.Id, c.Email ?? string.Empty, c.NomeExibicao, c.EstaAtivo, c.LockoutEnd, c.Codigos))];
    }
}
