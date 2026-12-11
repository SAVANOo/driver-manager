# driver-manager

Um gerenciador pessoal de drivers nativo para Windows (**C# / .NET 9**), estruturado com motor compartilhado (`DriverManager.Core`), interface de linha de comando (`DriverManager.Cli`) e painel web local (`DriverManager.Web`) integrado ao **Savano IDP**.

## Pré-requisitos
- Windows 10 / 11 (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Privilégios de Administrador apenas para comandos que alteram drivers (`backup`, `update`, `install`, `rollback`). Comandos de leitura e `--dry-run` rodam sem elevação.

## Build e Testes
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1
dotnet test DriverManager.sln
```

## Interface Web & Savano IDP
O projeto segue o contrato `savano.app.json` (`Rule 7.1`) na porta `4320`:
- **Healthcheck:** `http://127.0.0.1:4320/api/health`
- **Dashboard Web:** `http://127.0.0.1:4320`
- Para iniciar manualmente fora do IDP:
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/start.ps1
  ```

## Comandos CLI

```powershell
# Ajuda geral
dotnet run --project src/DriverManager.Cli -- --help

# 1. Inventário PnP e drivers instalados (sem Admin)
dotnet run --project src/DriverManager.Cli -- inventory --limit 20
dotnet run --project src/DriverManager.Cli -- inventory --class Display --json
dotnet run --project src/DriverManager.Cli -- inventory --faulty-only

# 2. Scanner de atualizações, falhas e game runtimes (sem Admin)
dotnet run --project src/DriverManager.Cli -- scan --include-games
dotnet run --project src/DriverManager.Cli -- scan --policy latest --online --include-catalog

# 3. Backup de drivers + Ponto de Restauração (Admin; aceita --dry-run)
dotnet run --project src/DriverManager.Cli -- backup --device Display --dry-run
dotnet run --project src/DriverManager.Cli -- backup --all

# 4. Atualização e instalação com validação Authenticode (Admin; aceita --dry-run)
dotnet run --project src/DriverManager.Cli -- update --all --dry-run
dotnet run --project src/DriverManager.Cli -- update --device Display --policy stability
dotnet run --project src/DriverManager.Cli -- install C:\caminho\driver.cab --dry-run

# 5. Histórico, Rollback e Lista de Ignorados
dotnet run --project src/DriverManager.Cli -- history
dotnet run --project src/DriverManager.Cli -- rollback 1 --dry-run
dotnet run --project src/DriverManager.Cli -- ignore list
dotnet run --project src/DriverManager.Cli -- ignore add "PCI\VEN_8086&DEV_A7AB" --reason "Manter versão atual"
```

<details>
<summary>Documentação de Trabalho</summary>

- [Roadmap e Arquitetura](docs/roadmap.md)
- [Backlog Exploratório](docs/backlog-exploratorio.md)
- [Quadro Kanban](docs/kanban.md)
- [Prompt & Referências Iniciais](docs/initial-prompt.md)

</details>
