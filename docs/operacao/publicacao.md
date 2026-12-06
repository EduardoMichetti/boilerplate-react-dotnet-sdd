# Publicação de uma empresa no Dokploy (L4)

**Para quem**: o mantenedor (ou outro operador) que já concluiu a
[preparação do ambiente](preparacao-ambiente.md).
**Resultado**: uma empresa (instalação) publicada em `https://<letra>.hml.<seu-dominio>` com a
versão validada pelo CI, cópias automáticas e conta sintética funcionando; e o roteiro para
**atualizar** uma empresa publicada com recuperação em caso de falha (FR-029, FR-030, FR-032).

> **Regra de ouro**: segredo nenhum vai para o repositório, para o chat ou para print. Valores
> reais ficam no Dokploy (aba Environment) e no registro privado (Bitwarden). Neste guia eles
> aparecem como `<...>`. A VPS é acessada só pelo mantenedor: quem acessa o host lê os segredos
> do `.env` do Compose.

Decisões de referência: [ADR 0008](../adr/0008-publicacao-e-recuperacao-no-dokploy.md) e
[research D40–D51](../../specs/001-fullstack-foundation/research.md#d40--topologia-de-publicação-no-dokploy-homologação).
Restauração e ensaios: [recuperacao.md](recuperacao.md).

## Visão geral

| # | Passo | Onde |
|---|---|---|
| 1 | Pré-requisitos e versão a publicar | GitHub, Dokploy |
| 2 | Registro da instalação (fora da VPS) | Bitwarden |
| 3 | Serviço Compose Raw | Dokploy |
| 4 | Variáveis | Dokploy → Environment |
| 5 | Certificado de proteção de dados | SSH |
| 6 | Primeiro Deploy e primeira migration | Dokploy + SSH |
| 7 | Conta sintética | SSH |
| 8 | Domínio com HTTPS, reativação e rede do proxy | Dokploy |
| 9 | Cópias e avisos | Dokploy ([recuperacao.md](recuperacao.md)) |
| 10 | Verificações | navegador, `curl`, Dokploy |
| — | [Atualizar uma empresa](#atualizar-uma-empresa) | Dokploy + SSH |

Publique **A** do começo ao fim e só depois **B**. Cada empresa tem o próprio Compose, banco,
segredos, certificado, bucket e Destination; nada é compartilhado (ADR 0001).

---

## 1. Pré-requisitos e versão a publicar

1. Itens do [quickstart §13](../../specs/001-fullstack-foundation/quickstart.md#13-l4--pré-requisitos-fornecidos-pelo-mantenedor)
   conferidos (o [§9 da preparação](preparacao-ambiente.md#9-conferência-final) marcado).
2. Versão: no GitHub, **Actions → Publicação de imagens**, a execução verde do commit da `main`
   a publicar. O resumo do job `Imagens (GHCR)` mostra a tag `sha-<12 hex>`; anote-a como
   `<tag>`. Em **Packages** do repositório, os quatro pacotes (`bps-api`, `bps-migrations`,
   `bps-operations`, `bps-postgres`) devem estar **Private** (conferir na primeira publicação).
3. Arquivos da mesma versão: abra o commit da tag no GitHub e mantenha à mão
   `infra/dokploy/compose.publicacao.yaml` e `infra/dokploy/.env.publicacao.example` **desse
   commit** (não da `main` atual).
4. Registro de imagens no Dokploy (uma vez): **Settings → Registry → Add**, registro `ghcr.io`,
   seu usuário do GitHub e o token clássico `read:packages` (🔐 `bps-infra`) → **Test**.
   A doc do Dokploy cita `write:packages`; **verificar** que a leitura funciona com o escopo mínimo
   e registrar no checkpoint.

## 2. Registro da instalação (fora da VPS)

Na pasta da empresa no Bitwarden (`bps-hml-a`, `bps-hml-b`), crie uma anotação segura com os
itens abaixo (data-model §10.7). Sem eles não é possível reconstruir a empresa se a VPS for
perdida (FR-031).

| Item | Como obter |
|---|---|
| `IdTenant`, `IdAmbiente` | UUIDs novos: `cat /proc/sys/kernel/random/uuid` (na VPS) ou `[guid]::NewGuid()` (PowerShell) |
| `NomeExibicaoTenant` | nome curto da empresa, ex.: `Cliente A (Homologacao)` |
| `BANCO_APP` | `^[a-z][a-z0-9_]{0,40}$`, ex.: `appdb_cliente_a` |
| Endereço `hml` | `https://a.hml.<seu-dominio>` |
| `SENHA_SUPERUSUARIO_POSTGRES`, `SENHA_OWNER`, `SENHA_RUNTIME` | só letras e dígitos: `openssl rand -hex 24` |
| `LOGIN_OPERADOR_ACESSO` e `SENHA_OPERADOR_ACESSO` | login individual, ex.: `appdb_cliente_a_op_<nome>`; senha como acima |
| Login e senha do agendador | a partir da v2 (`<BANCO_APP>_agendador_<n>`) |
| Chave do R2 da empresa | já guardada na [preparação §6.3](preparacao-ambiente.md#63-tokens-de-acesso-um-por-bucket) |
| Credencial de leitura do registro de imagens | já guardada (🔐 `bps-infra`) |

A chave e o certificado de proteção de dados **não** entram no registro: numa VPS nova gera-se
outro certificado e todos os usuários entram de novo.

## 3. Serviço Compose Raw

1. Dokploy → **Projects** → projeto `bps-hml` (crie se não existir) → **Create Service →
   Compose**. Nome `bps-hml-a` (ou `bps-hml-b`).
2. Aba **General**: provedor **Raw**; cole o conteúdo de `compose.publicacao.yaml` do commit da
   versão; **Save**. Anote o **App Name** gerado pelo Dokploy (ex.: `bps-hml-a-xxxxxx`): é o
   `<appName>` usado nos comandos por SSH. O diretório do Compose na VPS é
   `/etc/dokploy/compose/<appName>/code`.
3. Ligue **Isolated Deployments** (aba Advanced/General, conforme a versão do Dokploy): o Dokploy
   cria a rede própria do Compose e liga o Traefik a ela, sem a `dokploy-network` compartilhada
   (D45).
4. Ainda **não** clique em Deploy.

O arquivo não tem `build:`, `ports:` nem bind mount (o Backend CI confere). O certificado chega
por `secrets:` lidos de `../files/` (passo 5).

## 4. Variáveis

Aba **Environment**: cole o `.env.publicacao.example` do commit da versão e preencha com o
registro do passo 2:

- `REGISTRO_IMAGENS=ghcr.io/<dono-do-repositorio>` (minúsculas) e `VERSAO_IMAGEM=<tag>`;
- identidade (`CodigoAplicacao`, `IdAmbiente`, `IdTenant`, `NomeExibicaoTenant`, `BANCO_APP`);
- segredos (`SENHA_*`, `LOGIN_OPERADOR_ACESSO`);
- `EstadoTenant=Inativo` (a empresa só fica `Ativo` no passo 8);
- `REDE_PROXY_CIDR` **vazio** por enquanto (passo 8);
- `Migracoes__PermitirInicializarBancoVazio=false` (a autorização da primeira migration vai só na
  linha de comando do passo 6).

**Save**. O Dokploy grava esses valores em `/etc/dokploy/compose/<appName>/code/.env`.

## 5. Certificado de proteção de dados

Um certificado PKCS#12 **por empresa** protege o key ring da API fora de `Development`. Ele não
sai da VPS e não entra nas cópias. Como o arquivo é binário (o editor de File Mount do Dokploy é
de texto), ele é gerado por SSH direto na pasta `files` do Compose, que o arquivo referencia como
`../files/protecao-dados.pfx` e `../files/protecao-dados.senha`:

```bash
ssh root@<IP-da-VPS>
mkdir -p /etc/dokploy/compose/<appName>/files
cd /etc/dokploy/compose/<appName>/files
umask 077
openssl rand -hex 32 > protecao-dados.senha
openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes \
  -subj "/CN=<appName>-protecao-dados" -keyout chave.pem -out certificado.pem
openssl pkcs12 -export -inkey chave.pem -in certificado.pem \
  -out protecao-dados.pfx -passout file:protecao-dados.senha
shred -u chave.pem && rm -f certificado.pem
# 1654 é o usuário não-root (app) da imagem bps-api.
chown 1654:1654 protecao-dados.pfx protecao-dados.senha
chmod 400 protecao-dados.pfx protecao-dados.senha
ls -l
```

Esperado: dois arquivos, dono `1654`, permissão `-r--------`. **Verificar** na primeira
publicação que um novo Deploy preserva a pasta `files` (a doc do Dokploy diz que ela só é
apagada ao excluir o serviço Compose) e registrar no checkpoint.

## 6. Primeiro Deploy e primeira migration

1. Dokploy → **Deploy**. Sobem `postgres` (com `init-db.sh`: banco, roles técnicas e login do
   operador) e `api` (inativa; a readiness fica 503 até a migration).
2. Por SSH, no diretório do Compose, a primeira migration, **com a inicialização de banco vazio
   autorizada só nesta execução**:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env --profile migrations run --rm \
     -e Migracoes__PermitirInicializarBancoVazio=true \
     migrations dotnet ef database update --no-build --configuration Release \
     --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext \
     -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
   ```

   Esperado: `[AplicacaoIniciada] … VersaoImagem=<tag>; Ambiente=Production`,
   `Applying migration '…_EsquemaInicialAcessoTenant'` e `Done.`. Se o nome do arquivo do
   Compose no diretório não for o padrão, acrescente `-f <arquivo>` (**verificar** na primeira
   publicação).
3. Repetir o comando **sem** o `-e …=true` deve dizer `No migrations were applied`.

Nunca deixe `Migracoes__PermitirInicializarBancoVazio=true` na aba Environment.

## 7. Conta sintética

Pelo host operacional (a senha é pedida no terminal, sem eco; nunca vai para argumento):

```bash
cd /etc/dokploy/compose/<appName>/code
docker compose -p <appName> --env-file .env --profile operations run --rm operations \
  conta criar --id-tenant <IdTenant> --id-ambiente <IdAmbiente> \
  --email sintetica-a@exemplo.invalido --nome-exibicao "Conta Sintetica A"
# anote o idUsuario da saída JSON
docker compose -p <appName> --env-file .env --profile operations run --rm operations \
  permissao conceder --id-tenant <IdTenant> --id-ambiente <IdAmbiente> \
  --id-usuario <idUsuario> --codigo foundation.context.read
```

Esperado: `"resultado":"sucesso"` nas duas saídas. Use só dados fictícios (`exemplo.invalido`).

## 8. Domínio com HTTPS, reativação e rede do proxy

1. Aba **Domains** → **Add Domain**: host `a.hml.<seu-dominio>`, serviço `api`, porta `8080`,
   path `/`, **HTTPS** ligado com **Let's Encrypt** → **Save**. No **Preview Compose**, conferir o
   router `web` com redirecionamento para HTTPS e o `websecure` com `certresolver=letsencrypt`
   (**verificar** e registrar).
2. Aba **Environment**: `EstadoTenant=Ativo` → **Save** → **Deploy**.
3. Sub-rede da rede isolada (D45). Por SSH:

   ```bash
   docker inspect $(docker compose -p <appName> ps -q api) \
     --format '{{range $rede, $c := .NetworkSettings.Networks}}{{$rede}} {{end}}'
   docker network inspect <rede-do-compose> --format '{{range .IPAM.Config}}{{.Subnet}}{{end}}'
   ```

   Use a rede própria do Compose (não a `dokploy-network`). Grave a sub-rede (ex.: `10.0.12.0/24`)
   em `REDE_PROXY_CIDR` na aba Environment e no registro da instalação → **Save** → **Deploy**.
   Sem ela, o limite de 5 logins/min vale para a empresa inteira, não por cliente.

## 9. Cópias e avisos

Configure as três rotinas de cópia da empresa e a notificação de falha seguindo
[recuperacao.md §2 e §3](recuperacao.md#2-cópias-no-r2-por-empresa). Rode uma cópia manual da
rotina `diaria` e confira o objeto em `diaria/…` no bucket **da própria empresa**.

## 10. Verificações

Do [quickstart §15](../../specs/001-fullstack-foundation/quickstart.md#15-l4--primeira-publicação-v1-e-cópias),
registrando cada resultado no checkpoint:

- [ ] Dokploy com `VERSAO_IMAGEM=<tag>` igual ao commit; **Logs** da `api` com
      `Aplicação iniciada. VersaoImagem: <tag>; Ambiente: Production`; nenhuma resposta anônima
      mostra a versão.
- [ ] `curl -sI http://a.hml.<seu-dominio>/` → redirecionamento para `https://`.
- [ ] `curl -sI https://a.hml.<seu-dominio>/` → `Strict-Transport-Security: max-age=31536000`
      (sem `includeSubDomains`/`preload`), `X-Robots-Tag: noindex, nofollow`; certificado
      Let's Encrypt válido.
- [ ] `https://a.hml.<seu-dominio>/health/live` e `/health/ready` → 200; a conta sintética entra
      pela interface e vê “Meu acesso”.
- [ ] Seis logins inválidos de uma rede → o sexto recebe 429; de outra rede (ex.: celular sem
      Wi-Fi) ainda 401.
- [ ] **Restart** de `api` e de `postgres` no Dokploy preserva contas, concessões e a sessão em uso.
- [ ] Três rotinas de cópia ativas; cópia manual em `diaria/…`; o token de A não lista o bucket de B.
- [ ] Aviso de falha de cópia provocado e recebido no Telegram sem segredo
      ([recuperacao.md §3](recuperacao.md#3-avisos-de-falha)).

---

## Atualizar uma empresa

Uma empresa por vez; as outras não param (D46). Antes de uma atualização **com migration**, faça
um ensaio de restauração ([recuperacao.md §6](recuperacao.md#6-ensaio-de-restauração)) (NFR-009).
Registre no checkpoint o horário de início e fim da pausa.

**Sem parar nada**

1. Confira a cópia `diaria` mais recente da empresa no bucket.
2. Se a versão nova exigir o passo privilegiado (ex.: v2, agendador, D43), execute-o agora no
   container `postgres` da empresa (`docker exec -i <container> bps-preparar-agendador.sh <login>`,
   senha pela entrada padrão). O roteiro da v2 (Phase 33) detalha esse passo.

**Pausa** (início do cronômetro)

3. Pare a API da empresa (o endereço passa a responder só o erro genérico do proxy):

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env stop api
   ```

4. Cópia **pré-atualização**: Dokploy → **Backups** → rotina `pre-atualizacao` → **Run manual
   backup**; confira o objeto em `pre-atualizacao/…` no bucket da empresa.
5. Migration com a imagem **nova**, por SSH:

   ```bash
   VERSAO_IMAGEM=<tag-nova> docker compose -p <appName> --env-file .env --profile migrations run --rm \
     -e EstadoTenant=Inativo \
     migrations dotnet ef database update --no-build --configuration Release \
     --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext \
     -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
   ```

6. Aba **Environment**: `VERSAO_IMAGEM=<tag-nova>` (e variáveis novas da versão); aba **General**:
   cole o `compose.publicacao.yaml` do commit novo se ele mudou → **Save** → **Deploy**. Aguarde
   `/health/ready` 200 e confira nos **Logs** da `api` a linha `AplicacaoIniciada` com a tag nova.
   **Fim da pausa** (registrar).

### Recuperação (a): a migration falhou (passo 5)

A transação do EF desfaz tudo; o banco continua na versão anterior.

1. Religue a API antiga: `docker compose -p <appName> --env-file .env start api`.
2. Confira `/health/ready` 200 e o histórico de migrations inalterado:

   ```bash
   docker compose -p <appName> --env-file .env exec postgres \
     psql -U postgres -d <BANCO_APP> -c 'SELECT "MigrationId" FROM foundation."__EFMigrationsHistory" ORDER BY 1'
   ```

3. Registre a falha e a causa no checkpoint; corrija antes de tentar de novo.

### Recuperação (b): a versão nova falhou depois da migration (passo 6)

Sem migration reversa: volta-se a imagem anterior e restaura-se a cópia pré-atualização,
aceitando perder o que foi gravado depois dela.

1. Aba **Environment**: `VERSAO_IMAGEM=<tag-anterior>` e `EstadoTenant=Inativo`; aba **General**:
   Compose do commit anterior, se mudou → **Save** → **Deploy**; em seguida pare a API
   (`docker compose … stop api`).
2. Restaure **substituindo** o banco da empresa pela cópia `pre-atualizacao`, seguindo
   [recuperacao.md §4](recuperacao.md#4-restaurar-uma-empresa) com `--substituir`.
3. Liberação: [recuperacao.md §5](recuperacao.md#5-liberação-depois-da-restauração) (inativa →
   `sessao revogar-todas` → `acesso revisar` → reativar).
4. Registre a perda (intervalo entre a cópia e a falha) e a causa no checkpoint.
