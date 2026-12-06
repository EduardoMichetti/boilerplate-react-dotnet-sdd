namespace Platform.Application.Access.Operations;

/// <summary>
/// Conta listada por <c>acesso revisar</c> (operations §10.3). Única saída do host com email e nome; não vai
/// para o registro no banco nem para stderr.
/// </summary>
/// <param name="IdUsuario">Id da conta.</param>
/// <param name="Email">Email da conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Ativa">Conta ativa.</param>
/// <param name="BloqueadaAte">Fim do bloqueio por tentativas, quando houver.</param>
/// <param name="Permissoes">Permissões concedidas, ordenadas por código.</param>
public sealed record ContaRevisada(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    bool Ativa,
    DateTimeOffset? BloqueadaAte,
    IReadOnlyList<PermissaoRevisada> Permissoes);

/// <summary>
/// Permissão concedida a uma conta revisada.
/// </summary>
/// <param name="Codigo">Código concedido.</param>
/// <param name="Efetiva"><c>true</c> quando o código está no catálogo efetivo; <c>false</c> para concessão inerte.</param>
public sealed record PermissaoRevisada(string Codigo, bool Efetiva);
