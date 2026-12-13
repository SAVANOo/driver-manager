# driver-manager

Gerenciador pessoal de drivers nativo para Windows (**C# / .NET 9**), composto por motor compartilhado (`DriverManager.Core`), aplicativo desktop nativo (`DriverManager.Desktop` em WPF) e interface de linha de comando (`DriverManager.Cli`), com foco em transparência, segurança e controle total sem propagandas.

## Pré-requisitos
- Windows 10 / 11 (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Privilégios de Administrador apenas para instalar, fazer backup ou rollback de drivers. Leitura e `--dry-run` rodam sem elevação.

## Build, Testes e Execução Desktop
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1
dotnet test DriverManager.sln

# Launcher padronizado (compila se necessário e abre o app)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/launch-driver-manager.ps1

# Atalhos no Menu Iniciar e na Área de Trabalho (idempotente)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/install-desktop-shortcut.ps1
```

> O app desktop abre **sem elevação** (`asInvoker`). Apenas operações de escrita (instalar, atualizar, backup, rollback, ponto de restauração) solicitam UAC, no momento da operação.

## Comandos CLI

```powershell
# Inventário PnP e drivers instalados (sem Admin)
dotnet run --project src/DriverManager.Cli -- inventory --limit 20
dotnet run --project src/DriverManager.Cli -- inventory --class Display --json

# Scanner de atualizações, falhas e componentes de jogos (sem Admin)
dotnet run --project src/DriverManager.Cli -- scan --include-games

# Backup, atualização e rollback (Admin; aceita --dry-run)
dotnet run --project src/DriverManager.Cli -- backup --device Display --dry-run
dotnet run --project src/DriverManager.Cli -- update --all --dry-run
dotnet run --project src/DriverManager.Cli -- rollback 1 --dry-run
```

<details>
<summary>Documentação & Design System</summary>

- [Style Guide (Obsidian Crimson & Silicon Core)](docs/style-guide.md)
- [Apresentação Interativa (Design Preview)](docs/design-preview.html)
- [Roadmap e Arquitetura](docs/roadmap.md)
- [Backlog Exploratório](docs/backlog-exploratorio.md)
- [Quadro Kanban](docs/kanban.md)
- [Prompt & Referências Iniciais](docs/initial-prompt.md)

</details>
