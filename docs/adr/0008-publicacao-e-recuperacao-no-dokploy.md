# ADR 0008: Publicação e recuperação no Dokploy

**Data**: 2026-12-03
**Status**: aceita (2026-12-04, mantenedor, gate S0 — T228 em
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)), junto com G41–G45 (aceitas em 2026-12-03);
**revisada em 2026-12-07** com o resultado da Phase 32 ([revisão](#revisão-de-2026-12-07-phase-32)).
**Contexto**: [plano L4](../../specs/001-fullstack-foundation/plan.md),
[research D40–D51](../../specs/001-fullstack-foundation/research.md#revisão-l4--2026-12-01),
[data-model §10](../../specs/001-fullstack-foundation/data-model.md#10-l4--publicação-recuperação-e-primeira-migration-incremental),
[operations §10](../../specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador),
[quickstart §13–§18](../../specs/001-fullstack-foundation/quickstart.md#13-l4--pré-requisitos-fornecidos-pelo-mantenedor),
[ADR 0001](0001-single-tenant-per-deploy.md),
[ADR 0002](0002-sessoes-e-operacao-acesso-local.md),
[preparação do ambiente](../operacao/preparacao-ambiente.md).

## Contexto

A L4 (US7) publica a fundação na homologação (`a.hml.<domínio>`, `b.hml.<domínio>`) numa
VPS com Dokploy e precisa provar que cada empresa pode ser atualizada e recuperada sozinha
(FR-015, FR-029–FR-033, NFR-009, NFR-012, SC-007). Até a L3, a stack só rodava localmente:

- o `infra/compose.yaml` usa `build:` e bind mount do `init-db.sh`, mas a VPS só pode baixar
  imagens prontas (FR-030);
- a imagem de migrations roda `dotnet ef database update` sem `--no-build` (compilaria na VPS);
- o limite de login particiona por IP e, atrás do Traefik, sem proxy confiável, viraria
  global para a empresa;
- não existe forma de revogar todas as sessões nem de registrar a revisão de acesso depois
  de restaurar uma cópia (a D11 falava em “renovar epoch”, que não existe no código);
- o owner das migrations é `NOCREATEROLE`, então a primeira migration incremental não pode
  criar o grupo do agendador;
- o backup de Compose do Dokploy grava sem ACL e sem dono, e a restauração dele sobrescreve
  com `--clean` o banco indicado, sem conferir de quem é a cópia;
- o Dokploy não notifica falha de Schedule Job, e a NFR-009 exige aviso sem consulta
  manual ao log.

Os fatos do Dokploy foram conferidos em 2026-12-01 na documentação e no código-fonte da
**v0.31.7** (mínimo v0.31.6, que faz login no registro antes do deploy de Compose). Onde a
documentação não confirma, a decisão traz um “verificar” resolvido na Phase 32.

## Decisão

### 1. Topologia: um Compose Raw por empresa (D40)

- Cada empresa é um serviço **Docker Compose** próprio no Dokploy (`bps-hml-a`,
  `bps-hml-b`), do tipo **Raw**, com o conteúdo de `infra/dokploy/compose.publicacao.yaml`
  **do commit da versão publicada**. O arquivo só usa `image:`, não publica portas e não tem
  bind mount.
- Serviços: `postgres` (`bps-postgres`, volume nomeado, `mem_limit` 384m), `api` (`bps-api`,
  `Production`, `mem_limit` 512m, certificado de proteção de dados por *file mount*),
  `agendador` (v2, ativo e ocioso), `migrations` e `operations` (por profile, só sob demanda).
- **Isolated Deployments** ligado: a rede do Compose contém só o Traefik e os containers da
  empresa.
- Domínio pela aba **Domains** do serviço `api`, HTTPS por Let's Encrypt e redirecionamento
  HTTP → HTTPS feitos pelo Traefik.
- Variáveis na aba Environment, mapeadas serviço a serviço por `${VAR}`. A versão em execução
  é a variável `VERSAO_IMAGEM`.
- Comandos pontuais (migrations e operador) rodam por SSH no diretório do Compose, com
  `docker compose -p <appName> --env-file .env run --rm <serviço> …`.

### 2. Imagens validadas no CI e registro privado (D41, D42; G42)

- Workflow novo `publicacao-imagens.yml`, disparado por `push` em `main` e por
  `workflow_dispatch`, **chama** `backend-ci.yml` e `frontend-ci.yml` por `workflow_call`
  e só publica com os dois verdes. Os dois CIs perdem o gatilho `push: main` próprio e
  mantêm `pull_request`.
- Quatro imagens no **GHCR privado** (`bps-api`, `bps-migrations`, `bps-operations`,
  `bps-postgres`) com a mesma tag `sha-<12 hex do commit>` e rótulo
  `org.opencontainers.image.revision`. Sem tag `latest`. Login com `GITHUB_TOKEN`, sem
  action nova.
- A versão vai para `Publicacao__VersaoImagem` e aparece **só** no log de inicialização
  (`EventId 1003 AplicacaoIniciada`), nunca em resposta HTTP (NFR-012).
- O Dokploy lê o registro com um token clássico só com `read:packages`.
- Migrations com a imagem `bps-migrations` já compilada:
  `dotnet ef database update --no-build --configuration Release …`. Preflight e factory de
  design inalterados. Nada compila na VPS.

### 3. Cabeçalhos e proxy confiável (D44, D45; G44)

- A API emite, fora de `Development`, `Strict-Transport-Security: max-age=31536000` (sem
  `includeSubDomains`, sem `preload`) em **toda** resposta, sem depender de
  `X-Forwarded-Proto`; com `Publicacao:NaoIndexar=true`, também `X-Robots-Tag: noindex,
  nofollow`. O Traefik só faz TLS e o redirecionamento.
- `CabecalhosEncaminhados:ProxiesConfiaveis` passa a aceitar **CIDR** e recebe a sub-rede
  da rede isolada da empresa (`REDE_PROXY_CIDR`), para que o limite de 5 logins/min continue
  por cliente mesmo com o IP do Traefik mudando ao reiniciar.

### 4. Atualização por empresa com pausa curta e dois caminhos de recuperação (D46)

Uma empresa de cada vez; as demais não param:

1. Sem parar nada: conferir a cópia diária mais recente e executar o passo privilegiado
   (§7) quando a versão nova exigir.
2. **Pausa**: `docker stop` da `api` da empresa.
3. Cópia **pré-atualização** (“Run manual backup”) e conferência do objeto no bucket.
4. Migration com a imagem nova.
5. `VERSAO_IMAGEM=<nova>` e Deploy; `/health/ready` e log `AplicacaoIniciada`. Fim da pausa,
   registrada.

Recuperação, sem migration reversa e sem `Down`:

- **(a) migration falhou**: a transação do EF desfaz tudo; religar a `api` antiga e
  conferir o histórico de migrations inalterado.
- **(b) versão nova falhou depois da migration**: `VERSAO_IMAGEM` volta à tag anterior e o
  banco é **substituído** pela cópia pré-atualização pelo procedimento do §6 (instalação
  inativa, revogar, revisar, reativar). A perda fica limitada ao que foi gravado depois
  da cópia pré-atualização.

Na L4, (a) é provocado em B (migration antes do passo privilegiado) e (b) em A
(configuração inválida só na versão nova).

### 5. Comandos de liberação após restauração (D47; G41, G45)

Dois comandos novos no host operacional, **já na v1**, só para o papel operador e só com
`EstadoTenant=Inativo`:

- `sessao revogar-todas`: revoga toda sessão não revogada numa transação com o registro
  `RevogarTodasSessoes`;
- `acesso revisar`: negado (`SESSOES_NAO_REVOGADAS`) enquanto houver sessão válida; senão
  lista contas e concessões e grava `RevisarAcesso`. É a **única** saída do host com email e
  nome, exibida só no stdout do terminal do operador; nada disso vai para o registro no
  banco nem para stderr (exceção à regra da operations §5).

Reativar é mudar `EstadoTenant=Ativo` no Dokploy e fazer Deploy, depois da revisão.

Para isso a migration inicial é **regenerada pela última vez** na v1 (o CHECK de
`TipoOperacao` ganha os dois tipos), antes da primeira publicação com dados, e fica
**congelada** por teste de hash (data-model §10.6). A primeira migration incremental continua
sendo `PermissoesAgendadorSessoes` (v2), como exige o FR-015.

### 6. Cópias no R2 e restauração validada (D48, D49)

**Cópias**: backup **nativo de Compose** do Dokploy (serviço `postgres`, usuário
`<banco>_owner`, `pg_dump -Fc --no-acl --no-owner | gzip`). Por empresa, um **bucket R2
privado**, um **token restrito a esse bucket** e uma **Destination** própria. Três rotinas
por empresa:

| Rotina | Prefixo | Cron (UTC) | Mantém |
|---|---|---|---|
| diária | `diaria` | `0 6 * * *` | 7 |
| semanal | `semanal` | `30 6 * * 0` | 4 |
| pré-atualização | `pre-atualizacao` | só por “Run manual backup” | 3 |

Segunda barreira: regras de ciclo de vida do R2 por prefixo (9, 35 e 35 dias). Key ring e
certificado de proteção de dados não entram na cópia (FR-031).

**Restauração**: nunca aponta para o banco em uso. Três scripts da imagem `bps-postgres`,
executados como superusuário dentro do container PostgreSQL de destino:

1. `bps-preparar-restauracao.sh` cria `<banco>_restauracao` vazio, de dono `<banco>_owner`.
2. A restauração do Dokploy grava a cópia da **mesma empresa** nesse banco de preparo.
3. `bps-promover-restauracao.sh <IdTenant> <IdAmbiente> [--substituir]` lê o marcador
   `foundation.identidade_banco`. Se ele diverge, apaga o preparo e sai com
   `ALVO_DIVERGENTE`, sem tocar no destino. Se confere, renomeia o banco atual para
   `<banco>_anterior_<UTC>`, promove o preparo e **reaplica os privilégios** da versão
   (`bps-reaplicar-privilegios.sql`), porque a cópia vem sem ACL.

Depois: migrations da versão em execução, `api` com `EstadoTenant=Inativo`, revogar →
revisar → conferir → reativar (§5). O **ensaio** usa um Compose separado
(`bps-hml-<x>-ensaio`, domínio `ensaio-<x>.hml.<domínio>`), com contas sintéticas
`antes-<data>`/`depois-<data>` para provar o ponto de recuperação e a “impressão” da outra
empresa igual antes e depois. `infra/scripts/verificar-restauracao.sh` no Backend CI repete
o caminho com o mesmo comando do Dokploy e compara os privilégios com um banco recém-migrado.

### 7. Agendador da limpeza de sessões (D43, D50)

- Grupo `<banco>_agendador` e login exclusivo criados por **passo privilegiado**,
  `bps-preparar-agendador.sh` (na imagem `bps-postgres` desde a v1), como superusuário
  **dentro do container PostgreSQL da empresa**, **antes** da migration e da pausa. A senha
  vem pela entrada padrão; o script é idempotente e recusa login técnico, de operador ou
  membro de `<banco>_operador`.
- A migration `PermissoesAgendadorSessoes` (v2) **não cria roles**: só concede privilégios e
  falha (`RAISE EXCEPTION`, transação desfeita) se o grupo não existir. O owner continua
  `NOCREATEROLE`.
- **Schedule Job** do Dokploy do tipo Compose no serviço `agendador` (sempre ativo, ocioso),
  cron `0 7 * * 1` (UTC), executando `sessao limpar`. O container recebe só as credenciais
  do agendador. O verificador aceita o grupo do agendador **somente** em `sessao limpar` e
  grava `PapelExecutor = Agendador`.

### 8. Avisos de falha no Telegram (D51; G43)

- Canal do mantenedor = **bot do Telegram** em chat privado.
- Cópias: notificação nativa do Dokploy “Database Backup” (sucesso e erro).
- Limpeza agendada: como o Dokploy não notifica falha de job, o próprio
  `Platform.Operations`, no papel agendador e com resultado diferente de `sucesso`, envia por
  `HttpClient` (sem pacote novo) uma mensagem fixa com código do resultado, `IdTenant` e
  `idOperacao`, sem segredo, email, nome ou mensagem de exceção. A configuração
  (`AvisoFalha:TokenBotTelegram`, `AvisoFalha:IdChatTelegram`) existe só no container
  `agendador`. Falha no envio vai para stderr sem mudar o código de saída.

### 9. Fora desta decisão

- Produção: a L4 publica só a homologação, com dados sintéticos.
- Secrets Provider do Dokploy, cifragem do arquivo de cópia e serviço externo de “dead man’s
  switch”: reavaliar no produto derivado.
- `dotnet ef migrations bundle`: reavaliar quando a imagem de migrations pesar (D42).

## Alternativas consideradas

- **Compose pelo provedor Git**: o arquivo seguiria o `main`, não a versão publicada, e
  exigiria credencial do repositório na VPS. Rejeitado (D40).
- **Serviço “Database” do Dokploy para o PostgreSQL**: tira o banco do Compose da empresa e
  muda o modelo de roles do `init-db.sh`. Rejeitado (D40).
- **Um Compose com as duas empresas**: viola a ADR 0001. Rejeitado.
- **`workflow_run` dos CIs**: commits que acionam só um dos dois CIs não provariam todos os
  checks. Rejeitado (D41).
- **Build na VPS ou deploy automático pela API do Dokploy**: proibido pela spec e caro em
  RAM; a atualização é empresa a empresa e com cópia antes. Rejeitado (D41).
- **HSTS por label do Traefik ou `UseHsts()`**: sem teste automatizado / só emite em
  requisição HTTPS, que a API não vê. Rejeitado (D44).
- **Confiar na sub-rede da `dokploy-network`**: compartilhada por todas as empresas.
  Rejeitado (D45).
- **Rollback por `Down` ou blue/green no mesmo banco**: proibidos pela spec. Rejeitado (D46).
- **Revogar sessões conta a conta, SQL direto ou epoch de acesso**: lento, sem auditoria ou
  inexistente no código. Rejeitado (D47).
- **Tipos de operação novos só na v2**: a recuperação (b) volta para a v1, que ficaria sem os
  comandos de liberação. Rejeitado (G41).
- **Script próprio de `pg_dump` + `rclone` ou backup de volume**: mais código a manter / cópia
  física que exige parar o container. Rejeitado (D48).
- **Restaurar direto no banco de destino**: o `--clean` apagaria dados antes de validar a
  cópia. Rejeitado (D49).
- **`CREATEROLE` no owner ou superusuário no container de migrations**: amplia o privilégio
  de toda migration futura. Rejeitado (D43).
- **Job “Server” com `docker compose run`, cron no host ou `IHostedService` na API**: expõe o
  socket Docker / fica fora do painel / proibido pelo FR-033. Rejeitado (D50).
- **E-mail, `curl` na imagem ou serviço externo para o aviso**: exige SMTP / amplia a imagem
  / acrescenta terceiro. Rejeitado (D51).

## Consequências

- Cada empresa é publicada, atualizada, copiada e restaurada sozinha, com bucket, token,
  Destination, rede, job e login do agendador próprios.
- A “versão validada” do FR-030 passa a ser verificável: imagem `sha-<12>` de um commit da
  `main` com os dois CIs verdes na mesma execução.
- **Mudanças na L1–L3 já entregue** (decididas neste gate): última regeneração da migration
  inicial e congelamento (G41); CIs como workflows reutilizáveis sem `push: main` (G42);
  egress HTTP do host operacional, só no container `agendador` (G43); CIDR em
  `ProxiesConfiaveis` (G44); email e nome no stdout de `acesso revisar` (G45). Bancos locais
  precisam ser recriados uma última vez, como na L2.1/L3.
- Novos serviços externos: GHCR, Cloudflare R2 e Telegram (Constituição X; necessidade e
  alternativas em D41, D48 e D51).
- Novos artefatos: imagem `bps-postgres` com quatro scripts privilegiados, Compose de
  publicação, workflow de imagens, `verificar-restauracao.sh` e os guias de
  `docs/operacao/`.
- A lista de GRANTs de `bps-reaplicar-privilegios.sql` passa a acompanhar cada migration que
  muda privilégios, no mesmo PR, com o teste do CI como guarda.

### Riscos aceitos

| Risco | Mitigação |
|---|---|
| A restauração do Dokploy sobrescreve com `--clean` o banco indicado | Sempre `<banco>_restauracao`; promoção só depois de validar o marcador; o guia destaca o campo. |
| A cópia vem sem ACL e sem dono | Reaplicação de privilégios na promoção; CI compara com banco recém-migrado. |
| Token do R2 sem permissão de apagar faz a retenção falhar | Verificar list/delete na Phase 32; ciclo de vida do R2 como segunda barreira. |
| Segredo no texto da notificação de backup do Dokploy | Falha provocada conferida na Phase 32; canal privado; se vazar, trocar o token e reavaliar o canal. |
| Job agendado sem aviso quando o container `agendador` não existe | `restart: unless-stopped`; conferência do serviço a cada deploy; “dead man’s switch” avaliado para produção. |
| `.env` do Dokploy em texto plano no host | Acesso SSH e painel só do mantenedor; segredos também no registro fora da VPS. |
| Sub-rede da rede isolada mudar | Verificação do limite de login por cliente após cada deploy; sub-rede registrada. |
| Cópia não cifrada pelo Dokploy | R2 cifra em repouso; aceito com dados sintéticos na homologação. |
| Imagem de migrations grande (SDK, ~1 GB) | Baixada uma vez por versão; bundle reavaliado depois. |

## Pontos para o aceite (gate S0)

| # | Ponto | Proposta | Decisão do mantenedor |
|---|---|---|---|
| ADR | Esta ADR (D40–D51) | aceitar | **aceita** (2026-12-04) |
| G41 | Última regeneração da migration inicial na v1, depois congelada | aceitar | **aceita** (2026-12-03): regenerar é permitido até a primeira versão oficial, que é a v1 publicada na homologação; depois dela, congelada |
| G42 | CIs chamados por `publicacao-imagens.yml` (`workflow_call`), sem `push: main` próprio | aceitar | **aceita** (2026-12-03), inclusive para commit só de frontend: a interface vai na imagem da API, então ele também gera imagens novas e roda os dois CIs |
| G43 | Aviso de falha da limpeza pelo próprio host operacional ao Telegram | aceitar | **aceita** (2026-12-03) |
| G44 | `ProxiesConfiaveis` aceita CIDR | aceitar | **aceita** (2026-12-03) |
| G45 | `acesso revisar` imprime email e nome só no terminal do operador | aceitar | **aceita** (2026-12-03) |

Ajustes que mudem o desenho voltam a plan, research, data-model e operations antes da
Phase 31.

## Verificação

- **Phase 31 (v1)**: testes de contrato dos cabeçalhos nas três combinações; log
  `AplicacaoIniciada`; CIDR; comandos de liberação (`INSTALACAO_ATIVA`,
  `SESSOES_NAO_REVOGADAS`); congelamento da migration inicial; `verificar-restauracao.sh`
  verde; imagens `sha-…` publicadas pela `main`.
- **Phase 32**: A e B publicados (§15), cópias e aviso de falha de cópia, ensaio de
  restauração de cada empresa (§16) e itens “verificar” conferidos.
- **Phase 33 (v2)**: migration incremental validada em banco novo, na atualização da versão
  publicada e na falha sem o grupo do agendador; papel agendador; aviso com servidor HTTP
  falso.
- **Phase 34**: caminho (a) em B e (b) em A, com pausa registrada; jobs semanais; aviso de
  falha da limpeza provocado (§17).

## Revisão de 2026-12-07 (Phase 32)

A primeira publicação (A e B com a v1 `sha-50430717bff0`), as cópias e os dois ensaios de
restauração confirmaram o desenho: cada empresa foi publicada, copiada e restaurada sozinha, a
promoção com a identidade errada foi recusada nos dois ensaios e a outra empresa ficou intacta.
O ensaio de B levou ≈ 49 min (RTO: 4 h). Os itens “verificar” foram conferidos, e as
divergências abaixo foram aceitas pelo mantenedor em 2026-12-07. O texto das decisões acima
fica como foi aceito; [D40–D51](../../specs/001-fullstack-foundation/research.md#d40--topologia-de-publicação-no-dokploy-homologação)
e os [guias de operação](../operacao/) já trazem a forma revista. Detalhes e evidências: registros
do checkpoint P2 em [tasks.md](../../specs/001-fullstack-foundation/tasks.md).

| Ponto (seção) | Desenho aceito | Comprovado na Phase 32 |
|---|---|---|
| Certificado (§1) | *file mount* do Dokploy | `secrets:` lidos de `../files/`, gerados por SSH (decidido na Phase 31: o `.pfx` é binário); o Deploy preserva a pasta |
| Rede (§1, §3) | Isolated Deployments ligado | Marcado *Deprecated* no Dokploy v0.31.7, mas funciona **se ligado antes do primeiro Deploy** (rede `<appName>`, Traefik conectado pelo Dokploy). Ligado depois, a `api` fica na `dokploy-network`: caminho manual (`network connect` + Detach), não declarativo. A empresa A usa o caminho manual; aceito porque A e B de homologação serão excluídas antes da produção |
| Proxy confiável (§3) | `REDE_PROXY_CIDR` para o limite de login por cliente | Também **obrigatório para a interface**: vazio, o login falha com 500 no token antiforgery (causa exata não confirmada no código) |
| Registro (§2) | Token `read:packages`; pacotes privados | `read:packages` basta. Os pacotes **nasceram públicos** e foram trocados à mão. O Deploy só baixa `postgres` e `api`; as imagens dos profiles são baixadas por SSH com login temporário e `logout`, antes de cada migration, conta ou restauração (podem sumir do cache) |
| Cópias (§6) | `<prefixo>/<appName>/…`; regras do R2 por `diaria/`, `semanal/`, `pre-atualizacao/` | Caminho real `<appName>_postgres/<prefixo>/<timestamp>.sql.gz`; as regras precisam do prefixo com o `appName`, criadas depois do Compose e refeitas se ele mudar. Formulário sem senha (`trust`). O Test da Destination só lista; o list/delete e o isolamento entre buckets são provados por `infra/scripts/sonda-r2.sh` |
| Restauração (§6) | Restore do Dokploy no banco de preparo | O Dokploy só restaura arquivo da **pasta do próprio serviço**: no ensaio e na reconstrução, o objeto é copiado antes para a pasta do Compose de destino. O owner restaura sem erro de privilégio |
| Liberação (§5) | `acesso revisar` nega enquanto houver sessão válida | Confirmado em B; em A a sessão restaurada já tinha expirado (30 min) e o `revisar` passou. O ensaio passou a fazer a restauração e o `revisar` logo depois do ponto de recuperação |
| Aviso de cópia (§8) | Mensagem do Dokploy sem segredo (verificar) | Sem segredo **e sem causa** (`[command omitted]`); o diagnóstico é feito no Dokploy. Falha provocada com a Secret Access Key inválida (token revogado dispensado pelo mantenedor) |

Riscos aceitos atualizados: “token do R2 sem permissão de apagar” e “segredo no texto da
notificação” deixam de ser hipóteses (sonda aprovada; mensagem sem segredo). Entram dois: a
**dependência do `appName`** nas regras de expiração e na restauração (mitigada pelos guias:
regras e cópia do objeto refeitas na reconstrução) e as **imagens dos profiles fora do cache**
(mitigada pela conferência com `docker images` e pelo login temporário documentado).
