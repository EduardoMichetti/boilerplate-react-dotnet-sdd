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

Nos comandos, `<appName>` é o App Name do Compose da empresa no Dokploy, e todos rodam por SSH no
diretório `/etc/dokploy/compose/<appName>/code`. Para encurtar:

```bash
cd /etc/dokploy/compose/<appName>/code
dc() { docker compose -p <appName> --env-file .env "$@"; }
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

**Test**. Antes do primeiro uso, **verificar** que o token lista e apaga objetos (a retenção do
Dokploy depende disso) e que o token de A não lista o bucket de B; registrar no checkpoint.

### 2.2 Rotinas (no Compose da empresa)

Compose da empresa → **Backups → Create Backup**, uma vez por rotina, com serviço `postgres`, banco
`<BANCO_APP>`, usuário `<BANCO_APP>_owner` e a Destination da empresa:

| Rotina | Prefixo | Cron (UTC) | Keep the latest |
|---|---|---|---|
| diária | `diaria` | `0 6 * * *` (03:00 BRT) | 7 |
| semanal | `semanal` | `30 6 * * 0` | 4 |
| pré-atualização | `pre-atualizacao` | `0 0 1 1 *` (só “Run manual backup”) | 3 |

O Dokploy executa `pg_dump -Fc --no-acl --no-owner -h localhost -U <BANCO_APP>_owner <BANCO_APP> | gzip`
e grava `<prefixo>/<appName>/<appName>-<nome>-<timestamp>.sql.gz`. Se o formulário exigir senha,
use `SENHA_OWNER` (**verificar** se o campo é obrigatório com o `trust` local do container).

Segunda barreira: as regras de expiração do bucket (`diaria/` 9 dias, `semanal/` e
`pre-atualizacao/` 35 dias), já criadas. O R2 criptografa em repouso; o arquivo não é cifrado pelo
Dokploy (aceito na homologação, só com dados sintéticos).

Conferência: **Run manual backup** da `diaria` → o objeto aparece em `diaria/…` no bucket da empresa.

## 3. Avisos de falha

Canal: o bot do Telegram do mantenedor (preparação §7).

1. Dokploy → **Notifications**: a notificação Telegram com o evento **Database Backup** ligado (avisa
   sucesso e erro, também de backup de Compose).
2. Provocar uma vez por empresa (quickstart §15): troque a Destination da empresa por um token
   revogado → **Run manual backup** falha → o aviso chega ao Telegram. Confira que a mensagem **não**
   contém segredo (**verificar**: o Dokploy repassa o erro cru). Restaure a Destination e rode uma
   cópia com sucesso.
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
3. **Restauração do Dokploy**: Compose de destino → **Backups → Restore**: Destination **da mesma
   empresa**, a cópia desejada, banco **`<BANCO_APP>_restauracao`** e usuário `<BANCO_APP>_owner`
   (**verificar** na primeira vez que a restauração com o owner conclui sem erro de privilégio).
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

6. **Deploy** (a `api` sobe **inativa**: login responde “empresa indisponível”) e siga para a
   liberação (§5).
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
   revogação, a resposta é `negado` `SESSOES_NAO_REVOGADAS`. Esta é a única saída com email e nome:
   confira na tela e **não** copie a lista para o checkpoint, chat ou print; corrija o que for
   preciso com `conta desativar` / `permissao revogar` antes de reativar.
3. Reativar: aba Environment `EstadoTenant=Ativo` → **Save** → **Deploy**; `/health/ready` 200 e
   login com uma conta restaurada funcionando.

## 6. Ensaio de restauração

Quando: antes de cada publicação com migration e pelo menos a cada trimestre, para cada empresa
(NFR-009, SC-007). Nunca no banco em uso nem no da outra empresa. Cronometre cada etapa.

1. **Compose de ensaio**: novo serviço Compose `bps-hml-a-ensaio` (Raw, mesmo
   `compose.publicacao.yaml` da versão publicada), com **as mesmas** `IdTenant`, `IdAmbiente` e
   `BANCO_APP` de A (o marcador precisa conferir), **segredos próprios**, certificado próprio
   ([publicação §5](publicacao.md#5-certificado-de-proteção-de-dados)), `EstadoTenant=Inativo`,
   Isolated Deployments e domínio `ensaio-a.hml.<seu-dominio>`. **Sem** rotinas de cópia. Deploy:
   `postgres` sobe com o banco vazio do `init-db.sh`.
2. **Ponto de recuperação**: em A, crie a conta `antes-<data>@exemplo.invalido`, entre com ela no
   navegador e guarde o cookie de sessão (DevTools); rode **Run manual backup** da rotina `diaria`
   de A; crie a conta `depois-<data>@exemplo.invalido`.
3. **Impressão da outra empresa** (B), antes:

   ```bash
   docker compose -p <appName-B> --env-file /etc/dokploy/compose/<appName-B>/code/.env \
     exec -T postgres bps-impressao-banco.sh > /root/impressao-b-antes.txt
   ```

4. **Alvo errado é recusado**: no Compose de ensaio, §4 passos 2 e 3 (Destination **de A**, a
   cópia do passo 2) e promova com `IdTenant`/`IdAmbiente` **de B** → `ALVO_DIVERGENTE`; o banco do
   ensaio continua sem tabelas.
5. **Restauração correta**: §4 passos 2 a 6 com os ids de A (sem `--substituir`).
6. **Inativa**: login com `antes-…` → empresa indisponível; requisição com o cookie guardado → 401.
7. **Liberação** (§5): `acesso revisar` antes de revogar → `SESSOES_NAO_REVOGADAS`; revogar →
   `quantidadeRevogada` ≥ 1; revisar → lista com `antes-…` e **sem** `depois-…`; reativar; login
   com `antes-…` funciona; o histórico tem os registros `RevogarTodasSessoes` e `RevisarAcesso`
   com o login individual do operador.
8. **B intacta**: repita a impressão de B em `/root/impressao-b-depois.txt` e
   `diff /root/impressao-b-antes.txt /root/impressao-b-depois.txt` sem diferença (sem uso de B
   durante o ensaio).
9. **Encerrar**: exclua o Compose de ensaio **com volumes**; apague as impressões.
10. **Registrar** uma linha em [ensaios-restauracao.md](ensaios-restauracao.md) e corrigir este guia
    onde houve dúvida.

Para B, o mesmo roteiro com `bps-hml-b-ensaio`, `ensaio-b.hml.<seu-dominio>` e a impressão de A.

## 7. Reconstrução após perda da VPS

Só são necessários a cópia no R2 e o registro da instalação fora da VPS.

1. Nova VPS com Dokploy, DNS apontando para ela, painel protegido e Telegram
   ([preparação §3–§5 e §7](preparacao-ambiente.md)); registro de imagens no Dokploy.
2. Para cada empresa, [publicação §3–§5](publicacao.md#3-serviço-compose-raw) com **os mesmos**
   identidade e segredos do registro, a última `VERSAO_IMAGEM` publicada e um **certificado novo**
   (o antigo se perdeu com a VPS); `EstadoTenant=Inativo`; Deploy.
3. Destination da empresa (§2.1) e restauração da cópia mais recente (§4, destino sem tabelas,
   sem `--substituir`), migrations e liberação (§5).
4. Domínio (publicação §8), rotinas de cópia e avisos (§2.2, §3).
5. Como a chave de proteção de dados é nova, **todos os usuários entram de novo** (sessões e
   cookies antigos não valem). A perda de dados é a do intervalo desde a última cópia (RPO 24 h).
