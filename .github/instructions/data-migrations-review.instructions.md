---
applyTo: "backend/src/Platform.Infrastructure/Persistence/**"
---

# Revisão de dados e migrations

- Mapeamento em `IEntityTypeConfiguration<T>` dedicado, com tamanho, precisão, nulabilidade, índices e
  relacionamentos explícitos.
- Nomes conforme a Constituição IX: PK `Id<Entidade>` (UUID v7 gerado no servidor), FK
  `FkId<Entidade>[Papel]` só na persistência, tabelas em snake_case, constraints e índices com prefixo
  `pk_`/`fk_`/`ix_`/`uq_`/`ck_` em minúsculas e até 63 caracteres. Todo campo com `.HasComment(...)`.
- Instantes em `timestamptz`, UTC, precisão de microssegundos; sem `now()` ou default de relógio do banco.
- Migrations pequenas, retrocompatíveis e próprias para rolling update: preferir adições nullable e
  transição em mais de uma entrega. Remoção ou renomeação direta exige plano de compatibilidade e rollback
  sem perda de dados.
- Mudança incompatível de tipo de identificador: não descartar e recriar a coluna com o mesmo nome.
- `Up()` e `Down()` coerentes; o `Down` destrutivo considera todas as colunas adicionadas; migration editada
  à mão mantém o snapshot coerente.
- O runtime não tem DDL: nada de `EnsureCreated`, `Migrate()` no startup ou SQL de esquema fora de migration.
- Paginação e agregação executadas no banco; nunca materializar coleção ilimitada para paginar ou agrupar.
- Ordenação temporal explícita pelo timestamp, com `Id*` só como desempate.
- Migration nova ou alterada: validar com a imagem `infra/docker/Dockerfile.migrations` e o roteiro de
  restauração (`infra/scripts/verificar-restauracao.sh`, também no CI).
