# Skills do repositório

## Convenção

- Uma skill por pasta, em `.github/skills/<id>/SKILL.md` (Copilot). O Claude Code lê
  `.claude/skills/<id>/SKILL.md`: as skills técnicas têm lá uma cópia curta, com o mesmo `name` e
  `description`, que só aponta para o arquivo daqui, fonte única do conteúdo.
- As skills do Speckit são geradas pelo spec-kit nas duas pastas; não as edite à mão.
- Conteúdo ancorado no repositório real: caminhos, comandos e ADRs que existem. Regras
  detalhadas ficam em `.github/instructions/`; a skill aponta para elas.
- Começar com poucas skills e só dividir uma quando ela crescer demais.

## Skills disponíveis

| Skill | Quando usar |
|---|---|
| `backend` | Mudança técnica em `backend/`: endpoint, caso de uso, domínio, persistência, módulo, CLI, testes. |
| `frontend` | Mudança técnica em `frontend/`: telas, casca, sessão, consultas, `ClienteApi`, Vitest, E2E. |
| `speckit-*` | Fluxo de funcionalidade de produto: especificar, clarificar, planejar, gerar tarefas, implementar, analisar. |

Prompt relacionado: `.github/prompts/revisar-staged.prompt.md` (no Claude Code, `/revisar-staged`),
revisão somente leitura do que está em stage.

## Regra de fronteira

- Produto, escopo ou workflow de funcionalidade → `/speckit-*`.
- Problema técnico numa área → skill da área (`backend` ou `frontend`).
- Mudança que cruza áreas (por exemplo, contrato HTTP) → a skill da área dominante conduz e a
  outra cuida da sua parte; o contrato versionado e `frontend/src/api/tipos.ts` mudam juntos.
