# Capacidade de VPS para múltiplas instalações

Data: 2026-11-26

## Status

**Não decidido.** Esta nota guarda uma análise preliminar para o momento do deploy. Não é ADR e não obriga nenhuma mudança no código atual.

## Contexto

Pela [ADR 0001](../adr/0001-single-tenant-per-deploy.md), cada cliente tem a própria instalação: um projeto Compose com `--project-name` e `.env` privados. Com isso, várias instalações podem rodar no mesmo host, orquestradas pelo Dokploy.

Cenário avaliado: **10 a 15 clientes, com uso de baixo a moderado, em uma única VPS**.

## Estimativa de consumo

Cada instalação mantém 2 containers rodando o tempo todo: `api` e `postgres`. Os containers `migrations` e `operations` só sobem quando são chamados.

| Item | RAM aproximada |
|---|---|
| API .NET 10 (ociosa a moderada) | 150–300 MB |
| PostgreSQL 18 (configuração padrão, banco pequeno) | 80–200 MB |
| **Por cliente** | **~250–500 MB** |
| 15 clientes | ~4–7,5 GB |
| Dokploy (painel, Traefik, Postgres e Redis próprios) + SO | ~1–1,5 GB |
| **Total** | **~5–9 GB** |

Os valores são estimativas. Devem ser confirmados com `docker stats` depois que 2 ou 3 instalações reais estiverem no ar.

## Dimensionamento sugerido

- **4 GB:** cabem 3 ou 4 clientes no máximo.
- **8 GB:** atende ~10 clientes, mas sem folga. Picos de uso ou builds no host podem acionar o OOM killer.
- **16 GB / 4 vCPU: recomendado.** Comporta 15 clientes com margem e permite crescer até ~20–25.

## Cuidados para o deploy

1. **Montar a imagem no CI, não na VPS.** O `infra/compose.yaml` usa `build:`, o que faria cada instalação compilar a mesma imagem (.NET SDK + Node), consumindo 2–3 GB de RAM em cada build. O caminho é publicar a imagem uma vez num registry (ex.: GHCR) e trocar para `image:` com tag versionada no deploy. Isso também permite atualizar os clientes um de cada vez. Para desenvolvimento local, o `build:` continua servindo.
2. **Definir `mem_limit` por container** (ex.: 512 MB na API e 384 MB no Postgres), para que um cliente não derrube os outros.
3. **Backup externo diário:** `pg_dump` de cada banco enviado para um armazenamento fora da VPS (S3, Backblaze etc.). A VPS é ponto único de falha, e o backup semanal do provedor é insuficiente.
4. **Opção para economizar RAM, se precisar:** usar um único servidor PostgreSQL com um banco e um usuário por cliente. Continua sendo "um banco por cliente" e economiza ~1–2 GB, mas perde a atualização e a manutenção independente do Postgres de cada cliente, citada como vantagem na ADR 0001. Com 16 GB, não é necessário.
5. **Custo:** VPS em promoção costuma exigir contrato longo, e a renovação sai bem mais cara. Considere o preço de renovação na comparação.
