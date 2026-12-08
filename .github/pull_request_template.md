<!--
Template de PR (FR-028; Constituição, "Fluxo de desenvolvimento e resolução de conflitos").
Preencha todas as seções. Não cole segredos, cookies, strings de conexão, senhas ou
dados pessoais reais em nenhuma parte deste PR, inclusive nas evidências.
-->

## Objetivo

<!-- O que muda e por quê. Referencie spec/plan/tasks (ex.: specs/001-.../tasks.md T123). -->

## Riscos

<!-- Riscos de segurança, isolamento entre tenants, integridade de dados, compatibilidade
e operação, com a mitigação de cada um. Escreva "nenhum identificado" só após avaliar. -->

## Testes executados e evidências

<!-- Comandos executados e resultado (SDK de `dotnet --version`, quantidade por suíte,
gates de CI). Evidência é resultado de execução, não a existência de arquivos de teste. -->

- [ ] `dotnet restore backend/Boilerplate.slnx --locked-mode`
- [ ] `dotnet build backend/Boilerplate.slnx --no-restore`
- [ ] `dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore`
- [ ] `dotnet test --solution backend/Boilerplate.slnx --no-restore --minimum-expected-tests 1`

Frontend (quando `frontend/**`, `backend/**` ou `infra/**` mudar; em `frontend/`):

- [ ] `npm ci`, `npm run formatar:verificar`, `npm run lint`, `npm run tipos`
- [ ] `npm run testar` (quantidade de testes)
- [ ] `npm run build` e `npm run orcamento` (bytes gzip do JS inicial / limite de `orcamento.json`)
- [ ] `npm audit --audit-level=high` e `npm run verificar:pastas`
- [ ] E2E: `pwsh ./infra/scripts/preparar-acesso-local.ps1` + `npx playwright test` (quantidade e duração)
- [ ] Outros (Compose, A/B locais, cenários da matriz do quickstart):

## Documentação afetada

<!-- README, quickstart, contracts/operations.md, ADRs, data-model, plan. Liste os arquivos
atualizados ou justifique por que nenhuma documentação muda. -->

## Impacto em contratos/OpenAPI

<!-- Operações, esquemas, códigos de erro ou comandos do host operacional alterados.
Alteração incompatível: consumidores afetados e estratégia de transição (Constituição V).
O contrato promovido (contracts/openapi.json) e /openapi/v1.json entram no mesmo PR dos endpoints. -->

## Orçamento da interface (NFR-013)

<!-- JS inicial antes/depois (bytes gzip de `npm run orcamento`). Se `frontend/orcamento.json`
mudar: o que entrou, por que não pode ser carregado sob demanda, o novo limite e a ADR do
produto que o justifica. Escreva "sem mudança no frontend" quando não houver. -->

## Impacto em módulos

<!-- Módulos incluídos/omitidos em `App.Composition`, ids, permissões (com descrição pt-BR),
contratos publicados/exigidos e versões maiores (operations §9). Mudança incompatível em
`*.Contracts` ou em `foundation.autorizacao`: consumidores afetados e versão maior nova.
Escreva "nenhum" quando não houver. -->

## Impacto em tenants

<!-- Efeito sobre isolamento por instalação, marcador do banco, migrations, roles/grants,
sessões e dados existentes. Migration nova: como foi validada em A e B. -->

## Impacto em publicação

<!-- Efeito sobre as empresas já publicadas (docs/operacao/, ADR 0008, operations §10).
Escreva "nenhum" quando não houver, inclusive quando o PR não gera imagem nova
(só docs/** ou specs/** não disparam publicacao-imagens.yml). -->

- [ ] **Migration incremental**: nome; validada em banco novo e na atualização a partir da versão publicada (testes de atualização, data-model §10.6); a migration inicial **não** foi regenerada (teste de congelamento verde)
- [ ] **Passo privilegiado**: roles, grupos ou logins que a migration exige e que só o superusuário cria (script em `infra/docker/`, ordem no passo 2 de "Atualizar uma empresa")
- [ ] **Privilégios reaplicados**: `bps-reaplicar-privilegios.sql` atualizado junto com os GRANTs das migrations e `verificar-restauracao.sh` verde (privilégios iguais aos de um banco recém-migrado)
- [ ] **Compose e variáveis**: mudanças em `infra/dokploy/compose.publicacao.yaml` e `.env.publicacao.example` (serviço novo, variável obrigatória, credencial) e o que cada empresa precisa mudar na aba Environment
- [ ] **Recuperação**: a versão anterior continua capaz de voltar sozinha (caminhos (a) e (b) de "Atualizar uma empresa") ou a limitação está registrada
- [ ] **Guias**: `publicacao.md`/`recuperacao.md` atualizados com os passos novos

## Dependências novas

<!-- Pacote, versão, motivo, alternativa considerada e ADR/aprovação do mantenedor
(Constituição X). Escreva "nenhuma" quando não houver. -->

| Pacote | Versão | Projeto | Justificativa | ADR/aprovação |
|---|---|---|---|---|
|  |  |  |  |  |

## Critérios de qualidade (Constituição, "Restrições e critérios de qualidade")

<!-- Marque os atendidos com a evidência. Item não aplicável DEVE ter justificativa.
Isolamento entre tenants, proteção de secrets, autorização e integridade de dados não
admitem exceção por prazo. -->

| Critério | Evidência exigida | Status | Evidência ou justificativa de não aplicável |
|---|---|---|---|
| Arquitetura e módulos | Limites documentados, dependências sem ciclos e contratos explícitos. | ☐ atende ☐ N/A |  |
| Stack e tipos | Versões suportadas, builds e verificação de tipos sem erros. | ☐ atende ☐ N/A |  |
| Tenant e autorização | Testes de isolamento e acesso negado para operações afetadas. | ☐ atende ☐ N/A |  |
| Persistência | Integração com PostgreSQL e validação de migrations quando alteradas. | ☐ atende ☐ N/A |  |
| API | OpenAPI atualizado e testes de entradas, respostas e erros afetados. | ☐ atende ☐ N/A |  |
| Segurança | Verificação de secrets, permissões e vulnerabilidades com triagem registrada. | ☐ atende ☐ N/A |  |
| Regressão | Testes proporcionais ao risco e comportamento anterior preservado ou migrado. | ☐ atende ☐ N/A |  |
| Operação | Compose validado quando afetado; evidências de deploy e recuperação antes da produção (`docs/operacao/ensaios-restauracao.md`, checkpoints da L4). | ☐ atende ☐ N/A |  |
| Documentação | Instruções, decisões e contratos afetados atualizados. | ☐ atende ☐ N/A |  |

<!-- Mudança exclusivamente documental dispensa build/testes de aplicação, mas exige revisão
de consistência, links, regras e ausência de placeholders indevidos. -->

## Exceções temporárias

<!-- Somente para regras não críticas: justificativa, riscos, mitigação, responsável,
prazo de validade e tarefa de correção, com aprovação do mantenedor e do revisor.
Escreva "nenhuma" quando não houver. -->
