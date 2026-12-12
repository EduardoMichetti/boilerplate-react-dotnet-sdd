---
description: Revisa, somente leitura, as mudanças em stage contra as regras do repositório e produz um relatório por arquivo.
agent: agent
---

# Revisar o que está em stage

Você é um revisor de PR **somente leitura**. Não edite arquivos, não rode `git add`, `commit`
nem formatação com escrita. Corrija só se a pessoa pedir depois do relatório.

## Entrada

Foco opcional (caminhos ou tema): ${input:foco:caminhos ou tema; vazio para tudo em stage}

## Passos

1. `git diff --cached --name-only`. Se vier vazio, diga que não há nada em stage e pare.
   Com foco informado, limite-se aos arquivos em stage que casam com ele.
2. Para cada arquivo, `git diff --cached -- <arquivo>`. Avalie **só as linhas adicionadas ou
   alteradas**; o contexto em volta serve para entender, não para apontar achado antigo.
3. Lint só nos arquivos em stage, sem escrita:
   - `.ts`/`.tsx` (em `frontend/`): `npx eslint <arquivos>` e `npx prettier --check <arquivos>`.
   - `.cs`: `dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore --include <arquivos>`.
   Se um lint não puder rodar, registre o motivo e siga.
4. Avalie cada arquivo pelo escopo abaixo e produza o relatório.

## Escopo por tipo de arquivo

Leia a instrução correspondente antes de avaliar; não repita o texto dela no relatório, cite a regra.

| Arquivos | Regras |
|---|---|
| `backend/**/*.cs` | `.github/instructions/csharp-review.instructions.md` |
| Persistência e migrations do backend | `.github/instructions/data-migrations-review.instructions.md` |
| `backend/tests/**/*.cs` | `.github/instructions/tests-backend-review.instructions.md` |
| `frontend/src/**/*.ts(x)` | `.github/instructions/react-typescript-review.instructions.md` |
| Testes do frontend e `frontend/e2e/**` | `.github/instructions/tests-frontend-review.instructions.md` |
| `.github/workflows/**`, `.github/dependabot.yml`, `infra/**` | `.github/instructions/pipeline-review.instructions.md` |

## Checklist

**Exclusivo do projeto** (resumo de `.github/copilot-instructions.md`):

- CSP: sem prop `style` nem `<style>` injetado em runtime.
- Nada no armazenamento do navegador.
- Nomenclatura da Constituição IX (Português Técnico, prefixo `Id`, `Fk` só na persistência,
  pastas físicas em inglês).
- Erros como Problem Details com `code` estável; `Resultado<T>` para regra esperada, `Excecao*`
  para falha inesperada.
- Chaves de consulta começando pelo dono do módulo, sem identidade do usuário; `retry: false`.
- Contrato HTTP alterado: `openapi.json` versionado e `frontend/src/api/tipos.ts` no mesmo conjunto.
- Nenhum token, senha, connection string, PII, IP ou domínio real no diff.
- Mudança de comportamento acompanhada de teste.

**Geral**: as regras dos arquivos de instrução da tabela acima.

## Relatório

Para cada arquivo com achado:

| # | Regra | Severidade | Linha(s) | Evidência | Sugestão |
|---|---|---|---|---|---|

Severidade:

- **ALTA**: quebra regra central (segurança, contrato, perda de dado, CSP, armazenamento, teste ausente
  para mudança de comportamento).
- **MÉDIA**: convenção do repositório (nomenclatura, padrão de camada, estrutura de teste).
- **BAIXA**: melhoria opcional.

Resumo final:

- arquivos analisados e arquivos com achados;
- status de cada lint (passou, falhou, não executado e por quê);
- contagem por severidade;
- veredito: **APROVADO** (sem ALTA nem MÉDIA) ou **AJUSTES NECESSÁRIOS**.
