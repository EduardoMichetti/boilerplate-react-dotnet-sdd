# ADR 0009: Base compartilhada, fundação e módulos

**Data**: 2026-12-17
**Status**: aceita (2026-12-17, mantenedor, gate T0 — T274 de
[tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md)).
**Contexto**: FR-069 e FR-070 da [spec da 002](../../specs/002-administracao-contas-interface/spec.md),
[research D66](../../specs/002-administracao-contas-interface/research.md#d66--adr-0009-base-compartilhada-fundação-e-módulo-fr-069-fr-070),
[ADR 0005](0005-composicao-de-modulos.md),
[ADR 0007 §2 e §4](0007-casca-autenticada-e-modulos-no-frontend.md).

## Contexto

O projeto já tem código técnico usado por todas as partes: `Resultado<T>`, o relógio, os
identificadores UUID v7 e a validação de entrada no backend; ícones no frontend. A L5
acrescenta o kit visual (`src/components/ui/`), que todas as telas e os módulos vão usar.
Sem nome e sem regra, esse código "comum" tende a virar uma pasta onde entra qualquer coisa,
inclusive regra de negócio, e a criar dependência escondida entre a fundação e os módulos.

A ADR 0005 define a composição de módulos em compilação e a ADR 0007 define a fronteira de
módulo pela capacidade de negócio (§2) e a parte pública de cada módulo no frontend (§4).
Falta dizer o que é base, o que é fundação e o que é módulo, e verificar as dependências no CI.

## Decisão

### 1. Três categorias

| Categoria | O que é | Backend | Frontend |
|---|---|---|---|
| **Base compartilhada** | biblioteca técnica, sem regra de negócio nem acesso a dados | namespaces `Platform.Domain.Results`, `Platform.Domain.Time`, `Platform.Domain.Identifiers` e `Platform.Application.Validation` (**lista fechada**) | `src/components/ui/`, `src/components/icons/` |
| **Fundação** | capacidades da plataforma: acesso, sessão, contas, tenancy, composição | demais namespaces `Platform.*`, `App.Api`, `App.Composition` | `src/api`, `src/session`, `src/app`, `src/screens` e os demais `src/components` |
| **Módulo** | capacidade de negócio (ADR 0007 §2) | projetos do módulo; dependência entre módulos só por `<Modulo>.Contracts` | `src/modules/<id>/`; dependência entre módulos só por `@modules/<id>` |

A base fica nos projetos que já existem (`Platform.Domain`, `Platform.Application`): é uma
lista de namespaces, não um projeto novo.

### 2. Regras de dependência

- A base não depende da fundação nem de módulo. No frontend, `ui` e `icons` importam só
  `react`, `react-dom`, `@base-ui/react/*` (por subpath, ADR 0006) e a própria base.
- A fundação não depende de módulo, exceto o ponto de composição (`App.Composition` no
  backend, `src/app/composicao.ts` no frontend), como já previsto nas ADRs 0005 e 0007.
- O módulo depende da base, das portas públicas da fundação (portas de `Platform.Application`
  e a declaração de `Platform.Modules`; `src/api` e `src/session`) e de outro módulo só pela
  parte pública declarada (regra existente).
- Código comum a dois módulos **com regra de negócio não é base**: vira módulo próprio, com
  dependência declarada (ADR 0007 §2).
- Pasta ou namespace novo na base exige mudar esta ADR.

### 3. Verificações bloqueantes no CI

- **Backend**: teste em `backend/tests/Platform.UnitTests/Architecture`, ao lado de
  `LayerDependencyTests`, que varre os arquivos `.cs` dos namespaces da base e falha em
  `using` de qualquer `Platform.*` ou `App.*` fora da base; e teste de que o conjunto de
  namespaces da base é exatamente a lista fechada. Sem projeto nem pacote novo.
- **Frontend**: `no-restricted-imports` por pasta no ESLint (base sem `@/api`, `@/session`,
  `@/app`, `@/screens` e `@modules/*`; fundação sem `@modules/*` fora de
  `src/app/composicao.ts`) e teste Vitest que lê as importações dos arquivos da base e falha
  com qualquer origem fora da lista permitida. O teste cobre a importação relativa, que a
  regra por alias não pega.
- Cada regra tem um **caso negativo** no próprio teste, que prova que a verificação falha
  (SC-017). O caso negativo é conteúdo sintético em memória, sem arquivo proibido
  versionado (decisão G52 de tasks.md, aceita no mesmo gate).

### 4. Coerência com as ADRs 0005 e 0007

Esta ADR não revisa a ADR 0005 nem a ADR 0007: usa a fronteira de módulo do §2 e a parte
pública do §4 da 0007, e a composição em compilação da 0005. Os testes de camada e de
módulo que já existem continuam valendo; as verificações acima se somam a eles.

## Alternativas consideradas

- **Projeto `Platform.Shared`**: mexe nas referências de todos os projetos sem ganho de
  verificação; a varredura de namespaces dá a mesma garantia.
- **NetArchTest**: dependência nova para o que uma varredura de fonte cobre, no estilo de
  `LayerDependencyTests`.
- **Só convenção, sem teste**: FR-070 exige verificação bloqueante.

## Consequências

- A base tem dono e limite: o que não couber nela vai para a fundação ou vira módulo.
- O kit `ui` não pode chamar a API nem ler a sessão; as telas passam dados e callbacks.
- Mover código para a base passa por revisão desta ADR, o que torna visível a decisão de
  "compartilhar".
- Dois testes de arquitetura e uma regra de lint a mais para manter.

## Verificação

Tarefas da Phase 37 de [tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md)
(testes de arquitetura do backend e do frontend, regra de lint e casos negativos) e o aceite
de SC-017. Esta ADR não afirma que essas provas já foram executadas.
