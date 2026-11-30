namespace Platform.Modules;

/// <summary>
/// Contrato exigido por um módulo, atendido só pela mesma versão maior.
/// </summary>
/// <param name="IdContrato">Id do contrato exigido.</param>
/// <param name="VersaoMaior">Versão maior exigida.</param>
public sealed record DependenciaContrato(string IdContrato, int VersaoMaior);
