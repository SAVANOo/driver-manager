# ADR 0003 — SQLite com WAL e migrações versionadas

## Contexto
Histórico, ignorados, backups e cache precisam de persistência local confiável, com evolução de schema sem perder dados.

## Decisão
`Microsoft.Data.Sqlite` com `Pooling=true`, `journal_mode=WAL`, `busy_timeout=5000` e `synchronous=NORMAL`. Schema versionado via `PRAGMA user_version`, migrações incrementais idempotentes e cópia `.v{n}.bak` antes de qualquer upgrade.

## Consequências
- Menos I/O por operação e leitura concorrente melhor.
- Arquivos `-wal`/`-shm` convivem com o banco (ignorados no git; limpeza via retenção).
- Banco criado por versão mais nova é rejeitado com mensagem clara.
