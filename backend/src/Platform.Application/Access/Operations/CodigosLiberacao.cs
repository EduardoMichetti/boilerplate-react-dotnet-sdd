namespace Platform.Application.Access.Operations;

/// <summary>
/// Códigos e diagnósticos dos comandos de liberação após restauração (D47, operations §10.3).
/// </summary>
public static class CodigosLiberacao
{
    /// <summary>
    /// A configuração do host não está com <c>EstadoTenant=Inativo</c>.
    /// </summary>
    public const string InstalacaoAtiva = "INSTALACAO_ATIVA";

    /// <summary>
    /// Ainda existe sessão com <c>RevogadaEm</c> nulo e expiração efetiva futura.
    /// </summary>
    public const string SessoesNaoRevogadas = "SESSOES_NAO_REVOGADAS";

    /// <summary>
    /// Diagnóstico de <see cref="InstalacaoAtiva"/> (stderr).
    /// </summary>
    public const string MensagemInstalacaoAtiva =
        "A instalação precisa estar configurada com EstadoTenant=Inativo para este comando.";

    /// <summary>
    /// Diagnóstico de <see cref="SessoesNaoRevogadas"/> (stderr).
    /// </summary>
    public const string MensagemSessoesNaoRevogadas =
        "Ainda há sessão vigente não revogada; execute 'sessao revogar-todas' antes de 'acesso revisar'.";
}
