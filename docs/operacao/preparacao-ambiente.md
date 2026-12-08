# Preparação do ambiente de homologação (L4)

**Para quem**: o mantenedor, partindo só de uma conta de VPS na Hostinger.
**Resultado**: tudo o que a [Phase 32](../../specs/001-fullstack-foundation/tasks.md) precisa
para publicar A e B — VPS com Dokploy protegido, domínio com os endereços `hml`, armazenamento
de cópias no Cloudflare R2, canal de aviso no Telegram, credencial de leitura do registro de
imagens e o registro privado dos segredos fora da VPS
([quickstart §13](../../specs/001-fullstack-foundation/quickstart.md#13-l4--pré-requisitos-fornecidos-pelo-mantenedor)).

> **Regra de ouro**: nenhum token, senha ou chave vai para o repositório, para o chat com o
> assistente ou para print compartilhado. Tudo o que for segredo vai direto para o registro
> privado (passo 1). Ao relatar o andamento, cite só nomes (bucket, domínio, versão).

**Onde rodar cada bloco**: `powershell` roda no PC (Windows); `bash` roda no terminal **da VPS**,
depois do `ssh root@<IP-da-VPS>`, com o prompt `root@…`. O PC não tem `docker` da VPS nem os
arquivos dela, e a VPS não tem `pwsh`.

## Estado atual (atualizado em 2026-12-07)

Ambiente de referência: **Dokploy** v0.31.7 sobre **Ubuntu 26.04 LTS**. O domínio e o IP da VPS
não ficam no repositório: estão no registro privado (`bps-infra`) e aparecem neste guia como
`<seu-dominio>` e `<IP-da-VPS>`.

| # | Passo | Estado |
|---|---|---|
| 1 | Registro privado (Bitwarden, pastas `bps-infra`, `bps-hml-a`, `bps-hml-b`) | ✅ feito |
| 2 | Chave SSH `ed25519` no Windows | ✅ feito |
| 3 | VPS com Dokploy (instalado via SSH, senha root redefinida no hPanel) | ✅ feito |
| 4 | Domínio comprado na Hostinger; DNS `painel` e `*.hml` como A | ✅ feito |
| 5 | Painel em HTTPS (Let's Encrypt), 2FA no Dokploy, firewall da Hostinger (22, 80, 443) | ✅ feito |
| 6 | Cloudflare R2: buckets `bps-hml-a-copias` e `bps-hml-b-copias`, tokens por bucket (sonda aprovada na T248), regras de expiração em ambos (refeitas na T250 com o prefixo `<appName>_postgres/…`) | ✅ feito |
| 7 | Bot do Telegram e notificação de teste | ✅ feito |
| 8 | Token GitHub `read:packages` | ✅ feito |
| 9 | Conferência final | ✅ feito (2026-12-03) |

> **Mudança em relação à versão anterior deste guia**: o domínio foi comprado na **Hostinger**, e
> o DNS fica na zona da Hostinger, não na Cloudflare. A Cloudflare fica só com o R2. Os registros
> são os mesmos e a regra de nuvem cinza não se aplica (ela só existe na Cloudflare).

---

## Visão geral

| # | Passo | Onde | Custo aproximado |
|---|---|---|---|
| 1 | Registro privado dos segredos | Bitwarden | grátis |
| 2 | Chave SSH | seu Windows | — |
| 3 | VPS com Dokploy | Hostinger (hPanel) | plano atual |
| 4 | Domínio e DNS | Hostinger | ~R$ 40 a 80/ano (`.com`) |
| 5 | Painel do Dokploy protegido | Dokploy + firewall da Hostinger | — |
| 6 | Cópias no R2 | Cloudflare R2 | grátis até 10 GB/mês |
| 7 | Aviso no Telegram | Telegram | grátis |
| 8 | Leitura do registro de imagens | GitHub | grátis (hoje) |
| 9 | Conferência final | — | — |

---

## 1. Registro privado dos segredos (fora da VPS)

A spec exige que a identidade e os segredos de cada instalação estejam guardados **fora da VPS
e fora do bucket de cópias**, para reconstruir uma empresa se a VPS for perdida (FR-031). A
ferramenta é sua escolha; a sugestão é o **Bitwarden** (gratuito, com 2FA).

1. Crie a conta e ative a verificação em duas etapas.
2. Crie as **pastas** `bps-infra` (contas de serviços), `bps-hml-a` e `bps-hml-b` (uma por empresa).
   No cofre, use **+ Adicionar → Pasta**. Ao criar cada item (Credencial ou Anotação), escolha a
   pasta no campo **Pasta**.
3. Ao longo deste guia, cada item marcado com 🔐 vai para a pasta indicada.

O que cada pasta de empresa terá ao fim da Phase 32 (sem valores aqui):
`IdTenant`, `IdAmbiente`, `NomeExibicaoTenant`, `BANCO_APP`, endereço `hml`,
`SENHA_SUPERUSUARIO_POSTGRES`, `SENHA_OWNER`, `SENHA_RUNTIME`, login e senha do operador,
login e senha do agendador (v2) e a chave do R2 da empresa. A chave e o certificado de proteção
de dados **não** entram: numa VPS nova gera-se outra e todos entram de novo.

## 2. Chave SSH (no seu Windows)

No PowerShell:

```powershell
ssh-keygen -t ed25519 -C "mantenedor-bps"
# no campo "Enter file in which to save the key", aperte só Enter (caminho padrão)
# depois, defina uma frase-senha
Get-Content $env:USERPROFILE\.ssh\id_ed25519.pub
```

A linha exibida começa com `ssh-ed25519` e é a chave **pública**: é ela que vai para a Hostinger.
🔐 A frase-senha vai para `bps-infra`. A chave privada (arquivo sem `.pub`) nunca sai do seu
computador.

## 3. VPS com Dokploy (Hostinger)

### 3.1 Conferir o plano e o sistema

No hPanel → **VPS → Visão geral**, veja o sistema (`Ubuntu`), a memória e o disco. Para A, B e os
ensaios rodando ao mesmo tempo, **8 GB de RAM** é o recomendado
([nota de capacidade](../notas/capacidade-vps.md)).

### 3.2 Verificar se o Dokploy já está instalado

No navegador, abra `http://<IP-da-VPS>:3000`.

- **Abriu a tela de configuração do Dokploy** → vá ao 3.3.
- **Não abriu** → instale por SSH (abaixo). Não é preciso reinstalar a VPS: o Dokploy roda
  dentro dela, não no seu computador.

**Instalar por SSH** (a VPS precisa estar vazia ou sem nada que você queira manter):

```powershell
ssh root@<IP-da-VPS>
```

Se pedir senha, use a senha do root. Se ela não for conhecida, redefina em **hPanel → VPS →
Visão geral → Redefinir senha** (link "Esqueceu a senha root?") e guarde a nova em `bps-infra`.
Depois, já dentro do servidor:

```bash
curl -sSL https://dokploy.com/install.sh | sh
```

Leva alguns minutos. Quando terminar, abra `http://<IP>:3000`.

> **Sobre a versão do Ubuntu**: a VPS estava com Ubuntu 26.04 LTS e o instalador funcionou. O
> template da Hostinger com Dokploy é o **Ubuntu 24.04**; se um dia precisar do caminho "pronto",
> ele apaga a VPS (SO e painel → Ubuntu 24.04 with Dokploy). Não é necessário agora.

### 3.3 Criar o administrador

Quem acessa `http://<IP>:3000` primeiro cria o administrador. Faça isso logo após a instalação:
email seu, nome, senha forte (🔐 `bps-infra`, item "Dokploy admin"). Se aparecer um assistente
("Let's get your first app live"), clique em **Get started** e saia sem criar nenhum projeto: o
passo de teste não é necessário.

### 3.4 Versão

O plano exige Dokploy **v0.31.6 ou mais novo**. Confira em **Settings → Web Server** (aparece
também no rodapé do menu). Versão atual validada: **v0.31.7**.

### 3.5 Verificação em duas etapas (2FA) do Dokploy

Ativação: menu da conta (canto inferior esquerdo, **Account**) → **Profile** → opção de
autenticação em duas etapas.

- **Issuer**: o nome que aparece no app autenticador. Use `Dokploy` ou `Dokploy BPS`. Não é segredo.
- Escaneie o QR code com o app do celular (Google Authenticator, Microsoft Authenticator). Digite
  o código de 6 dígitos para confirmar.
- Se aparecerem **códigos de recuperação**, guarde-os em `bps-infra`. Sem eles, perder o celular
  pode trancar o painel.
- A **chave manual** (ao lado do QR) é um segredo: não cole em lugar nenhum fora do app.

### 3.6 Testar o SSH com a chave

```powershell
ssh root@<IP-da-VPS>
docker version
exit
```

Se pedir a frase-senha da chave (e não a senha do root), a chave está funcionando.

## 4. Domínio e DNS (Hostinger)

O domínio foi comprado na Hostinger e o DNS fica na mesma zona. Não precisa da Cloudflare para isso.

1. Confirme no hPanel, em **Domínios**, que o domínio está ativo.
2. Abra a **Zona DNS** do domínio e crie dois registros **tipo A**, ambos apontando para o IP
   da VPS:

   | Tipo | Nome | Conteúdo | TTL |
   |---|---|---|---|
   | A | `painel` | `<IP-da-VPS>` | 300 (padrão) |
   | A | `*.hml` | `<IP-da-VPS>` | 300 (padrão) |

   O curinga `*.hml` cobre `a.hml`, `b.hml`, `ensaio-a.hml` e `ensaio-b.hml`. A Hostinger aceitou
   o curinga. Se um dia recusar, crie um registro para cada nome.

3. Confira no PowerShell:

   ```powershell
   Resolve-DnsName painel.<seu-dominio>
   Resolve-DnsName a.hml.<seu-dominio>
   ```

   Os dois devem responder o IP da VPS.

## 5. Painel do Dokploy protegido

### 5.1 HTTPS no painel

1. Dokploy → **Settings → Web Server** → campo **Domain**: `painel.<seu-dominio>`.
2. Em **Let's Encrypt Email**, seu email.
3. Ligue **HTTPS** (chave ligada) e, em **Certificate Provider**, deixe **Let's Encrypt**. Salve.
4. Espere um ou dois minutos e abra `https://painel.<seu-dominio>`.

O aviso em vermelho sobre "GitHub Apps" pode ser ignorado: as imagens vêm do registro de imagens,
não de deploy automático pelo GitHub.

### 5.2 Fechar a porta 3000 (firewall da Hostinger)

Antes de mexer, confirme que a porta **22** está na lista, senão você perde o acesso ao servidor.

1. hPanel → VPS → **Segurança → Firewall** → crie uma configuração com estas regras de entrada,
   todas TCP e origem "qualquer":

   | Porta | Para quê |
   |---|---|
   | 22 | SSH |
   | 80 | Let's Encrypt e redirecionamento para HTTPS |
   | 443 | Aplicação e painel |

2. Aplique à VPS.
3. Teste: `http://<IP>:3000` **não** abre; `https://painel.<seu-dominio>` abre; `ssh root@<IP>`
   conecta.

Use o firewall **da Hostinger**, não o `ufw` dentro da VPS: o Docker abre portas por fora do `ufw`.

## 6. Cópias no Cloudflare R2

A Cloudflare é usada **só** para o R2 (armazenamento das cópias). O DNS não fica lá.

### 6.1 Conta e ativação

1. Crie a conta em `dash.cloudflare.com` e ative a **verificação em duas etapas**. Guarde a senha
   em `bps-infra`.
2. Menu lateral → **Storage & databases → R2 Object Storage**. Ative o R2. A Cloudflare pode
   pedir um meio de pagamento; o uso previsto fica na cota gratuita (10 GB/mês).
3. Anote o **Account ID** (aparece na página do R2) em `bps-infra`. O endpoint é
   `https://<Account-ID>.r2.cloudflarestorage.com`.

### 6.2 Buckets

1. **+ Create bucket** duas vezes: `bps-hml-a-copias` e `bps-hml-b-copias`, classe **Standard**.
2. Em cada bucket → **Settings**, confira que **Public Access** está **Disabled**.

### 6.3 Tokens de acesso (um por bucket)

Os tokens são criados **dentro do R2**, em **R2 Object Storage → API Tokens** (não pelos botões
"Create Account API token" ou "Create User API token" da tela geral de tokens da Cloudflare).

Dica para achar a página: use a **busca rápida** (Ctrl+K) e digite `R2 API tokens`.

Para cada bucket, clique em **Create Account API token** e preencha:

- **Token name**: `bps-hml-a-copias` (ou `bps-hml-b-copias`).
- **Permissions**: **Object Read & Write**.
- **Specify bucket(s)**: **Apply to specific buckets only** → só o bucket correspondente.
- **TTL**: **Forever** (ou anote a data de renovação).
- **Client IP Address Filtering**: deixe **vazio**. O Dokploy não tem IP de origem fixo.

Ao criar, copie o **Access Key ID** e o **Secret Access Key** para a pasta da empresa
(`bps-hml-a` ou `bps-hml-b`). O segredo aparece **uma única vez**. Se perder, apague o token e crie
outro com as mesmas regras. A tela mostra três valores; guarde os dois certos:

| Valor na tela | Tamanho | Uso |
|---|---|---|
| **Access Key ID** | 32 caracteres | Destination do Dokploy e sonda |
| **Secret Access Key** | 64 caracteres | Destination do Dokploy e sonda |
| Token value | outro tamanho | **não** é usado |

O token "Account" é o recomendado pela própria Cloudflare para sistemas de produção, porque
continua ativo mesmo se você sair da organização.

#### Sonda do token (uma vez por token)

O botão **Test** da Destination do Dokploy só **lista** o bucket. A sonda
[`infra/scripts/sonda-r2.sh`](../../infra/scripts/sonda-r2.sh) prova o resto, com o próprio
token: ele **grava, lista e apaga** no bucket da empresa (a retenção do Dokploy apaga cópias
antigas) e é **negado (403)** no bucket da outra empresa. Rode ao criar o token de cada empresa
e a cada token novo (renovação, troca, reconstrução).

1. No PC, na pasta do repositório, copie o script para a VPS:

   ```powershell
   scp infra/scripts/sonda-r2.sh root@<IP-da-VPS>:/root/
   ```

2. Na VPS, uma execução por token. O script pede o Account ID, a Access Key ID e a Secret Access
   Key (a Secret não aparece enquanto você cola) e confere os tamanhos antes de chamar o R2:

   ```bash
   bash /root/sonda-r2.sh bps-hml-a-copias bps-hml-b-copias   # token de A
   bash /root/sonda-r2.sh bps-hml-b-copias bps-hml-a-copias   # token de B
   rm /root/sonda-r2.sh
   ```

   Esperado, em cada execução: `OK GRAVA`, `OK LISTA`, `OK APAGA`, `OK APAGADO`,
   `OK NEGADO em <outro bucket> (403)` e, por fim, `SONDA APROVADA`. Qualquer `FALHA` interrompe
   e diz o motivo. `ISOLAMENTO: … LISTOU` significa que o token alcança os dois buckets: refaça-o
   com **Apply to specific buckets only**. A sonda usa a imagem `rclone/rclone:1.76.0` e não
   grava as chaves em disco.

### 6.4 Regras de expiração (segunda barreira de retenção)

> **Crie estas regras só depois do Compose da empresa existir no Dokploy.** O Dokploy grava as
> cópias em `<appName>_postgres/<prefixo>/<timestamp>.sql.gz`, e o `<appName>` (com o sufixo
> aleatório que aparece depois do Save) só é conhecido depois de criar o serviço Compose
> ([publicação §3](publicacao.md#3-serviço-compose-raw)). Uma regra com o prefixo `diaria/`
> sozinho **não casa** com nenhuma cópia e não expira nada (achado da T250). Ordem por empresa:
> bucket e token (§6.2–§6.3) → Compose → regras.

No bucket da empresa → **Settings → Object lifecycle rules → Add rule**, uma por rotina:

| Nome da regra | Prefixo | Delete uploaded objects after |
|---|---|---|
| `diaria` | `<appName>_postgres/diaria/` | 9 Days |
| `semanal` | `<appName>_postgres/semanal/` | 35 Days |
| `pre-atualizacao` | `<appName>_postgres/pre-atualizacao/` | 35 Days |

Deixe marcados só **Delete uploaded objects after**. As opções de abortar uploads incompletos e
de mover para Infrequent Access ficam desmarcadas.

As regras dependem do `appName`: se o Compose da empresa for recriado (por exemplo, na
[reconstrução](recuperacao.md#7-reconstrução-após-perda-da-vps)), crie as três de novo com o
prefixo novo e mantenha as antigas até a pasta antiga esvaziar (35 dias); depois, apague-as.
O Compose de **ensaio** não ganha regras: a pasta dele no bucket é apagada à mão ao fim do ensaio.

## 7. Aviso no Telegram

1. No Telegram, abra **@BotFather** → `/newbot` → nome `BPS Avisos` e um usuário terminado em `bot`.
   Copie o **token** (🔐 `bps-infra`).
2. Abra a conversa com o seu bot e envie qualquer mensagem (ex.: `oi`).
3. No navegador, abra `https://api.telegram.org/bot<TOKEN>/getUpdates` e procure
   `"chat":{"id":…}`. Esse número é o **id do chat** (🔐 `bps-infra`). Depois, apague essa URL do
   histórico do navegador (ela contém o token).
4. No Dokploy → **Settings → Notifications → Add → Telegram**: token e id do chat; marque o evento
   **Database Backup**; deixe o campo **Message Thread ID** vazio (ele só serve para tópicos de grupos);
   clique em **Test Notification** e confira a mensagem no Telegram; depois clique em **Create**.

O mesmo bot e chat serão usados pelo aviso de falha da limpeza agendada (v2, D51).

## 8. Leitura do registro de imagens (GitHub)

As imagens são publicadas pelo CI no GitHub Container Registry (ghcr.io) a partir da Phase 31; o
Dokploy só precisa **ler**. Hoje o GitHub não cobra armazenamento nem tráfego de imagens de
container, mesmo privadas (conferir de novo se a cobrança mudar).

1. GitHub → foto do perfil → **Settings → Developer settings → Personal access tokens →
   Tokens (classic) → Generate new token (classic)**.
2. Nome `dokploy-leitura-imagens`; expiração de 1 ano (anote a data para renovar); escopo
   **somente `read:packages`**. Copie o token (🔐 `bps-infra`).
3. Ative a verificação em duas etapas da conta GitHub, se ainda não estiver ativa.

Depois que o CI publicar as imagens pela primeira vez:

4. **Pacotes privados.** GitHub → seu perfil → aba **Packages**. Na v1, os quatro pacotes (`bps-api`,
   `bps-migrations`, `bps-operations`, `bps-postgres`) **nasceram públicos**, ao contrário do
   padrão da documentação do GitHub; a visibilidade do pacote independe da do repositório. Para
   cada um: selecione o pacote → **Package settings → Danger Zone → Change visibility → Private**.
   Confira com o filtro
   **Visibility: Private**, que deve listar os quatro.
5. **Registro no Dokploy**: **Settings → Registry → Add Registry**:

   | Campo | Valor |
   |---|---|
   | Registry Name | `ghcr.io` (é só um rótulo) |
   | Username | seu usuário do GitHub (o dono das imagens) |
   | Password | o token `dokploy-leitura-imagens` (`read:packages`) |
   | Image Prefix | vazio |
   | **Registry URL** | **`ghcr.io`**, só o hostname, sem `https://` |
   | Server | vazio (autentica na própria VPS) |

   **Test Registry** deve passar; depois, **Create**. Os campos Registry Name e Registry URL
   parecem a mesma coisa, mas só o segundo conta: com ele vazio, o Dokploy tenta o Docker Hub e
   falha com “malformed HTTP Authorization header”. O token clássico só com `read:packages` basta.

O Deploy do Dokploy usa esse registro para baixar `api` e `postgres`. As imagens dos profiles
(`migrations`, `operations`) são baixadas à parte por SSH, com um login temporário
([recuperação, início](recuperacao.md)).

## 9. Conferência final

Marque cada item e me diga só os **nomes** (nunca os valores):

- [x] Registro privado com as pastas `bps-infra`, `bps-hml-a`, `bps-hml-b` e 2FA.
- [x] SSH na VPS com a chave; `docker version` responde.
- [x] Dokploy ≥ v0.31.6 em `https://painel.<seu-dominio>`, com 2FA; porta 3000 fechada.
- [x] Firewall da Hostinger só com 22, 80 e 443.
- [x] `painel`, `a.hml`, `b.hml`, `ensaio-a.hml` e `ensaio-b.hml` resolvem para o IP da VPS.
- [x] Buckets `bps-hml-a-copias` e `bps-hml-b-copias` com acesso público desligado, cada um com um
      token guardado na pasta da empresa e a sonda aprovada (§6.3). As três regras de expiração
      vêm depois do Compose (§6.4).
- [x] Bot do Telegram com notificação de teste recebida pelo Dokploy.
- [x] Token clássico `read:packages` guardado.

Com isso a Phase 32 pode começar assim que a v1 (Phase 31) tiver as imagens publicadas.

## Dúvidas frequentes

**Preciso comprar hospedagem além da VPS?** Não. A VPS é a hospedagem: é a máquina onde rodam o
Dokploy e os apps. Só falta o **domínio**, que é o endereço (ex.: `seunome.com`).

**Preciso comprar domínio?** Sim. Domínio gratuito da Hostinger não existia na conta. A Cloudflare
vende domínios pelo preço de custo (não é grátis). Qualquer registrador serve, desde que você
consiga criar registros DNS.

**Posso usar um domínio gratuito de subdomínio (DuckDNS e similares)?** Não recomendado para a
L4: geralmente não dão `*.hml` para várias empresas, e não verificamos as regras para certificado.

**O Dokploy é uma instalação local no meu PC?** Não. Ele roda dentro da VPS. O IP
`http://<IP>:3000` só abre depois que ele estiver instalado na VPS.

**Por que não reinstalar a VPS?** Não é necessário para instalar o Dokploy. Só o template pronto
da Hostinger reinstala o sistema.

**Qual a diferença entre a chave SSH e a senha do root?** A chave é a forma de entrar sem senha
(é o que o guia usa). A senha do root continua existindo, e serve para o primeiro acesso e para
recuperação.

**Para que servem as palavras de recuperação do 2FA?** São os códigos para entrar se você perder o
celular. Guarde em `bps-infra`. Não são a "chave do autenticador".

**O que é a "chave do autenticador" no Bitwarden?** É a chave secreta do 2FA de um serviço. Você
só precisa dela se quiser que o Bitwarden gere os códigos. Recomendado: deixar em branco e usar o
app do celular, para que o cofre não guarde a senha e o segundo fator juntos.

**O token do R2 deu erro ou não encontro a tela.** Use a busca rápida (Ctrl+K) com `R2 API tokens`.
Não use os botões de tokens gerais da tela de Account/User API tokens.

**Esqueci a senha do root.** hPanel → VPS → Visão geral → **Redefinir senha**. Depois, o acesso pelo
console web da Hostinger também funciona.

## Problemas comuns

| Sintoma | Causa provável | O que fazer |
|---|---|---|
| `http://<IP>:3000` não abre | Dokploy não instalado | instalar por SSH (passo 3.2) |
| Certificado do painel não sai | DNS não propagou ou porta 80 fechada | `Resolve-DnsName`; liberar 80 no firewall da Hostinger |
| `ssh` pede a senha do root e não entra | senha esquecida | redefinir no hPanel (passo 3.2) |
| `Resolve-DnsName` não responde | DNS ainda propagando | esperar e repetir |
| R2 pede cartão | verificação da Cloudflare | cadastrar; uso previsto fica na cota gratuita |
| `getUpdates` volta `"result":[]` | nenhuma mensagem enviada ao bot | mandar uma mensagem ao bot e recarregar |
| Perdeu o segredo de um token do R2 | aparece uma vez só | apagar o token e criar outro com as mesmas regras |
