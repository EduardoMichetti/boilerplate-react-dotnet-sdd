# Quickstart: validar a L5

**Spec**: [spec.md](spec.md) | **Plano**: [plan.md](plan.md) | **Data**: 2026-12-15

Roteiros de aceite da L5, por história e critério. Detalhes de rotas e códigos ficam no
[contrato alvo](contracts/openapi-alvo.json) e em [operations.md](contracts/operations.md);
telas em [ui.md](contracts/ui.md); dados em [data-model.md](data-model.md). A base local
(Docker, arquivos privados de A e B, migrations, `preparar-acesso-local.ps1`) é a do
[quickstart da 001](../001-fullstack-foundation/quickstart.md) e do README. Valores reais
nunca entram aqui: e-mails `@exemplo.test`, senhas geradas em memória pelo roteiro.

## 0. Pré-requisitos

- Docker em execução; .NET SDK do `global.json`; Node de `frontend/.nvmrc`; PowerShell 7.4+.
- `dotnet tool restore`, `dotnet restore backend/Boilerplate.slnx --locked-mode`, `npm ci` em
  `frontend/` (com as três dependências novas fixadas no `package-lock.json`).
- Stack local de A (e B para isolamento) com a cadeia de migrations completa, inclusive
  `PerfisAdministracaoContas`.
- `pwsh ./infra/scripts/preparar-acesso-local.ps1` atualizado (D64): cria o administrador do
  cliente e a conta de suporte com `--perfil administrador` e senha provisória, e uma conta
  `usuario`; o roteiro E2E troca as senhas provisórias no primeiro login.

## 1. Gates automatizados (fechamento de cada bloco e da etapa)

```bash
# backend (raiz)
dotnet build backend/Boilerplate.slnx --no-restore
dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore
dotnet test --solution backend/Boilerplate.slnx --no-restore     # Testcontainers

# frontend (em frontend/)
npm run formatar:verificar && npm run lint && npm run tipos && npm run tipos:verificar && npm run testar
npm run build && npm run orcamento && npm run verificar:pastas
npm audit --audit-level=high
npx playwright test                                               # stack local preparada
```

Esperado: tudo verde; `orcamento` com o JS inicial abaixo de 200 KiB e sem TanStack Form,
Zod ou Base UI no chunk inicial (SC-016); `tipos:verificar` sem diferença entre o contrato
promovido e `contrato.gen.ts`.

## 2. US8 — administração de contas (SC-010–SC-013, SC-018, SC-019)

### 2.1 Preparação de empresa (SC-019, cenário 16)

