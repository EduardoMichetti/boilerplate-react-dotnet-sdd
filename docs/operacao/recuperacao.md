# Cópias, restauração e recuperação de uma empresa (L4)

**Para quem**: o mantenedor (ou outro operador) com uma empresa publicada pelo
[guia de publicação](publicacao.md).
**Resultado**: cópias diárias e semanais por empresa fora da VPS, aviso de falha, restauração com
validação do alvo, liberação auditada depois da restauração, ensaio periódico e reconstrução após
perda da VPS (FR-031, FR-032, NFR-009).

> **Regra de ouro**: a restauração do Dokploy **sobrescreve** o banco indicado sem conferir de quem
> é a cópia. Por isso ela vai **sempre** para o banco de preparo `<BANCO_APP>_restauracao`, nunca
> para o banco em uso, e só é promovida depois de conferir a empresa e o ambiente (D49).

Decisões de referência: [ADR 0008](../adr/0008-publicacao-e-recuperacao-no-dokploy.md),
[D46–D51](../../specs/001-fullstack-foundation/research.md#d46--atualização-por-empresa-com-pausa-curta-e-recuperação-fr-015-fr-032)
e [operations §10.3–§10.6](../../specs/001-fullstack-foundation/contracts/operations.md).

Nos comandos, `<appName>` é o App Name **real** do Compose da empresa no Dokploy, com o sufixo
aleatório que o Dokploy acrescenta depois do Save (confira com `ls /etc/dokploy/compose/`). Todos
rodam no terminal da VPS (o prompt `root@…`), não no PowerShell do PC, no diretório
`/etc/dokploy/compose/<appName>/code`. Para encurtar:

```bash
cd /etc/dokploy/compose/<appName>/code
dc() { docker compose -p <appName> --env-file .env "$@"; }
```

- **Depois de cada Deploy, repita o `cd`**: o Deploy recria a pasta `code`, e o terminal que estava
  nela responde `getwd: no such file`.
- **`IdTenant` e `IdAmbiente`** vêm do registro da instalação. Para conferir com o host, leia o
  `.env` sem as aspas que o Dokploy grava: `grep -E '^(IdTenant|IdAmbiente|BANCO_APP)=' .env | tr -d '"'`.
- **Imagens `migrations` e `operations`**: o Deploy baixa só `postgres` e `api`, e as imagens dos
  profiles podem sumir do host (aconteceu na homologação entre dois ensaios, causa não confirmada).
  Antes de qualquer migration, conta, revogação, revisão, ensaio ou restauração, confira:

  ```bash
  docker images | grep bps-
  ```

  Se faltar `bps-migrations` ou `bps-operations` com a `VERSAO_IMAGEM` da empresa, o comando
  falha com `unauthorized`. Baixe com um login temporário (token `read:packages` do Bitwarden,
  colado quando pedido) e saia em seguida, para o token não ficar gravado no host:

  ```bash
  docker login ghcr.io -u <usuario-github>
  dc --profile migrations --profile operations pull migrations operations
  docker logout ghcr.io
  ```

## 1. Valores de recuperabilidade (ambiente de validação L4)

| Item | Valor |
|---|---|
| Responsável | o mantenedor |
| Cópia | diária por banco de empresa, mais a pré-atualização antes de cada atualização |
| Retenção | 7 diárias + 4 semanais (+ 3 pré-atualização) |
| Perda máxima aceita (RPO) | 24 h |
| Tempo máximo para voltar a operar (RTO) | 4 h |
| Ensaio de restauração | manual, seguindo este guia, antes de cada publicação com migration e pelo menos trimestral |
| Onde fica a cópia | bucket R2 privado da própria empresa, fora da VPS |
| O que não é copiado | key ring e certificado de proteção de dados (FR-031) |

Produtos derivados redefinem esses valores antes da produção.

## 2. Cópias no R2 por empresa

Buckets, tokens por bucket e regras de expiração já foram criados na
[preparação §6](preparacao-ambiente.md#6-cópias-no-cloudflare-r2). Cada empresa usa **só** o seu
bucket, o seu token e a sua Destination.

### 2.1 Destination (uma por empresa)

Dokploy → **Settings → Destinations → Add** (tipo S3), com os dados da pasta da empresa no Bitwarden:

| Campo | Valor |
|---|---|
| Nome | `bps-hml-a-copias` (ou `-b-`) |
| Provedor | Cloudflare R2 |
| Access Key ID / Secret Access Key | do token **do bucket da empresa** |
| Bucket | `bps-hml-a-copias` |
| Região | `auto` |
| Endpoint | `https://<id-da-conta>.r2.cloudflarestorage.com` |

Digite o Endpoint à mão, ou confira que não sobrou espaço ou tabulação no fim do campo (senão:
“not a valid URI”). No Bitwarden, a **Access Key ID** tem 32 caracteres e a **Secret Access Key**
64; o “Token value” do R2 não é usado aqui.

**Test** → “Connection Success”. O Test só **lista** o bucket (é um `rclone ls`). A prova de que o
token também grava e apaga (a retenção do Dokploy depende disso) e de que não alcança o bucket da
outra empresa é a sonda da [preparação §6.3](preparacao-ambiente.md#63-tokens-de-acesso-um-por-bucket),
feita uma vez por token. Na homologação: os dois tokens gravam, listam e apagam no próprio bucket
e recebem 403 no bucket da outra empresa.

### 2.2 Rotinas (no Compose da empresa)

Compose da empresa → **Backups → Create Backup**, uma vez por rotina. Campos do formulário no
Dokploy v0.31.7:

| Campo | Valor |
|---|---|
| Destination | a **da empresa** (`bps-hml-a-copias` ou `-b-`) |
| Service Name | `postgres` |
| Database | `<BANCO_APP>` |
| Database User | `<BANCO_APP>_owner` (o formulário **não pede senha**: o `trust` local do container basta) |
| Prefix Destination | o prefixo da tabela abaixo, **sem barra** |
| Schedule e Keep the latest | da tabela abaixo |
| Custom File Name | **vazio** |

| Rotina | Prefixo | Cron (UTC) | Keep the latest |
|---|---|---|---|
| diária | `diaria` | `0 6 * * *` (03:00 BRT) | 7 |
| semanal | `semanal` | `30 6 * * 0` | 4 |
| pré-atualização | `pre-atualizacao` | `0 0 1 1 *` (só “Run manual backup”) | 3 |

O Dokploy executa `pg_dump -Fc --no-acl --no-owner -h localhost -U <BANCO_APP>_owner <BANCO_APP> | gzip`
e grava no bucket:

```text
<appName>_postgres/<prefixo>/<timestamp>.sql.gz      ex.: <appName>_postgres/diaria/2026-12-07T11-14-33-646Z.sql.gz
```

A pasta do serviço (`<appName>_postgres`) vem **antes** do prefixo, e o nome do arquivo não leva o
`appName`.

**Segunda barreira: regras de expiração do bucket**, criadas **depois** do Compose, porque o
prefixo depende do `appName` ([preparação §6.4](preparacao-ambiente.md#64-regras-de-expiração-segunda-barreira-de-retenção)):
`<appName>_postgres/diaria/` 9 dias, `<appName>_postgres/semanal/` e
`<appName>_postgres/pre-atualizacao/` 35 dias. **Se o Compose for recriado** (outro `appName`, como
na reconstrução do §7), refaça as três regras com o prefixo novo; as antigas deixam de casar e
expiram só o que sobrou. O R2 criptografa em repouso; o arquivo não é cifrado pelo Dokploy (aceito
na homologação, só com dados sintéticos).

Conferência: **Run manual backup** de cada rotina → o objeto aparece em
`<appName>_postgres/<prefixo>/` no bucket **da própria empresa** (e não no da outra), e o Telegram
recebe “Database Backup Successful”. No dia seguinte, um objeto da `diaria` com horário de
06:00 UTC prova que o agendamento rodou sozinho.

## 3. Avisos de falha

Canal: o bot do Telegram do mantenedor (preparação §7).

1. Dokploy → **Notifications**: a notificação Telegram com o evento **Database Backup** ligado (avisa
   sucesso e erro, também de backup de Compose).
2. Provocar uma vez por empresa (quickstart §15): na Destination da empresa, troque a **Secret
   Access Key** por um valor inválido (guarde a real no Bitwarden; revogar o token não tem volta e
   dá o mesmo aviso) → **Test** falha (`403 … SignatureDoesNotMatch`) → **Run manual backup** da
   `diaria` falha (“Error creating the manual backup”) → chega ao Telegram “Database Backup
   Failed”, com projeto, aplicação, banco, data e hora. Recoloque a chave real e rode uma cópia
   com sucesso (chega “Database Backup Successful”).
   - O aviso de falha **não traz segredo, mas também não traz a causa**: o erro aparece como
     `Command execution failed: Command failed: [command omitted]`. O diagnóstico é feito no
     Dokploy: comece pelo **Test** da Destination, que mostra a saída do `rclone` (sem chave nem
     segredo).
3. A partir da v2, a limpeza semanal de sessões avisa falha pelo próprio host operacional (D51).

## 4. Restaurar uma empresa

Usado na recuperação (b) da [atualização](publicacao.md#recuperação-b-a-versão-nova-falhou-depois-da-migration-passo-6),
no ensaio (§6) e na reconstrução (§7). Tenha à mão `IdTenant` e `IdAmbiente` **do registro da
instalação** (não do Dokploy).

1. **Instalação inativa e API parada**: aba Environment `EstadoTenant=Inativo` → **Save**; depois
   `dc stop api`. Nada pode estar conectado ao banco da empresa durante a troca.
2. **Banco de preparo** (como superusuário dentro do container `postgres`):

   ```bash
   dc exec -T postgres bps-preparar-restauracao.sh
   ```

   Esperado: `OK <BANCO_APP>_restauracao criado vazio (dono <BANCO_APP>_owner)…`. Recusa com
   `PREPARO_EXISTENTE` se sobrou um preparo anterior (promova-o ou remova-o antes).
3. **Restauração do Dokploy**. O Dokploy só restaura arquivo da **pasta do próprio serviço**
   (`<appName>_postgres/…` do Compose de destino); arquivo de outra pasta é recusado com “Backup
   file does not belong to this service”. Quando o Compose de destino não é o que fez a cópia
   (ensaio, §6; reconstrução, §7), copie antes o objeto, no painel do R2, no bucket **da mesma
   empresa**: **Download** de `<appName-origem>_postgres/<prefixo>/<arquivo>.sql.gz` e **Upload**
   em `<appName-destino>_postgres/<prefixo>/`, com o mesmo nome.

   Compose de destino → **Backups → Restore**: Destination **da mesma empresa**, a cópia desejada,
   banco **`<BANCO_APP>_restauracao`** e usuário `<BANCO_APP>_owner`. Esperado: `Restore completed
   successfully!` (o owner restaura sem erro de privilégio).
4. **Promoção com validação do alvo**:

   ```bash
   dc exec -T postgres bps-promover-restauracao.sh <IdTenant> <IdAmbiente>              # destino sem tabelas
   dc exec -T postgres bps-promover-restauracao.sh <IdTenant> <IdAmbiente> --substituir # destino em uso (recuperação)
   ```

   | Saída | Significado | O que fazer |
   |---|---|---|
   | `OK … promovido a <BANCO_APP>; banco anterior preservado como <BANCO_APP>_anterior_<UTC>` | cópia conferida, privilégios da versão reaplicados | seguir para o passo 5 |
   | `ALVO_DIVERGENTE` / `MARCADOR_AUSENTE` | a cópia é de outra empresa/ambiente (ou não tem marcador); o preparo foi apagado, o destino não mudou | conferir os ids e a Destination; recomeçar do passo 2 |
   | `DESTINO_NAO_VAZIO` | o banco atual tem tabelas | usar `--substituir` se a intenção é substituí-lo |
   | `DESTINO_EM_USO` | há conexão aberta no banco atual | parar `api` e jobs; repetir |
   | `PREPARO_EM_USO` / `PREPARO_AUSENTE` | restauração ainda rodando, ou não feita | aguardar / fazer o passo 3 |

5. **Migrations da versão em execução** (aplica o que faltar se a cópia for de versão anterior;
   nada, se for da mesma):

   ```bash
   dc --profile migrations run --rm -e EstadoTenant=Inativo migrations dotnet ef database update \
     --no-build --configuration Release --project Platform.Infrastructure --startup-project App.Api \
     --context AcessoTenantDbContext -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
   ```

6. **Deploy** (refaça o `cd` depois) e siga para a liberação (§5). A `api` sobe **inativa**:
   `/health/ready` responde 503 e o login de qualquer conta responde “Email ou senha inválidos”,
   a mesma mensagem da senha errada (com a instalação inativa a API não confere a senha e não
   revela o estado).
7. Depois da liberação, apague à mão o banco anterior, se não for mais necessário:

   ```bash
   dc exec -T postgres psql -U postgres -c 'DROP DATABASE "<BANCO_APP>_anterior_<UTC>"'
   ```

## 5. Liberação depois da restauração

Os usuários só voltam depois de revogar as sessões restauradas e revisar acessos, com cada passo
registrado no histórico com o operador individual (D47). O `.env` está com `EstadoTenant=Inativo`
desde o §4.

1. Revogar todas as sessões restauradas:

   ```bash
   dc --profile operations run --rm operations \
     sessao revogar-todas --id-tenant <IdTenant> --id-ambiente <IdAmbiente>
   ```

   Esperado: `"resultado":"sucesso"` e `quantidadeRevogada`. Com a instalação ativa a resposta é
   `negado` `INSTALACAO_ATIVA`.
2. Revisar contas e permissões:

   ```bash
   dc --profile operations run --rm operations \
     acesso revisar --id-tenant <IdTenant> --id-ambiente <IdAmbiente>
   ```

   Esperado: `sucesso` com `contas` ordenadas por email, cada uma com `ativa`, `bloqueadaAte` e
   `permissoes` (`efetiva=false` = concessão de módulo fora do catálogo da versão). Antes da
   revogação, a resposta é `negado` `SESSOES_NAO_REVOGADAS` **se** a cópia tiver alguma sessão
   ainda vigente no momento do comando: último uso dentro da janela de inatividade (30 min na
   homologação) e antes do teto absoluto (8 h desde o login).
   Com sessões já expiradas, o `revisar` passa mesmo antes da revogação; revogue assim mesmo.
   Esta é a única saída com email e nome:
   confira na tela e **não** copie a lista para o checkpoint, chat ou print; corrija o que for
   preciso com `conta desativar` / `permissao revogar` antes de reativar.
3. Reativar: aba Environment `EstadoTenant=Ativo` → **Save** → **Deploy**; `/health/ready` 200 e
   login com uma conta restaurada funcionando.

## 6. Ensaio de restauração

Quando: antes de cada publicação com migration e pelo menos a cada trimestre, para cada empresa
(NFR-009, SC-007). Nunca no banco em uso nem no da outra empresa. Anote a hora (UTC) de cada etapa.
O roteiro é escrito para A; para B, troque `a` por `b`, e a “outra empresa” passa a ser A.

**A ordem importa.** Tudo o que é demorado (Compose, domínio, rede, alvo errado) vem **antes** do
ponto de recuperação. Assim, a restauração e o primeiro `acesso revisar` cabem na janela de
inatividade da sessão guardada (30 min), e a negação `SESSOES_NAO_REVOGADAS` é de fato exercitada.
Na homologação, da cópia à promoção levou ≈ 9 min, e o ensaio inteiro ≈ 49 min (RTO: 4 h).

1. **Valores do ensaio** (no PC): gere senhas próprias, reaproveitando os ids e o banco de A (o
   marcador da cópia precisa conferir), e guarde numa anotação **do ensaio** no Bitwarden:

   ```powershell
   pwsh ./infra/scripts/gerar-valores-empresa.ps1 -Sufixo a -NomeOperador <nome> `
     -IdTenant <IdTenant-de-A> -IdAmbiente <IdAmbiente-de-A> -Rotulo Ensaio
   ```

   Na VPS, confira as imagens dos profiles (início deste guia).
2. **Compose de ensaio**: novo serviço Compose `bps-hml-a-ensaio` (Raw, mesmo
   `compose.publicacao.yaml` da versão publicada), com **Isolated Deployments ligado antes do
   primeiro Deploy** e **sem** rotinas de cópia. Aba Environment (valores sem aspas) com os valores
   do passo 1, `EstadoTenant=Inativo` e a mesma `VERSAO_IMAGEM` de A. Antes do Deploy, confira os
   três campos que já causaram erro:
   - `BANCO_APP` = o de A (o `appdb_cliente_x` do exemplo cria o banco errado e obriga a
     `down -v` e novo Deploy);
   - `VERSAO_IMAGEM` **com** o prefixo `sha-` (copie a tag do resumo do CI);
   - `REGISTRO_IMAGENS` com o dono exato do GHCR.

   Anote o `appName` real (`ls /etc/dokploy/compose/`), gere o certificado próprio em
   `/etc/dokploy/compose/<appName-do-ensaio>/files/`
   ([publicação §5](publicacao.md#5-certificado-de-proteção-de-dados)) e faça o **Deploy**:
   `postgres` sobe com o banco vazio do `init-db.sh`.
3. **Domínio e rede do ensaio**, ainda com a instalação inativa: domínio
   `ensaio-a.hml.<seu-dominio>` (Service Name `api`) e `REDE_PROXY_CIDR` = sub-rede da rede
   `<appName-do-ensaio>`, como na [publicação §8](publicacao.md#8-domínio-com-https-reativação-e-rede-do-proxy)
   passos 1, 2 e 4, **mas sem** mudar `EstadoTenant`. Save → Deploy. Sem eles, o login pelo
   navegador no fim do ensaio falha.
4. **Alvo errado é recusado** (com qualquer cópia de A já existente, como a automática da
   madrugada): copie o objeto para a pasta do serviço do ensaio (§4 passo 3), faça §4 passos 1 a 3
   no Compose de ensaio (o `EstadoTenant` já está `Inativo`; basta o `dc stop api`) e promova com `IdTenant`/`IdAmbiente` **de B** → `ALVO_DIVERGENTE`
   (“preparo apagado, destino intacto”). Confira que o banco do ensaio continua sem tabelas.
5. **Impressão da outra empresa** (B), antes:

   ```bash
   docker compose -p <appName-B> --env-file /etc/dokploy/compose/<appName-B>/code/.env \
     exec -T postgres bps-impressao-banco.sh > /root/impressao-b-antes.txt
   ```

6. **Ponto de recuperação**, em A e sem pausa daqui até o passo 8:
   1. crie a conta `antes-<data>@exemplo.invalido` ([publicação §7](publicacao.md#7-conta-sintética));
      a senha precisa ter de 12 a 128 caracteres, com maiúscula, minúscula, número e símbolo
      (senão: `SENHA_FORA_DA_POLITICA`);
   2. entre com ela no navegador e guarde o cookie `__Host-bps-session` (DevTools → Application →
      Cookies). Na VPS, confira que ele prova a sessão (sem o `X-Tenant-Id` a resposta é 400):

      ```bash
      curl -s -o /dev/null -w '%{http_code}\n' -H 'Cookie: __Host-bps-session=<valor>' \
        -H 'X-Tenant-Id: <IdTenant-de-A>' https://a.hml.<seu-dominio>/api/v1/me
      ```

      Esperado: `200` (essa chamada também conta como a última atividade da sessão);
   3. **Run manual backup** da rotina `diaria` de A e anote a hora;
   4. crie a conta `depois-<data>@exemplo.invalido`.
7. **Restauração correta**: copie a cópia do passo 6.3 para a pasta do serviço do ensaio e faça
   §4 passos 2 a 5 com os ids de A (sem `--substituir`; a `api` do ensaio continua parada desde o
   passo 4).
8. **Revisar antes de revogar**: §5 passo 2 → `negado` `SESSOES_NAO_REVOGADAS`. Não precisa de
   Deploy nem de login; se passar de 30 min da última atividade da sessão, a resposta será
   `sucesso` e a negação não terá sido exercitada (registre isso).
9. **Inativa**: Deploy do ensaio (§4 passo 6); `health/ready` → 503; login com `antes-…` → “Email
   ou senha inválidos”; o cookie guardado contra o ensaio → 401:

   ```bash
   curl -s -o /dev/null -w '%{http_code}\n' -H 'Cookie: __Host-bps-session=<valor>' \
     -H 'X-Tenant-Id: <IdTenant-de-A>' https://ensaio-a.hml.<seu-dominio>/api/v1/me
   ```

10. **Liberação** (§5): revogar → `quantidadeRevogada` ≥ 1; revisar → lista com `antes-…` e
    **sem** `depois-…`; reativar; login com `antes-…` funciona e mostra “Meu acesso”; o histórico
    tem `RevisarAcesso` (`Negado`), `RevogarTodasSessoes` e `RevisarAcesso` (`Sucesso`), com o
    login individual do operador.
11. **B intacta**: repita a impressão de B em `/root/impressao-b-depois.txt` e
    `diff /root/impressao-b-antes.txt /root/impressao-b-depois.txt` sem diferença (sem uso de B
    durante o ensaio).
12. **Encerrar**: exclua o Compose de ensaio **com volumes**; apague as impressões. Fora da VPS:
    apague a pasta `<appName-do-ensaio>_postgres/` do bucket de A (as regras de expiração não a
    cobrem), os `.sql.gz` baixados no PC e o cookie e a anotação do ensaio no Bitwarden.
13. **Registrar** uma linha em [ensaios-restauracao.md](ensaios-restauracao.md) e corrigir este guia
    onde houve dúvida.

## 7. Reconstrução após perda da VPS

Só são necessários a cópia no R2 e o registro da instalação fora da VPS.

1. Nova VPS com Dokploy, DNS apontando para ela, painel protegido e Telegram
   ([preparação §3–§5 e §7](preparacao-ambiente.md)); registro de imagens no Dokploy
   (preparação §8). Numa VPS nova, nenhuma imagem está no host: as dos profiles exigem o login
   temporário do início deste guia.
2. Para cada empresa, [publicação §3–§5](publicacao.md#3-serviço-compose-raw) (Isolated
   Deployments ligado antes do primeiro Deploy) com **os mesmos** identidade e segredos do
   registro, a última `VERSAO_IMAGEM` publicada e um **certificado novo** (o antigo se perdeu com a
   VPS); `EstadoTenant=Inativo`; Deploy. O Compose novo tem **outro `appName`**: anote-o.
3. Destination da empresa (§2.1) e restauração da cópia mais recente (§4, destino sem tabelas,
   sem `--substituir`), migrations e liberação (§5). A cópia está na pasta do `appName` antigo:
   copie-a para a pasta do serviço novo antes do Restore (§4 passo 3).
4. Domínio e `REDE_PROXY_CIDR` (publicação §8), rotinas de cópia e avisos (§2.2, §3). **Refaça as
   regras de expiração** do bucket com o prefixo do `appName` novo (§2.2); a pasta do `appName`
   antigo continua expirando pelas regras antigas, que podem ser apagadas quando ela esvaziar.
5. Como a chave de proteção de dados é nova, **todos os usuários entram de novo** (sessões e
   cookies antigos não valem). A perda de dados é a do intervalo desde a última cópia (RPO 24 h).
