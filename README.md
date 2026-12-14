# driver-manager

Gerenciador pessoal de drivers nativo para Windows (**C# / .NET 9**), com transparência, segurança e controle total — sem propagandas, telemetria ou bloqueio de recursos.

## Arquitetura

| Projeto | Papel |
| --- | --- |
| `src/DriverManager.Core` | Domínio e infraestrutura: enumeração PnP, provedores de catálogo (WUA, Update Catalog, Winget), ranking, backup/restauração, download/extração, SQLite, segurança (Authenticode, elevação), logging e apresentação testável |
| `src/DriverManager.Cli` | Interface de linha de comando (`inventory`, `scan`, `backup`, `update`, `install`, `rollback`, `history`, `ignore`, `privacy`, `cleanup`) |
| `src/DriverManager.Desktop` | App WPF (MVVM) com Scanner, Inventário, Backup/Histórico, tema Dark/Light e elevação por operação |
| `tests/DriverManager.Tests` | xUnit: core, segurança, persistência, CLI, ViewModels e paridade de tokens/strings |

## Requisitos

- Windows 10/11 (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

## Build, testes e execução

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1
dotnet test DriverManager.sln

# Launcher padronizado (compila se necessário e abre o app)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/launch-driver-manager.ps1

# Atalhos no Menu Iniciar e na Área de Trabalho (idempotente)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/install-desktop-shortcut.ps1

# Publicação self-contained win-x64 (single-file + ReadyToRun; não exige .NET no destino)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

O publish gera `dist/win-x64/Desktop/DriverManager.exe` e `dist/win-x64/Cli/DriverManager.Cli.exe`,
assina ambos com Authenticode SHA-256 (certificado autoassinado de desenvolvimento por padrão;
PFX/thumbprint configuráveis), gera `SHA256SUMS.txt`/`release-info.json` e roda smoke test
automático (`inventory`/`scan`). Na primeira vez, confie no certificado de desenvolvimento com
`powershell -NoProfile -ExecutionPolicy Bypass -File scripts/sign-artifacts.ps1 -TrustSelfSigned`.
Tamanhos, hashes, processo de assinatura e detalhes: [Distribuição](docs/distribution.md).

## Modelo de privilégios

O app abre **sem elevação** (`asInvoker`). Leitura (`inventory`, `scan`, `history`, `ignore`) roda como usuário comum.

Ações de escrita — instalar, atualizar, backup, rollback e ponto de restauração — **solicitam UAC apenas no momento da operação**: o processo principal envia o pedido para uma instância elevada do próprio executável (`--elevated-run`), que executa a operação e devolve o resultado. `--dry-run` continua disponível na CLI.

## Desktop (WPF)

- **Scanner**: consulta WUA (offline ou online), Microsoft Update Catalog e Winget; filtros (Todos/Drivers/Jogos/Essenciais/Opcionais), empty states e skeleton de progresso; `Ctrl+R` verifica e `Esc` cancela.
- **Inventário**: busca por nome/classe/DeviceId/Hardware ID, filtro de falhas e detalhe do dispositivo.
- **Backup & Histórico**: exportação de drivers, ponto de restauração e rollback por registro.
- **Configurações**: tema Dark/Light, iniciar com Windows, verificação inicial, verificação periódica agendada (opt-in), backup automático, inclusão de opcionais, WUA online, Update Catalog, privacidade LGPD (exportar/apagar dados pessoais) e retenção/limpeza configurável (dias de cache/downloads, máximo de backups, preservando backups com rollback disponível).
- **Diagnóstico**: lista provedor, tempo, status e último erro do último scan a partir dos timings do `PERF-02`; detalhes e evidência visual em [Diagnóstico Desktop](docs/diagnostics-desktop.md).
- **Acessibilidade**: navegação por teclado com foco visível e nomes UIA.

## Verificação periódica agendada (opt-in)

Em **Configurações → Verificação periódica (Task Scheduler)** o usuário pode ativar ou desativar
uma tarefa semanal (domingo às 10:00, no contexto do usuário atual, sem exigir Admin) que executa
uma verificação silenciosa do app (`DriverManager.exe --scheduled-scan`). A opção nasce **desligada**
(`ScheduledScanEnabled: false` em `settings.json`); ativar cria a tarefa
`DriverManager-ScheduledScan` via `schtasks /Create` e desativar a remove via `schtasks /Delete`.
A verificação respeita as preferências de fontes (WUA online, Update Catalog e runtimes de jogos),
grava logs/auditoria e sai sem abrir janela.

```powershell
# Conferir a tarefa criada pelo app
schtasks /Query /TN "DriverManager-ScheduledScan" /V /FO LIST

# Remover manualmente (equivalente a desligar o toggle)
schtasks /Delete /TN "DriverManager-ScheduledScan" /F
```

## Dados e diagnóstico

- Estado local: `%LOCALAPPDATA%\DriverManager\state.db` (SQLite com migrações versionadas e backup `.bak` antes de upgrade).
- Preferências: `%LOCALAPPDATA%\DriverManager\settings.json`.
- Logs: `%LOCALAPPDATA%\DriverManager\logs\driver-manager-AAAAMMDD.log` (JSON Lines, rotação diária, retenção de 14 dias).
- Retenção: `settings.json` define `CacheRetentionDays` (padrão 30), `TemporaryDownloadRetentionDays` (padrão 30) e `MaxBackups` (padrão 200); `cleanup` ou o botão em Configurações registra em `operations.log` o que foi removido e nunca apaga backup referenciado por histórico com rollback disponível.
- Diagnóstico somente leitura: `driver-manager doctor [--json]` verifica versão, privilégio de admin, enumeração PnP, banco local (schema/integridade), fontes de interface, conectividade com o Update Catalog, autostart e o próprio executável (SHA-256 e assinatura Authenticode), sem criar logs, backups ou alterar o banco.

## Comandos CLI

```powershell
# Inventário PnP e drivers instalados (sem Admin)
dotnet run --project src/DriverManager.Cli -- inventory --limit 20
dotnet run --project src/DriverManager.Cli -- inventory --class Display --json

# Scanner de atualizações, falhas e componentes de jogos
dotnet run --project src/DriverManager.Cli -- scan --include-games
dotnet run --project src/DriverManager.Cli -- scan --online --include-catalog --policy latest

# Backup, atualização e rollback (Admin; aceitam --dry-run)
dotnet run --project src/DriverManager.Cli -- backup --device Display --dry-run
dotnet run --project src/DriverManager.Cli -- update --all --dry-run
dotnet run --project src/DriverManager.Cli -- rollback 1 --dry-run

# Privacidade (LGPD): exportar dados pessoais ou apagar dados locais
dotnet run --project src/DriverManager.Cli -- privacy export --out C:\temp\dados.json
dotnet run --project src/DriverManager.Cli -- privacy erase
dotnet run --project src/DriverManager.Cli -- privacy erase --include-backups

# Retenção configurável (cache, downloads temporários e backups antigos)
dotnet run --project src/DriverManager.Cli -- cleanup
dotnet run --project src/DriverManager.Cli -- cleanup --cache-days 7 --download-days 14 --max-backups 50

# Diagnóstico somente leitura (versão, admin, PnP, banco, fontes, rede, autostart)
dotnet run --project src/DriverManager.Cli -- doctor
dotnet run --project src/DriverManager.Cli -- doctor --json
```

## Distribuição

- **Instalador (Inno Setup):** `scripts/build-installer.ps1` → `dist/installer/DriverManager-Setup-<versao>.exe`.
- **Pacote portátil (Savano Store):** zip com `DriverManager.exe` na raiz gerado a partir de `dist/win-x64` e publicado no GitHub Releases + catálogo da loja.
- **Self-contained + assinatura:** `scripts/publish.ps1` gera os `.exe` single-file (win-x64, ReadyToRun), assina com Authenticode e roda smoke test. Detalhes e hashes em `docs/distribution.md`.

## Documentação

- [Distribuição self-contained (versão, tamanho e SHA-256)](docs/distribution.md)
- [Changelog e notas de release](CHANGELOG.md)
- [Diagnóstico de Provedores no Desktop (OBS-04)](docs/diagnostics-desktop.md)
- [Style Guide (Obsidian Crimson & Silicon Core)](docs/style-guide.md)
- [Design Preview interativo](docs/design-preview.html)
- [Roadmap e Arquitetura](docs/roadmap.md)
- [Backlog Exploratório (12 frentes)](docs/backlog-exploratorio.md)
- [Quadro Kanban](docs/kanban.md)
- [Prompt & Referências Iniciais](docs/initial-prompt.md)
