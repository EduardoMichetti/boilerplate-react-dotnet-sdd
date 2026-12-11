---
applyTo: "backend/**/*.cs"
---

# Revisão de C#

- Handlers de Minimal API estáticos e enxutos: recebem a requisição, chamam o caso de uso e mapeiam o
  `Resultado<T>` para `TypedResults`/Problem Details. Regra de negócio fica na Application ou no Domain.
- Toda resposta HTTP possível da rota declarada nos metadados (`Produces<T>`, `ProducesProblem`), incluindo
  409, 413 e 503 quando aplicáveis. Status novo exige metadado, atualização do `openapi.json` versionado e teste.
- Cabeçalho de resposta emitido (`Location`, `Retry-After`, `ETag`...) documentado na resposta do OpenAPI,
  com teste no documento servido e teste HTTP real.
- Falha de negócio esperada é `Erro` do catálogo `Erros<Modulo>` com `code` `<MODULO>_<REGRA>` (ADR 0003 D4);
  `TipoErro.NaoAutenticado` só em `ErrosAcesso`. Falha inesperada é exceção `Excecao*`.
- Domínio independente de transporte: sem status HTTP, Problem Details ou DTO de API no Domain.
- Propagar `CancellationToken` até o I/O; relançar `OperationCanceledException`; nunca `.Result` nem `.Wait()`.
- Sem `catch (Exception)` genérico, nem em cleanup ou compensação; capturar só exceções esperadas.
- Não tratar `DbUpdateException` como conflito de concorrência; só `DbUpdateConcurrencyException` vira
  `Conflito`, e violação de unicidade é identificada pela constraint específica.
- Autorizar (incluindo acesso a recurso de outro usuário) e checar se o recurso aceita a operação logo após
  carregar a raiz, antes de I/O pesado ou de carregar coleções.
- Não devolver URL direta de storage; usar link temporário, sem fallback para URL direta.
- Mudança de contrato público preserva tipo e nulabilidade dos campos existentes; remoção de campo de
  entrada passa por `[Obsolete]` (ADR 0003 D7).
- Carregar antes do commit os dados necessários para a resposta de sucesso.
- Nunca registrar token, senha, connection string, PII ou corpo que possa conter credencial. SQL sempre
  parametrizado.
- Instante atual só via `TimeProvider` injetado; nada de `DateTime.Now`/`UtcNow`/`DateTimeOffset.UtcNow`.
- Métodos com uma responsabilidade (complexidade ciclomática até ~10, aninhamento até 3); sem tuplas em
  assinaturas públicas; números mágicos em constantes nomeadas.
- Nomes em Português Técnico (Constituição IX): `Id*`, `Excecao*`, `Requisicao*` com `Validador<Requisicao...>`,
  `StringsConexao`.
