namespace Platform.Modules;

/// <summary>
/// Contrato público publicado por um módulo.
/// </summary>
/// <param name="Id">Id <c>&lt;id-modulo&gt;.&lt;nome&gt;</c>.</param>
/// <param name="VersaoMaior">Versão maior (≥ 1); mudança incompatível a incrementa (FR-021).</param>
public sealed record ContratoModulo(string Id, int VersaoMaior);
