# CLAUDE.md

As instruções do repositório ficam no arquivo do Copilot, fonte única para os dois agentes:

@.github/copilot-instructions.md

Ao editar arquivos cobertos por uma regra por caminho, leia antes o arquivo correspondente em
`.github/instructions/` (o `applyTo` do cabeçalho diz quais caminhos ele cobre):

- `csharp-review.instructions.md`: `backend/**/*.cs`
- `data-migrations-review.instructions.md`: persistência e migrations do backend
- `tests-backend-review.instructions.md`: `backend/tests/**/*.cs`
- `react-typescript-review.instructions.md`: `frontend/src/**/*.ts(x)`
- `tests-frontend-review.instructions.md`: testes do frontend e E2E
- `pipeline-review.instructions.md`: `.github/workflows/**`, `.github/dependabot.yml`, `infra/**`
