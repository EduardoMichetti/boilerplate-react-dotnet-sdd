---
name: frontend
description: >-
  Porta de entrada para mudança técnica no frontend React (telas, casca, sessão, consultas
  TanStack Query, ClienteApi, testes Vitest e E2E Playwright). Use ao implementar, corrigir ou
  revisar código em frontend/.
---

# frontend

Skill de coordenação do frontend. Use-a para localizar a pasta certa, respeitar as restrições
de CSP, armazenamento e orçamento, e fechar a mudança com a validação proporcional. As regras
detalhadas ficam nas instruções por caminho; esta skill aponta para elas e não as repete.

## Quando usar

- Tela nova ou alterada, componente, rota ou item da casca autenticada (ADR 0007).
- Consulta ou mutação TanStack Query, chamada pelo `ClienteApi`, tratamento de erro da API.
- Fluxo de sessão (entrada, nova entrada, saída, troca de conta).
- Teste Vitest ou E2E novo ou alterado.

## Quando não usar

- Especificação, clarificação, plano ou tarefas de funcionalidade: use Speckit (`/speckit-*`).
- Endpoint, regra de negócio ou persistência: skill `backend`.
- Dependência nova: só com justificativa aprovada (Constituição X) e conferência de peers,
  CSP e orçamento antes de instalar.

## Mapa rápido do repositório

- `frontend/src/api/`: `ClienteApi` (único transporte HTTP), `consultasFundacao.ts`,
  `clienteConsultas.ts` (`QueryClient`), `categoriasErro.ts`, `tipos.ts` (contrato escrito à mão),
  `simulacaoFetch.ts` (fronteira HTTP dos testes).
- `frontend/src/session/`: `ProvedorSessao`, estados, revalidação e canal entre abas.
- `frontend/src/app/`: `App`, `Roteador`, layouts e `shell/` (cabeçalho, navegação, pular para o conteúdo).
- `frontend/src/screens/`: telas da fundação e telas de estado.
- `frontend/src/components/`: componentes compartilhados (`icons/`).
- `frontend/e2e/`: Playwright + axe contra a stack real (`fixtures.ts`, `ambiente.ts`).
- `frontend/scripts/`: orçamento de JS, nomes de pasta, hooks.

## Convenções base

- CSP `style-src 'self'`: sem prop `style`, sem biblioteca que injete `<style>` em runtime; visual pelo Tailwind.
- Nada em `localStorage`, `sessionStorage`, IndexedDB ou cache persistido (D36).
- TanStack Query (ADR 0006 §1): `retry: false`; chave começando pelo dono (`['foundation', ...]`,
  `['<id-modulo>', ...]`); sem identidade do usuário na chave; troca de conta faz `queryClient.clear()`.
- `/tenant` e `/me` ficam no provedor de sessão; `/context` e leituras de módulo passam pela Query.
- Erro da API preserva status, `code` e `traceId`; erro de consulta nunca vira lista vazia;
  cancelamento (`AbortError`) é relançado; gravação nunca é repetida automaticamente (FR-004).
- Pastas em inglês da lista fechada (`npm run verificar:pastas`); identificadores em Português Técnico.
- JS inicial dentro de `frontend/orcamento.json` (`npm run orcamento` após o build).

## Checklist de implementação

1. Localize a pasta dominante e leia a instrução por caminho correspondente
   (`react-typescript-review`, `tests-frontend-review`).
2. Siga o padrão existente (consulta em `consultas*.ts`, estado de tela em `ProvedorSessao`, telas em `screens/`)
   antes de criar camada ou biblioteca.
3. Teste de integração mocka só a fronteira HTTP (`simulacaoFetch.ts`), nunca o hook de fluxo inteiro.
4. Contrato HTTP mudou: `tipos.ts` e o `openapi.json` versionado mudam juntos.
5. Tela nova: acessibilidade conferida no E2E com axe; textos e estados conforme
   `specs/001-fullstack-foundation/contracts/ui.md`.
6. Feche com a validação proporcional ao impacto e informe o que rodou e o que não rodou.

## Validação mínima

```bash
# em frontend/
npx eslint <arquivos>
npx vitest run <arquivos>
npm run tipos
```

Gates completos (dependência, configuração de TS, ESLint, Vite ou Vitest): ver "Comandos
canônicos" em `.github/copilot-instructions.md`. E2E exige a stack local (README, seção E2E).

## Fronteira com outras skills

- Mudança que cruza backend e frontend (contrato HTTP): a skill `backend` conduz o contrato;
  esta cuida dos tipos, consultas e telas.
- Revisão do que está em stage: prompt `revisar-staged`.
