---
applyTo: ".github/workflows/**/*.yml,.github/dependabot.yml,infra/**"
---

# Revisão de pipelines e infraestrutura

- Ações fixadas por SHA completo com comentário de versão (`# vX.Y.Z`); imagens externas por digest.
- Permissões mínimas (`permissions: contents: read` por padrão), `timeout-minutes` em cada job.
- Não ignorar manifestos de dependência (`Directory.Packages.props`, `package-lock.json`, `global.json`) nos
  filtros de `paths`.
- Não publicar `.env`, settings locais, relatórios com credenciais ou artefatos com segredo; segredos só em
  `secrets` ou gerados no próprio job.
- Sem IP, domínio ou login real em arquivo versionado: usar placeholders (`.env.example`).
- Compose de publicação: só `image:`, sem `ports:` nem bind mount, credenciais apenas no serviço dono (D40, D50).
- Dependabot só de segurança: `open-pull-requests-limit: 0` em todo ecossistema; não adicionar version updates.
- CodeQL e Dependency Review ficam fora enquanto o repositório for privado sem GitHub Advanced Security
  (decisão D3, 2026-12-10). Não recriar sem decisão registrada.
