---
applyTo: "frontend/src/**/*.test.ts,frontend/src/**/*.test.tsx,frontend/e2e/**/*.ts"
---

# Revisão de testes do frontend

- Um comportamento observável por teste; `// Arrange`, `// Act`, `// Assert` em testes novos ou alterados.
- Testing Library por papel, rótulo e texto; `userEvent` para interação; `findBy`/`waitFor` para UI eventual.
- Mockar só fronteiras: HTTP por `src/api/simulacaoFetch.ts` (componentes) ou `page.route` (E2E), nunca a
  implementação interna nem o hook de fluxo inteiro. Montar a aplicação com `src/app/aplicacaoTeste.tsx`.
- Sucesso, erro e limites do comportamento alterado; `test.each` para matrizes de status (por exemplo 502,
  503 e 504 em operação não idempotente).
- Título reflete exatamente o cenário.
- Fixtures satisfazem o contrato completo; ao mudar um tipo compartilhado, atualizar os fixtures em vez de
  afrouxar o tipo.
- Mocks isolados e estado compartilhado (incluindo `QueryClient` e rotas do Playwright) resetado após cada teste.
- Ação assíncrona: estado pendente observável e resetado após sucesso e falha.
- E2E roda contra a stack real e verifica acessibilidade com axe; falha difícil de provocar no backend
  (429, 503, 409) vai por `page.route`, com `page.unroute` no fim.
- Evidência de validação: listar os comandos executados e o resultado, separando checagem focada de gate completo.