1. Com a instalação inativa, seguir a preparação de [operations §6](contracts/operations.md#6-preparação-de-empresa-e-atualização-guia-docsoperacaopublicacaomd).
2. `acesso revisar` → exatamente duas contas `administrador`, ambas `senhaProvisoria =
   pendente`, uma com `contaSuporte = true`.
3. Busca no repositório, nas imagens e nas migrations por conta ou senha padrão: nada
   (`git grep` por e-mails e senhas de exemplo fora de `@exemplo.test` e placeholders; as
   migrations não têm `INSERT` em `access.usuarios`).

### 2.2 Ponta a ponta pela interface (SC-010, SC-018, cenários 1, 13)

1. Entrar como o administrador do cliente: cai em `/trocar-senha`; trocar a provisória;
   chega a “Meu acesso”.
2. “Contas” → “Nova conta”: nome, `pessoa@exemplo.test`, perfil “Usuário”, senha inicial na
   política. Esperado: conta ativa, “Usuário”, “Senha provisória pendente”, “Nunca entrou”.
3. Em janela anônima, entrar com a conta nova: só a troca de senha e “Sair”; chamar
   `GET /api/v1/context` com o cookie dessa sessão → 403 `PASSWORD_CHANGE_REQUIRED`.
4. Trocar a senha: vai a “Meu acesso” sem nova entrada. Tempo total desde o passo 2 ≤ 3 min
   (SC-010); da entrada à “Meu acesso” ≤ 1 min (SC-018).
5. A lista mostra a conta com senha definitiva e último acesso de hoje.

### 2.3 Ações e efeitos (cenários 5, 6, 18, 20–22)

Com a conta nova logada na janela anônima, executar pelo administrador e conferir em cada
passo o efeito e **um** registro no histórico (`acesso revisar` não lista o histórico; usar a
consulta de [publicacao.md](../../docs/operacao/publicacao.md) sobre `access.operacoes_acesso`
com `PapelExecutor = 'Usuario'` e `IdUsuarioAutor` do administrador):

| Ação | Esperado na conta-alvo | Tipo |
|---|---|---|
| Bloquear sem motivo | recusado por campo, nada muda | — |
| Bloquear com motivo | aba anônima → nova entrada; login recusado (genérico); motivo no detalhe | `BloquearConta` |
| Desbloquear | entra de novo com a mesma senha; sessão antiga não volta | `DesbloquearConta` |
| Trocar perfil | sessões encerradas; perfil novo na lista | `TrocarPerfil` (anterior e novo) |
| Redefinir senha | sessões encerradas; próxima entrada pede troca; senha antiga não entra | `RedefinirSenha` |
| Encerrar sessões | aba anônima → nova entrada | `RevogarSessoes` |
| Desativar com motivo | sessões encerradas; “Desativada”; login recusado | `DesativarConta` |
| Reativar com senha nova | entra só com a nova (a anterior não); bloqueio administrativo anterior mantido | `ReativarConta` |
| Corrigir nome/e-mail de conta que nunca entrou | entra com o e-mail novo | `CorrigirDadosConta` (valores anterior e novo) |
| Corrigir nome/e-mail depois do primeiro acesso | 409 `CONTA_PRIMEIRO_ACESSO_CONCLUIDO`, nada muda | — |
| Ações sobre a conta de suporte | só bloquear/desbloquear/desativar oferecidos; demais pela API → 422 `CONTA_SUPORTE_PROTEGIDA` | — |

Provisória vencida (cenário 20): coberto por teste de integração com `TimeProvider`
controlado (+7 dias e 1 s): login com a provisória correta → 401 `AUTH_PASSWORD_EXPIRED`;
senha errada → `AUTH_INVALID`; redefinição → novo prazo.

### 2.4 Regras de segurança (SC-011–SC-013, cenários 7–12, 14, 15)

Cobertas por testes de integração com PostgreSQL real (Testcontainers):

- cada rota de contas: sucesso afirmando o conteúdo, e cada status declarado com o `code`;
- sem permissão → 403 sem dado de conta, com e sem a conta existir (SC-013);
- mutação sem CSRF → 400 `CSRF_INVALID` e nenhuma alteração nem registro (SC-013);
- duas ações simultâneas sobre os dois últimos administradores → no máximo uma sucede; ao
  menos um administrador ativo no fim (SC-012); ações sobre a própria conta → 422 (SC-012);
- toda ação bem-sucedida → exatamente um registro com o autor; captura de log e do banco sem
  senha, hash, ticket, cookie, e-mail ou nome em log (SC-011, NFR-017);
- troca da própria senha: sucesso substitui a sessão (cookie novo) e revoga as outras; senha
  atual errada → 422 e conta tentativa; quinta falha bloqueia e revoga também a atual;
- filtro padrão-negar: teste de arquitetura lista toda rota protegida fora da lista permitida
  (SC-018);
- limite de taxa: 11ª mutação no minuto → 429 com `Retry-After`; 4ª troca de senha → 429.

### 2.5 Migração de empresa existente (cenário 17, FR-059)

Teste de integração de atualização (padrão da v2, [D63](research.md#d63--migration-incremental-perfisadministracaocontas-fr-059))
e ensaio manual numa cópia local da v2:

1. antes: contas, situação e concessões de A (`acesso revisar` da versão anterior);
2. migrar só A: todas as contas `usuario`, contagem igual, concessões ausentes, registros
   antigos válidos, privilégios iguais aos de [data-model §5](data-model.md#5-privilégios-postgresql-depois-da-migration), B intacto;
3. `conta trocar-perfil --perfil administrador` na conta escolhida; entrar com ela;
4. imagem `Dockerfile.migrations` aplica a cadeia; `infra/scripts/verificar-restauracao.sh`
   sobre a cópia da v2 continua verde.

### 2.6 Isolamento (NFR-018, cenário 3)

Teste com A e B: o mesmo e-mail criado nas duas; cada conta só entra na própria empresa;
`GET /accounts/{id}` de A com id de B → 404; perfis e preferências de tema não vazam.

### 2.7 Desempenho (NFR-014)

Teste em `Platform.IntegrationTests/Load` com 5.000 contas sintéticas: primeira página e
buscas variadas, p95 ≤ 1 s.

## 3. US9 — tema (SC-014, cenários 1–6)

1. Sistema escuro (`colorScheme: 'dark'` no Playwright ou SO): tela de entrada escura, sem
   seletor.
2. Entrar com conta “Sistema”: escuro; mudar o esquema do sistema com a página aberta → claro
   sem recarregar.
3. Escolher “Claro”: muda na hora; recarregar com o sistema escuro → nenhum quadro de conteúdo
   autenticado no escuro (o E2E registra `data-tema` e a cor do `<main>` no primeiro quadro
   com o cabeçalho visível).
4. Entrar em outro navegador (contexto novo) → claro.
5. Simular falha no `PUT /me/theme` (D69) → volta ao tema anterior com aviso.
6. axe em todas as telas nos dois temas: zero violação séria ou crítica.
7. CSP: nenhum erro de CSP no console em todo o roteiro; `index.html` sem script ou estilo
   inline.

## 4. US10 — responsivo e kit (SC-015, cenários 1–5)

Para “Meu acesso”, “Contas”, detalhe, criação, “Minha conta” e troca de senha, em 320 px e
1280 px:

1. `document.documentElement.scrollWidth <= clientWidth`;
2. as mesmas informações e ações presentes (lista de nomes acessíveis comparada entre as duas
   larguras);
3. cada ação e cabeçalho principal encontrado uma única vez por `getByRole`;
4. em `/contas` com filtro e busca digitada, mudar de 1280 para 320 px e voltar: filtro,
   texto e página preservados; tabela ↔ cartões;
5. viewport de 640 px com `deviceScaleFactor: 2` (equivalente ao zoom de 200%): todas as
   ações alcançáveis.

## 5. US11 — base compartilhada (SC-017)

1. Ler a ADR 0009.
2. Backend: acrescentar, num branch descartável, `using Platform.Application.Access;` a um
   arquivo de `Platform.Domain/Results` → o teste de arquitetura falha com o arquivo e o
   namespace.
3. Frontend: importar `@/api/ClienteApi` em `src/components/ui/Botao.tsx` → `npm run lint` e
   o teste de importações falham; importar `@modules/<id>/screens/...` de outro módulo → falha
   (regra existente).
4. Os testes de arquitetura têm casos negativos próprios (fixtures) e rodam no CI.

## 6. Decisões técnicas de frontend (FR-071–FR-076)

| Item | Como conferir |
|---|---|
| FR-071 | `npm run tipos:verificar` verde; alterar um esquema do `openapi.json` sem regenerar → falha |
| FR-072 | testes de `consultasContas` (fábrica de chaves, seletores) e da tela (paginação sem piscar; mutação invalida só `['foundation','accounts','lista']`) |
| FR-073 | tabela de estado na revisão da ADR 0006; filtros só no endereço (teste de normalização) |
| FR-074 | formulários de criação, troca de senha e reativação com erros por campo do servidor; lint recusa `import { z } from 'zod'` |
| FR-075 | revisão da ADR 0006 §3 com a avaliação; lint recusa `@base-ui/react` raiz, `select` e `scroll-area`; E2E sem erro de CSP |
| FR-076 | specs E2E de contas usando `e2e/support/falhasApi.ts` (503, 429, 409) |

## 7. Regressão (SC-020)

Quickstart da 001 §6, §7.1, §10–§12 e §14 pelo CI e pelos E2E existentes, com o preparo de
acesso ajustado. Publicação na homologação (A e B) segue o guia atualizado (operations §6),
fora do escopo deste quickstart.

## 8. Evidências a registrar no checkpoint de cada bloco (tasks.md)

Comandos executados e resultado; tamanho do JS inicial; versão do contrato promovido; o que
não foi executado e por quê (regra de validação incremental do repositório).
