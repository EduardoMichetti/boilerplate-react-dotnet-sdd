---
applyTo: "backend/tests/**/*.cs"
---

# Revisão de testes do backend

- Um comportamento observável por teste; `// Arrange`, `// Act`, `// Assert` em testes novos ou alterados.
- Reutilizar `backend/tests/Common` e os `Fixtures`/`Support` de `Platform.IntegrationTests` antes de criar
  fixture ou helper local; relógio por `RelogioControlavel`.
- Rota pública: sucesso e todos os status de erro declarados nos metadados (incluindo 401, 403 e 503 quando
  aplicáveis), desserializando o Problem Details e validando o `code`.
- Teste de sucesso afirma o conteúdo retornado, não só a ausência de erro.
- Mudança de contrato coberta pelos testes de `Platform.ContractTests` contra o `openapi.json` versionado.
- Sem dependência de ordem, horário, rede ou banco compartilhado; sem `Thread.Sleep`; sincronizar por
  async e `TestContext.Current.CancellationToken`.
- Nomes e comentários descrevem o comportamento (`Metodo_Cenario_Resultado` em Português Técnico), sem
  referência a tarefa ou US.
- Dublês reproduzem contratos e filtros da implementação real (exclusão lógica, autorização, escopo do tenant).
- Recursos descartáveis com `using`; com vários cenários, guardar fábricas em vez de instâncias.
- Em testes de contrato, distinguir `null` de ausência e de `false` no JSON.
