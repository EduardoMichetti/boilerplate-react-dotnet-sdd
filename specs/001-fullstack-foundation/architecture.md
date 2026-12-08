# Desenho da arquitetura sugerida

Este desenho consolida o plano da fundação no modelo **single-tenant por deploy
(1 instalação de backend + 1 banco PostgreSQL exclusivo da própria aplicação por cliente)**
e registra o desenho de cada incremento (L1 a L4, todos entregues; ver
[Evolução](#evolução-prevista)). Não existe banco apartado de catálogo central
(`platform_catalog`).

## Arquitetura evolutiva (implantação dedicada por cliente)

```mermaid
flowchart LR
    UserA[Usuário do Cliente A] -->|I3: mesma origem| WebA[Frontend web - Cliente A<br/>React + TypeScript]
    WebA -->|I2+: HTTPS / REST| ApiA
    ConsumerA[Consumidor independente] -->|I2+: HTTPS / REST| ApiA
    Operator[Operador autorizado] -->|manutenção restrita| OpsA[Migrations via EF CLI]
    Operator -->|L2: identidade individual| AccessOpsA[Platform.Operations<br/>sem servidor HTTP]

    subgraph StackA[Instalação dedicada — Cliente A no Dokploy / VPS]
        EnvA[Variáveis de ambiente / Secrets no Dokploy<br/>IdTenant, IdAmbiente, StringsConexao__BancoApp]
        subgraph BackendA[Backend: monólito modular ASP.NET Core]
            ApiA[App.Api<br/>transporte, composição e health checks]
            AppA[Platform.Application<br/>casos de uso e portas]
            DomainA[Platform.Domain<br/>regras e modelos centrais]
            InfraA[Platform.Infrastructure<br/>Identity, EF Core e persistência]

            ApiA --> AppA
            AppA --> DomainA
            InfraA -. implementa portas .-> AppA
            InfraA --> DomainA
        end
        DbA[(Banco exclusivo do Cliente A<br/>IdentidadeBancoTenant + contas + permissões + dados)]
    end

    EnvA -. injeta segredos no container .-> ApiA
    ApiA --> InfraA
    InfraA -->|valida marcador do banco e opera| DbA
    OpsA -->|credencial owner apenas no tooling| DbA
    AccessOpsA -->|credencial individual sem DDL| DbA

    subgraph StackB[Instalação dedicada — Cliente B no Dokploy / VPS]
        EnvB[Variáveis de ambiente / Secrets do Cliente B]
        ApiB[Backend exclusivo — Cliente B]
        DbB[(Banco exclusivo do Cliente B)]
        EnvB -.-> ApiB --> DbB
    end

    subgraph Delivery[Entrega e operação]
        CI[GitHub Actions<br/>build, testes e verificações]
        Compose[Docker Compose<br/>ambiente local]
        Deploy[I4: VPS Linux + Dokploy<br/>HTTPS / Traefik e backups externos]
    end

    CI -. valida código e isolamento .-> BackendA
    Compose -. executa localmente .-> StackA
    Deploy -. publica stacks isoladas .-> StackA
    Deploy -. publica stacks isoladas .-> StackB
```

### Regras importantes

- **Sem banco de catálogo central (`platform_catalog`)**: só existe o banco da própria
  aplicação em cada instalação de cliente.
- **Segredos por cliente no Dokploy / VPS (ou cofre externo)**: cada cliente é uma
  aplicação/stack separada no Dokploy, onde suas variáveis de ambiente e segredos são
  configurados e injetados apenas nos containers daquele cliente.
- **Isolamento total de runtime e banco**: O backend do Cliente A não conhece a conexão
  nem o banco do Cliente B. Antes de operar, valida o marcador `IdentidadeBancoTenant`
  gravado no seu banco contra o `IdTenant` e `IdAmbiente` da sua configuração.
- **Contas locais ao banco da instalação**: cada cliente possui suas contas, credenciais,
  permissões e sessões no próprio banco. Email igual em dois clientes não compartilha conta.
- **Migrations fora do startup**: a API não aplica migrations no startup. O tooling executa
  migrations somente após validar a identidade do banco-alvo e a credencial owner.

## Recorte do primeiro incremento (I1)

```mermaid
flowchart LR
    Dev[Desenvolvedor] --> Compose[Docker Compose + .env.local]
    Compose --> Api[App.Api<br/>health e OpenAPI de I1]
    Compose --> Pg[(Banco PostgreSQL da instalação)]

    Operator[Operador autorizado] --> Tool[EF CLI / profile migrations]
    Tool -->|preflight + migration em AcessoTenantDbContext| Pg

    Api -->|readiness: valida configuração e marcador IdentidadeBancoTenant| Pg
    Api -. sem endpoints de conta,<br/>login ou negócio em I1 .-> NoRoutes[Sem superfície de usuário]

    CI[Checks mínimos antes da integração] --> Tests[Testes unitários,<br/>contratuais e de integração]
    Tests -->|PostgreSQL real descartável<br/>simulando 2 instalações A e B| TestPg[(PostgreSQL de teste<br/>via Testcontainers)]
```

I1 entrega backend executável, `AcessoTenantDbContext` com marcador da instalação e
modelo/migrations de usuários e permissões, execução local via Docker Compose, testes
com PostgreSQL real (validando duas bases independentes A e B) e checks de backend.
Não inclui banco de catálogo central, frontend, login HTTP, painel, endpoints de conta
ou módulo de negócio.

## L2/I2 — design sobre a base entregue

O [plano vigente](plan.md) adiciona cinco operações de acesso HTTP, store de sessão
no próprio banco, autorização atual e host operacional pontual. Nada abaixo é
implementado pelo comando de planejamento.

```mermaid
flowchart LR
    Consumer[Consumidor com cookie jar e CSRF] --> Http[App.Api - Access<br/>login, logout, me, context, antiforgery]
    Http --> Cases[Platform.Application - Access<br/>casos de uso e portas]
    Cases --> Adapter[Platform.Infrastructure<br/>Identity e persistência local]
    Adapter --> Db[(PostgreSQL da instalação<br/>contas, concessões, sessões e auditoria)]
    Http --> Keys[Data Protection<br/>key ring privado da instalação]
    Operator[Operador autorizado] --> Host[Platform.Operations<br/>processo pontual, sem HTTP]
    Host --> Cases
    Probe[Health e OpenAPI<br/>fora do lookup de sessão] --> Ready[Readiness<br/>marcador, versão e proteção de chaves]
    Ready --> Db
    Ready --> Keys
```

Runtime API, operador de acesso e owner de migrations têm credenciais distintas.
P0 bloqueia login se essa separação não estiver efetiva, inclusive na configuração
local. O host operacional não entra na imagem da API. O esquema nasce de uma
migration inicial única com o modelo completo.
Contas/permissões/sessões compartilham metadados auditáveis; operador tem identidade
individual, e o histórico operacional permanece imutável. Usuário mantém a herança
Identity e implementa o contrato comum; entidades próprias herdam `EntidadeAuditavel`.
Ver [ADR 0002](../../docs/adr/0002-sessoes-e-operacao-acesso-local.md).

## L2.1 — reabertura da L2: sessão por inatividade e teto absoluto

Priorizada antes da L3 ([plano](plan.md), research D31–D33). A sessão expira no que
ocorrer primeiro: inatividade (padrão 30 min, 5–240) ou teto absoluto contado do login
(padrão 600 min, 30–720), ambos fixados na emissão. A decisão continua no servidor e no
banco da instalação; o cookie e o ticket expiram no teto e não são reemitidos por uso.

```mermaid
sequenceDiagram
    participant C as Navegador / consumidor
    participant A as App.Api (pipeline G2)
    participant S as Store de sessão (Retrieve)
    participant F as FiltroRegistroUsoSessao
    participant D as PostgreSQL da instalação
    C->>A: requisição protegida + cookie
    A->>S: validar referência
    S->>D: ler sessão (UltimoUsoEm, janela, teto, revogação)
    alt agora ≥ min(UltimoUsoEm + janela, teto) ou revogada
        S-->>A: sem sessão → 401 (não renova)
    else válida
        A->>A: instalação ativa, CSRF, autorização (negação → não renova)
        A->>F: aceita
        opt agora − UltimoUsoEm ≥ 60 s
            F->>D: UltimoUsoEm = agora (Versao esperada; conflito descartado)
        end
        F->>A: handler
    end
```

Login cria a sessão com `UltimoUsoEm = CriadoEm`; logout e revogações seguem a L2 e
repetem quando o conflito vem só de um registro de uso. A migration inicial única é
regenerada (sem dados publicados). Ver ADR 0002 (revisão na L2.1).

## L3/I3 — design sobre a L2.1

O [plano vigente](plan.md) acrescenta a interface web servida pela própria API e a
composição de módulos em compilação, sobre o modelo de sessão da L2.1. A interface faz
nova entrada no próprio local quando a sessão expira (conteúdo escondido, estado da aba
preservado em memória, diálogo de credenciais) e mostra permissões com a descrição
declarada em código. Nada abaixo é implementado pelo planejamento.

```mermaid
flowchart LR
    Browser[Navegador<br/>SPA React, estado só em memória<br/>nova entrada no próprio local] -->|mesma origem| Api[App.Api]
    Api --> Static[Interface<br/>wwwroot, CSP, cache, fallback restrito]
    Api --> Public[GET /api/v1/tenant<br/>id, nome, buildId]
    Api --> Access[Access L2/L2.1<br/>login, logout, me, context + modules, permissionDetails]
    Api --> ModGroup["/api/v1/modules/idModulo<br/>fora do OpenAPI servido"]
    Comp[App.Composition<br/>lista única de módulos] --> Api
    Comp --> Ops[Platform.Operations]
    Comp --> Mods[Módulos: Contratos + implementação]
    Mods --> Base[Platform.Modules<br/>declaração, validação, catálogo efetivo]
    ModGroup --> Mods
    Access --> Db[(PostgreSQL da instalação)]
    Public --> Db
```

A fundação nunca referencia módulos; módulos consomem outros módulos só por
`*.Contracts`. O catálogo de permissões (fundação + módulos) é o mesmo na API e no
operador. Módulos não têm dados na L3. Ver ADRs 0004/0005 (a redigir no gate Q0).

## L4/I4 — publicação e recuperação (entregue na homologação)

Cada empresa é um serviço **Docker Compose Raw** próprio no Dokploy, numa VPS Linux,
publicado em `https://<letra>.hml.<domínio>`. Decisões em
[ADR 0008](../../docs/adr/0008-publicacao-e-recuperacao-no-dokploy.md) (research D40–D51);
guias de operação em [docs/operacao/](../../docs/operacao/).

```mermaid
flowchart LR
    Dev[Commit na main] --> Pub[publicacao-imagens.yml<br/>Backend CI + Frontend CI verdes]
    Pub -->|tag sha-12hex, nunca sobrescrita| GHCR[(GHCR privado<br/>bps-api, bps-migrations,<br/>bps-operations, bps-postgres)]

    Internet[Navegador / consumidor] -->|HTTPS, 308 de HTTP| Traefik[Traefik do Dokploy<br/>Let's Encrypt]

    subgraph VPS[VPS Linux + Dokploy]
        Traefik
        subgraph RedeA[Rede isolada da empresa A]
            ApiA[api<br/>REDE_PROXY_CIDR = sub-rede desta rede]
            PgA[(postgres<br/>bps-postgres + scripts privilegiados)]
            AgA[agendador<br/>ocioso, login do agendador]
            ProfA[migrations / operations<br/>profiles pontuais por SSH]
            ApiA --> PgA
            AgA --> PgA
            ProfA --> PgA
        end
        subgraph RedeB[Rede isolada da empresa B]
            ApiB[api] --> PgB[(postgres)]
            AgB[agendador] --> PgB
        end
        Sched[Schedule Job semanal<br/>docker exec sessao limpar] --> AgA
        Sched --> AgB
        Backup[Rotinas de cópia do Dokploy<br/>diaria, semanal, pre-atualizacao] --> PgA
        Backup --> PgB
    end

    Traefik --> ApiA
    Traefik --> ApiB
    GHCR -. pull com token read:packages .-> VPS
    Backup -->|token restrito por bucket| R2A[(R2: bucket de A)]
    Backup -->|token restrito por bucket| R2B[(R2: bucket de B)]
    Backup -. falha .-> Tg[Telegram<br/>canal privado]
    AgA -. falha da limpeza, sem segredo .-> Tg
```

- **Isolamento**: Compose, rede, banco, segredos, certificado de proteção de dados, bucket,
  token, rotinas de cópia, Schedule Job e login do agendador próprios por empresa. O Traefik
  entra na rede de cada empresa; a `api` não fica na rede compartilhada do Dokploy.
- **Versão validada**: só imagens publicadas pelo workflow da `main`, com os dois CIs verdes;
  o Compose usa somente `image:` com `VERSAO_IMAGEM` explícita, sem portas publicadas nem bind
  mount (conferido no CI).
- **Banco**: `bps-postgres` traz o `init-db.sh` e os scripts privilegiados (preparo e promoção
  da restauração, reaplicação de privilégios, impressão, preparo do agendador). A restauração
  nunca vai ao banco em uso: preparo `<banco>_restauracao`, conferência do marcador, privilégios
  reaplicados e promoção preservando o anterior.
- **Atualização** (FR-015, FR-032): pausa curta com `EstadoTenant=Inativo`, cópia
  `pre-atualizacao`, passo privilegiado quando a versão exige, migration incremental, Deploy da
  versão nova; falha da migration volta à versão anterior sem restaurar, falha depois dela
  restaura a cópia e libera com `sessao revogar-todas` e `acesso revisar`.
- **Agendador** (v2): serviço sempre ativo e ocioso; o Schedule Job do Dokploy faz `docker exec`
  de `sessao limpar` com o login do grupo `<banco>_agendador`, que não executa nenhum outro
  comando. Falhas avisam no Telegram só com tenant, código e operação.

## Evolução prevista

| Incremento | Acréscimo principal |
|---|---|
| L1 / I1 — entregue | Backend, marcador da instalação, persistência e migrations de usuários/acesso, Compose e validação de backend. |
| L2 / I2 — entregue | Login/logout e contexto na instalação do cliente, sessão revogável e procedimento restrito de contas/permissões. |
| L2.1 — entregue | Sessão por inatividade + teto absoluto, registro de uso limitado, migration inicial regenerada (SC-002 revisado). |
| L3 / I3 — entregue | Interface web de acesso servida pela API e extensão modular validada (SC-001, SC-004). |
| L4 / I4 — entregue na homologação | Publicação por empresa no Dokploy/VPS, cópias externas, restauração validada, atualização com migration incremental e agendador (SC-007, SC-008). |
| Produto derivado — antes de produção | Ambiente de produção próprio, repetição do SC-007 por operador que não escreveu os guias e monitoramento externo do agendador. |

**Referência:** [plano de implementação](./plan.md) e [especificação](./spec.md).
