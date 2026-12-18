# ADR 0002: Sessão revogável e operação de acesso local ao tenant

**Data**: 2026-11-04
**Revisão**: 2026-11-05 — esclarecimentos de sessões e auditoria;
2026-11-08 — prazo de sessão configurável e limpeza auditada (research D21);
2026-11-24 — **Revisão L2.1** (sessão por inatividade + teto absoluto), status próprio na
seção [Revisão L2.1](#revisão-l21-2026-11-24);
2026-11-29 — **Revisão L3 (G32)** (senha por entrada padrão redirecionada), seção
[Revisão L3 (G32)](#revisão-l3-g32);
2026-12-17 — **Revisão L5** (administração de contas também pela interface), status
próprio na seção [Revisão L5 (2026-12)](#revisão-l5-2026-12).
**Status**: aceito (2026-11-12, mantenedor) para o texto original; Revisão L2.1
**aceita** (2026-11-24, mantenedor); Revisão L5 **aceita** (2026-12-17, mantenedor, gate T0). Implementado nas Paradas L2-2 (sessão HTTP) e
L2-3 (host operacional e `sessao limpar`), com evidências no checkpoint da Phase 18 de
[tasks.md](../../specs/001-fullstack-foundation/tasks.md).
**Contexto**: [plano L2](../../specs/001-fullstack-foundation/plan.md),
[pesquisa](../../specs/001-fullstack-foundation/research.md),
[ADR 0001](0001-single-tenant-per-deploy.md).

## Contexto

A L1 entregou contas/permissões, marcador de banco e migrations por instalação.
FR-005 a FR-008 e FR-033 agora exigem autenticação HTTP, revogação na próxima
operação e manutenção restrita de contas, sem interface administrativa.
Um cookie sem estado não impede replay após logout; um procedimento que altera
senha diretamente por SQL ignora os mecanismos Identity e não prova autorização.

## Decisão

- Usar cookies/antiforgery/Data Protection nativos ASP.NET Core e `ITicketStore`
  com sessão no PostgreSQL exclusivo da instalação, ticket protegido e referência
  tenant/epoch/sessão protegida no cookie.
- Validar conta, lockout, stamp, epoch, prazo e concessões atuais a cada operação.
  Expiração absoluta (padrão 30 minutos, configurável de 5 a 480 e fixada na
  emissão), sem sliding expiration, refresh ou cache de
  autorização. Renew nunca recria sessão revogada nem estende sua validade.
  Bloqueio por tentativas inválidas revoga todas as sessões da conta; seu término
  exige novo login, sem restaurar sessões antigas.
- Logout só confirma após commit da revogação. Login gera nova referência;
  mudança de credencial/desativação exige novo login e não afeta outros clientes.
  Instalação inativa não bloqueia obter CSRF e encerrar a própria sessão ainda
  válida; essa exceção não libera consultas de dados.
  Reativação da instalação permite retomar sessões ainda válidas/não revogadas;
  inativação não revoga automaticamente, pausa prazo ou estende expiração.
  Sessões em dispositivos distintos são independentes: login/logout só rotacionam/
  encerram a sessão corrente; reset/desativação/lockout/revogação operacional
  encerram todas as sessões da conta.
- Manter key rings/volumes/nomes lógicos isolados por aplicação, ambiente e tenant;
  certificado externo em produção, HTTPS e CSRF explícito para JSON mutável.
- Adicionar host pontual `Platform.Operations`, fora da imagem API, com autorização
  operacional por credencial PostgreSQL local distinta e ACL do ambiente.
  Ele reutiliza casos de uso/Identity e não abre porta HTTP. Também remove sessões
  encerradas além da retenção (`sessao limpar`, padrão 30 dias), com um registro
  imutável por execução atribuído ao operador; a API não tem job de limpeza.
  Cada operador utiliza login individual não compartilhado; auditoria grava
  identidade autenticada e correlação, não um nome declarado no comando.
- Adicionar auditoria local persistida; operação e registro de sucesso são atômicos.
  Falha de auditoria impede sucesso. Não registrar senha/hash/ticket/conexão.
  Contas, permissões e sessões compartilham base auditável de criação/última
  alteração e correlação; histórico operacional é imutável e separado.
  `EntidadeAuditavel` serve às entidades próprias; usuário Identity mantém
  sua herança e implementa `IEntidadeAuditavel`. Autoria vem do contexto verificado,
  não da entrada.
  Preenchimento central por `IContextoOperacao` + `InterceptadorAuditoria`, só com
  alterações rastreadas (sem `ExecuteUpdate`/`ExecuteDelete` nessas entidades) e
  instante único do `TimeProvider` por operação; detalhes em research D19.
- Construção do zero: o esquema nasce de uma migration inicial única com o modelo
  completo e as convenções da Constituição 2.2.0 (PK `Id<Entidade>`, FK
  `FkId<Entidade>`, constraints `pk_/fk_/ix_/uq_/ck_`); bancos locais são criados
  do zero. Separação efetiva runtime/operador/owner é
  pré-requisito, não garantia inferida dos nomes de variáveis do Compose.
  Runtime exige cadeia de migrations conhecida completa; tooling aceita seu
  prefixo válido, sem IDs desconhecidos. Development HTTP em Docker só é
  publicado no loopback do host, sem exigir endereço loopback do gateway interno.

## Alternativas consideradas

JWT autossuficiente, cookie sem store ou validação periódica de stamp não entregam
a revogação exigida. Redis/provedor externo ampliam infraestrutura sem necessidade.
Painel/API administrativa ampliam superfície e escopo; SQL manual para usuários ou
owner rotineiro enfraquecem invariantes/privilégios. Seed padrão cria credencial
distribuída e não substitui bootstrap autorizado.

## Consequências

Há leitura de sessão/estado e permissão por operação, além de uma migration e um
executável operacional mínimo. Isso exige testes reais de concorrência, de banco
novo/reaplicação e de rejeição de histórico desconhecido, gestão de chaves e
separação de credenciais em bancos criados do zero. Toda criação e alteração tem
autoria e data reais. Depois da primeira publicação, mudanças de esquema passam a
ser aditivas.
Não há tecnologia nova, identidade central ou framework administrativo.
Escala horizontal, recuperação/backup de produção e frontend continuam decisões
dos incrementos posteriores; sessões e contas já devem permanecer locais e isoladas.

## Verificação

[Quickstart](../../specs/001-fullstack-foundation/quickstart.md): SC-002/003/005,
regressão SC-009, CSRF, replay, Renew/logout concorrente, runtime sem DDL,
operação sem autorização, auditoria atômica e restart com key ring persistente.
Este ADR não afirma que essas provas já foram executadas.

## Revisão L2.1 (2026-11-24)

**Status**: aceita (gate R0, T135 de
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)).
**Aceite**: 2026-11-24, mantenedor (inclui a ordem de filtros G31).
**Origem**: FR-006 e SC-002 revisados (clarificações de 2026-11-23 e 2026-11-24);
research D31, D32, D33, D37 e decisão G31 de tasks.md.
**Substitui** no texto acima: "Expiração absoluta (padrão 30 minutos, configurável de 5
a 480 e fixada na emissão), sem sliding expiration" e, na limpeza, o critério de
sessão vencida. As demais decisões permanecem.

### Contexto

A expiração absoluta única encerra sessões em uso ativo ou mantém sessões ociosas por
tempo demais. A spec passou a exigir expiração pelo que ocorrer primeiro entre
inatividade e teto absoluto, renovação só por requisição autenticada aceita e motivo
da negação investigável sem ser revelado ao cliente.

### Decisão

- **Expiração efetiva** = `min(UltimoUsoEm + JanelaInatividadeMinutos, TetoAbsolutoEm)`,
  verificada no servidor a cada requisição com o `TimeProvider`; sessão expirada nunca
  volta a autorizar e não é revogada por expirar (D31).
- **Configuração**: `Sessao:InatividadeMinutos` (inteiro 5–240, padrão 30) e
  `Sessao:TetoAbsolutoMinutos` (inteiro 30–720, padrão 600), ausente ou vazio = padrão;
  fora da faixa, não inteiro ou inatividade maior que o teto impedem a inicialização com
  diagnóstico seguro. A chave obsoleta `Sessao:PrazoAbsolutoMinutos` **com valor** impede
  a inicialização, com diagnóstico que indica as chaves novas; vazia é tratada como
  ausente. Não há mudança silenciosa de política.
- **Fixado na emissão**: `TetoAbsolutoEm`, `JanelaInatividadeMinutos` e
  `UltimoUsoEm = CriadoEm` gravados no login; mudar a configuração não altera sessões
  emitidas. Cookie `Expires` e ticket `ExpiresUtc` = `TetoAbsolutoEm`;
  `SlidingExpiration = false`; sem remember-me ou refresh.
- **Registro de uso** (D33): só requisição autenticada aceita renova a inatividade, nunca
  o teto. `UltimoUsoEm` é gravado no máximo 1 vez por minuto por sessão
  (`IntervaloMinimoRegistroUso` = 60 s, não configurável), por entidade rastreada com
  `Versao` esperada; conflito descartado; falha de banco → 503 sem executar o handler.
  A negação por inatividade pode antecipar-se em até 60 s, nunca atrasar (tolerância a
  favor da segurança). Nenhum `Set-Cookie` em requisições normais. Login, logout,
  antiforgery, `/tenant`, health, OpenAPI e arquivos da interface não renovam;
  revalidações da interface por evento (`GET /me`) renovam.
- **Ordem de filtros (G31)**: estado da instalação e permissão passam a filtros de
  endpoint executados depois da autenticação/autorização de recurso próprio e antes do
  registro de uso: autorização → `FiltroInstalacaoAtiva` → `FiltroExigirPermissao`
  (quando exigida) → `FiltroRegistroUsoSessao` → handler. Assim 403/409 nunca renovam. Os
  casos de uso mantêm as mesmas verificações (defesa em profundidade, mesma resposta).
- **Revogações** (logout, troca no login, reset, desativação, bloqueio, revogação
  operacional) repetem até 3 vezes quando o conflito de `Versao` vem só do registro de
  uso; disputa real mantém a regra original (login 409 `SESSION_CONFLICT`); esgotado →
  503 sem confirmar. O registro de uso nunca reativa sessão revogada.
- **Motivo da negação só no log** (D37): resposta 401 `AUTH_REQUIRED` idêntica para
  `Inatividade`, `TetoAbsoluto`, `Revogada`, `Invalida` e `Ausente`; o backend registra
  `EventId 1002 SessaoNegada` (`Information`) com motivo, `TraceId` e `IdOperacao`, sem id
  de sessão/conta, ticket, cookie, email ou IP.
- **Limpeza**: `sessao limpar` elegível por `RevogadaEm < corte` ou expiração efetiva
  `< corte`, com pré-filtro indexado `UltimoUsoEm < corte` e `corte` como parâmetro;
  demais regras inalteradas (retenção, registro por execução, delete rastreado).
- **Migration** (D32): como nenhuma versão foi publicada (FR-015, clarificação
  2026-11-24), a migration inicial única é **regenerada** com as colunas, os CHECKs
  `ck_sessoes_autenticacao_teto`, `…_janela_inatividade`, `…_ultimo_uso` e os índices
  revisados, preservando o bloco de GRANTs; bancos locais/CI são recriados do zero e
  bancos com o histórico anterior são recusados como histórico desconhecido. A partir
  da primeira publicação (L4), só migrations incrementais.

### Alternativas consideradas

`SlidingExpiration` do handler de cookie: não respeita o teto, renova em requisições
negadas e emite `Set-Cookie`. Gravar uso em toda requisição: dobra escritas e gera
conflitos de `Versao` com requisições paralelas e revogações. Migration incremental:
cria caminho de upgrade para um estado nunca publicado. Revelar o motivo da negação ao
cliente: ajuda enumeração e não é necessário para a interface.

### Consequências

Uma escrita de sessão por minuto em uso ativo e três colunas/CHECKs a mais. Imprecisão
de até 60 s na inatividade, documentada e testada. Produtos derivados com a chave antiga
precisam migrar a configuração antes de iniciar. Bancos locais precisam ser recriados.

### Verificação

Matriz da [quickstart §7.1](../../specs/001-fullstack-foundation/quickstart.md) com
relógio controlado (fronteiras 29:59/30:00 e 599:59/600:00, faixas 4/5, 240/241, 29/30,
720/721, negadas não renovam, fixado na emissão, concorrência, motivo no log) e regressão
da §6 — tasks T137–T169. Esta revisão não afirma que essas provas já foram executadas.

## Revisão L3 (G32)

**Status**: aceita (gate Q0, T172 de
[tasks.md](../../specs/001-fullstack-foundation/tasks.md); decisão G32).
**Aceite**: 2026-11-25, mantenedor. Implementada na T209.
**Origem**: roteiro automatizado do SC-001/E2E (research D30), que cria as contas pelo
host operacional sem TTY. Não altera a [Revisão L2.1](#revisão-l21-2026-11-24).

### Contexto

`conta criar` e `conta redefinir-senha` liam a senha só com `Console.ReadKey` (prompt sem
eco), que falha com a entrada padrão redirecionada. O roteiro do quickstart precisa criar
contas sintéticas sem terminal interativo, pelo mesmo caminho do operador.

### Decisão

- **Mudança de superfície de segurança**: com `Console.IsInputRedirected`, o leitor lê
  **duas linhas da entrada padrão** (senha e confirmação), que precisam ser não vazias e
  idênticas. Não escreve prompt nem a senha em stdout/stderr.
- Em terminal interativo, o prompt sem eco continua como antes.
- Sem TTY e sem entrada redirecionada, a leitura falha de forma segura, sem alternativa.
- Argumento de linha de comando, variável de ambiente e arquivo **continuam proibidos**.
  O roteiro gera senhas sintéticas em memória e as envia por pipe, sem imprimi-las.

### Alternativas consideradas

Criar as contas do E2E por fixture de banco: o roteiro deixaria de ser o mesmo do
quickstart e ignoraria o Identity e a auditoria. Senha por variável de ambiente ou
argumento: exposta em `docker inspect`, histórico do shell e lista de processos.

### Consequências

Quem tem acesso à entrada padrão do processo fornece a senha, o mesmo limite de confiança
do terminal interativo. Um pipe vazio ou com uma linha só falha antes de qualquer mutação.

### Verificação

`backend/tests/Platform.UnitTests/Operations/TestesLeitorSenhaConsole.cs`: entrada
redirecionada válida (inclusive `\r\n`), confirmação divergente, entrada vazia ou
incompleta, nada da senha no erro padrão, prompt sem eco no modo interativo e falha segura
sem terminal. O roteiro `infra/scripts/preparar-acesso-local.ps1` (T210) usa o pipe.

## Revisão L5 (2026-12)

**Status**: aceita (2026-12-17, mantenedor, gate T0 — T274 de
[tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md)).
**Origem**: FR-056 da [spec da 002](../../specs/002-administracao-contas-interface/spec.md);
research [D57–D59, D61, D62, D64 e D65](../../specs/002-administracao-contas-interface/research.md#revisão-l5--2026-12-15);
aprovações do mantenedor de 2026-12-17 (privilégio do runtime, dados pessoais no histórico,
remoção de `permissoes_usuario`, limite de taxa, ações destrutivas sem nova senha, prazo da
senha provisória).
**Substitui** no texto acima: "manutenção restrita de contas, sem interface administrativa"
(Contexto) e "Painel/API administrativa ampliam superfície e escopo" (Alternativas). A
revisão não muda sessão, revogação, chaves, separação de credenciais nem as revisões L2.1 e
L3; o host `Platform.Operations` continua o caminho de recuperação.

### Contexto

Na L2 a administração de contas ficou só no host operacional: um operador com credencial
PostgreSQL própria cria, desativa e redefine contas e concede permissões. A L5 (US8) leva a
administração rotineira para a interface: quem tem a permissão certa cria contas, troca o
perfil, bloqueia, desativa, reativa, redefine a senha e encerra sessões pelo navegador. Isso
abre uma superfície nova, rotas HTTP autenticadas que criam contas, trocam perfis e redefinem
senhas, e dá ao usuário de runtime escrita em tabelas que antes só o operador alterava.

### Decisão

- **Administração rotineira também pela interface**, sobre as mesmas regras da CLI
  (casos de uso compartilhados). A CLI continua para preparar a empresa, promover o primeiro
  administrador e recuperar acesso (`conta trocar-perfil`, `conta desbloquear`).
- **Permissões só pelo perfil**: cada conta tem um perfil (`administrador`, `usuario`),
  declarado em código; o conjunto de permissões é calculado a cada operação pelo catálogo
  efetivo (D57), sem cópia para a sessão ou para claims. As concessões individuais acabam:
  `access.permissoes_usuario` é removida na migration da L5 (D63), e `permissao conceder` e
  `permissao revogar` respondem `COMANDO_SUBSTITUIDO` (D64).
- **Mitigações da superfície nova**:
  - permissão por operação lida do banco, antes de qualquer leitura de conta, com resposta
    igual para conta existente e inexistente (FR-052);
  - CSRF em toda mutação e sessão revalidada a cada operação (regras da L2, inalteradas);
  - sem escalada: o autor só atribui perfil cujo conjunto esteja contido no seu e só altera
    conta cujo perfil atual esteja contido no seu, por comparação de conjuntos (D57);
  - último administrador ativo protegido sob concorrência com `pg_advisory_xact_lock` antes
    de contar os administradores (D58);
  - auditoria atômica no histórico existente, com autoria de conta autenticada
    (`PapelExecutor = Usuario`, `IdUsuarioAutor`); falha ao gravar o registro desfaz a
    alteração e responde 503 (D62);
  - senha definida por outra pessoa é provisória por 7 dias; enquanto houver senha
    provisória, um filtro **padrão-negar** recusa toda rota protegida fora de uma lista
    permitida de cinco rotas, e rota nova nasce protegida (D59);
  - conta de suporte do mantenedor protegida: pela interface só aceita bloquear,
    desbloquear e desativar; redefinir senha, corrigir dados, trocar perfil, encerrar
    sessões e reativar ficam só para a CLI (`CONTA_SUPORTE_PROTEGIDA`, FR-044 e FR-050);
  - **limite de taxa por conta** autenticada, nativo do ASP.NET Core: 10 mutações de contas
    por minuto e 3 trocas da própria senha por minuto, 429 `RATE_LIMITED` com `Retry-After`
    (D61).
- **Sem reautenticação nas ações destrutivas**: bloquear, desativar, trocar perfil e
  redefinir senha pedem só um diálogo de confirmação com o efeito sobre as sessões no texto
  (aprovado em 2026-12-17). CSRF, sessão revalidada, permissão lida do banco, limite de taxa
  e auditoria já cobrem o risco de uma sessão roubada; pedir a senha de novo acrescentaria
  atrito sem fechar um caminho que esses controles deixem aberto.
- **Privilégio novo do runtime**: o usuário PostgreSQL de runtime ganha `INSERT` em
  `access.usuarios` (criação de conta pela interface) e em `access.operacoes_acesso` (antes
  só a CLI escrevia ali), concedidos na migration e em
  `infra/docker/bps-reaplicar-privilegios.sql`. Continua sem DDL; nenhuma identidade tem
  `UPDATE` ou `DELETE` no histórico.
- **Dados pessoais no histórico**: nome e e-mail anteriores e novos ficam no registro da
  operação (exigência de FR-044 e FR-058), só no banco da empresa; **nunca** em log. Recusas
  ficam só no log, com correlação e sem dado pessoal (NFR-017).
- **Troca da própria senha** passa a existir (`PUT /api/v1/me/password`): confere a senha
  atual, revoga todas as sessões da conta e emite a sessão nova pelo caminho do login (D59).
  O reset restrito pela CLI continua e grava senha provisória.
- **CLI**: `conta criar --perfil`, `conta trocar-perfil` e `conta desbloquear` novos;
  `conta redefinir-senha` e `conta reativar` gravam senha provisória; `acesso revisar` mostra
  perfil, situação, suporte, senha provisória e último acesso (D64).

### Alternativas consideradas

Pedir a senha de novo a cada ação destrutiva: atrito sem ganho frente aos controles acima.
ADR nova em vez de revisão: esta ADR é a dona da regra de operação de acesso, e a revisão
mantém o histórico num lugar só, como nas revisões L2.1 e L3. Manter concessões individuais
ao lado dos perfis: contradiz FR-038 (permissão nova chega a todas as contas sem migração).
Limite de taxa por IP: penaliza escritórios atrás de NAT e já existe no login. Tabela de
auditoria separada para a interface: duas fontes para investigar.

### Consequências

A API passa a escrever contas e histórico, e a superfície autenticada cresce; os controles
acima e os testes de segurança da L5 viram requisito de regressão. O histórico guarda dado
pessoal anterior, o que entra na revisão de privacidade de cada produto derivado. Roteiros
antigos com `permissao conceder` falham com mensagem explicada, não em silêncio. A promoção do
primeiro administrador de cada empresa depois da atualização é passo explícito do guia de
publicação, nunca feito pela migration (FR-059).

### Verificação

[Quickstart da 002](../../specs/002-administracao-contas-interface/quickstart.md) e tarefas
das Phases 38 e 39 de [tasks.md](../../specs/002-administracao-contas-interface/tasks.md):
segurança das rotas de contas (403 igual com e sem a conta, CSRF, instalação inativa, limite
de taxa, log sem dado pessoal), escalada, último administrador com ações simultâneas,
filtro padrão-negar com teste que enumera as rotas, auditoria atômica com falha simulada e
privilégios exatos do runtime depois da migration. Esta revisão não afirma que essas provas
já foram executadas.
