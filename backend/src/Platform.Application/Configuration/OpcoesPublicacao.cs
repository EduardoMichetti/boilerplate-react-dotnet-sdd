namespace Platform.Application.Configuration;

using Microsoft.Extensions.Options;

/// <summary>
/// Opções de publicação (D41, D44, data-model §10.1): não indexação por buscadores e versão
/// da imagem publicada. Leitura estrita a partir do texto bruto, no padrão de
/// <see cref="OpcoesSessao"/>: ausente ou vazio usa o padrão; qualquer outro valor fora do
/// formato impede a inicialização.
/// </summary>
public sealed class OpcoesPublicacao
{
    /// <summary>
    /// Chave de configuração da não indexação.
    /// </summary>
    public const string ChaveNaoIndexar = "Publicacao:NaoIndexar";

    /// <summary>
    /// Chave de configuração da versão da imagem.
    /// </summary>
    public const string ChaveVersaoImagem = "Publicacao:VersaoImagem";

    /// <summary>
    /// Versão usada quando <c>Publicacao:VersaoImagem</c> está ausente (e gravada pelo
    /// <c>ARG VERSAO_IMAGEM=local</c> das imagens construídas fora do CI de publicação).
    /// </summary>
    public const string VersaoPadraoLocal = "local";

    private const string PrefixoVersao = "sha-";
    private const int QuantidadeHexVersao = 12;

    /// <summary>
    /// Texto bruto de <c>Publicacao:NaoIndexar</c> (nulo ou vazio = ausente).
    /// </summary>
    public string? NaoIndexarBruto { get; set; }

    /// <summary>
    /// Texto bruto de <c>Publicacao:VersaoImagem</c> (nulo ou vazio = ausente).
    /// </summary>
    public string? VersaoImagemBruta { get; set; }

    /// <summary>
    /// Não indexação efetiva: <c>true</c> acrescenta <c>X-Robots-Tag: noindex, nofollow</c> a toda resposta.
    /// </summary>
    /// <exception cref="InvalidOperationException">Valor configurado inválido (a validação na inicialização impede este caso).</exception>
    public bool NaoIndexar =>
        TentarLerNaoIndexar(NaoIndexarBruto, out bool valor)
            ? valor
            : throw new InvalidOperationException($"{ChaveNaoIndexar} inválido.");

    /// <summary>
    /// Versão efetiva da imagem (<c>sha-</c> + 12 hexadecimais minúsculos, ou <c>local</c>).
    /// Só aparece no log de inicialização; nenhuma resposta HTTP a expõe.
    /// </summary>
    /// <exception cref="InvalidOperationException">Valor configurado inválido (a validação na inicialização impede este caso).</exception>
    public string VersaoImagem =>
        TentarLerVersaoImagem(VersaoImagemBruta, out string valor)
            ? valor
            : throw new InvalidOperationException($"{ChaveVersaoImagem} inválido.");

    /// <summary>
    /// Lê <c>Publicacao:NaoIndexar</c>: <c>true</c>/<c>false</c> sem diferenciar caixa, sem espaços;
    /// ausente ou vazio = <c>false</c>.
    /// </summary>
    /// <param name="bruto">Texto bruto configurado.</param>
    /// <param name="valor">Valor efetivo quando válido.</param>
    /// <returns><c>true</c> quando o texto é válido.</returns>
    internal static bool TentarLerNaoIndexar(string? bruto, out bool valor)
    {
        valor = false;
        if (string.IsNullOrEmpty(bruto) || string.Equals(bruto, bool.FalseString, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(bruto, bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            valor = true;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Lê <c>Publicacao:VersaoImagem</c>: <c>sha-</c> + 12 hexadecimais minúsculos ou <c>local</c>
    /// (exatos, sem espaços); ausente ou vazia = <c>local</c>.
    /// </summary>
    /// <param name="bruto">Texto bruto configurado.</param>
    /// <param name="valor">Valor efetivo quando válido.</param>
    /// <returns><c>true</c> quando o texto é válido.</returns>
    internal static bool TentarLerVersaoImagem(string? bruto, out string valor)
    {
        valor = VersaoPadraoLocal;
        if (string.IsNullOrEmpty(bruto) || string.Equals(bruto, VersaoPadraoLocal, StringComparison.Ordinal))
        {
            return true;
        }

        bool formatoSha = bruto.Length == PrefixoVersao.Length + QuantidadeHexVersao
            && bruto.StartsWith(PrefixoVersao, StringComparison.Ordinal)
            && !bruto.AsSpan(PrefixoVersao.Length).ContainsAnyExcept("0123456789abcdef");
        if (formatoSha)
        {
            valor = bruto;
        }

        return formatoSha;
    }
}

/// <summary>
/// Valida <see cref="OpcoesPublicacao"/> na inicialização com diagnóstico que cita só a chave,
/// nunca o valor configurado.
/// </summary>
public sealed class ValidadorOpcoesPublicacao : IValidateOptions<OpcoesPublicacao>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OpcoesPublicacao options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> falhas = [];

        if (!OpcoesPublicacao.TentarLerNaoIndexar(options.NaoIndexarBruto, out _))
        {
            falhas.Add($"{OpcoesPublicacao.ChaveNaoIndexar} deve ser true, false ou ausente (padrão false).");
        }

        if (!OpcoesPublicacao.TentarLerVersaoImagem(options.VersaoImagemBruta, out _))
        {
            falhas.Add(
                $"{OpcoesPublicacao.ChaveVersaoImagem} deve ser sha- seguido de 12 hexadecimais minúsculos, " +
                $"{OpcoesPublicacao.VersaoPadraoLocal} ou ausente (padrão {OpcoesPublicacao.VersaoPadraoLocal}).");
        }

        return falhas.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }
}
