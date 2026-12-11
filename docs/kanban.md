# Kanban — driver-manager

## Em Andamento
| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |

## A Fazer
| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |

## Concluído
| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| INIT-01 | P0 | Definir escopo inicial e arquitetura | Backlog exploratório, roadmap e decisões validados |
| MVP-01 | P0 | Scaffold da solução .NET 9 (`Core`, `Cli`, `Tests`) e pipeline de build/testes | `dotnet build` e `dotnet test` executam sem erros |
| MVP-02 | P0 | Inventário de hardware PnP e drivers instalados (`inventory`) | CLI lista dispositivos reais sem Admin; testes unitários de parsing passam |
| MVP-03 | P0 | Persistência local em SQLite (histórico, ignorados, backups e cache) | Testes de repositório/migração passam em banco temporário (`history`, `ignore`) |
| MVP-04 | P0 | Provedor Windows Update API (WUA) + comparação/classificação (`scan`) | `scan` detecta pendências via WUA/mocks e respeita ignorados |
| MVP-05 | P1 | Provedor Microsoft Update Catalog (busca por Hardware ID) + `StabilityFirst`/`LatestFirst` | Testes de parsing/ranking passam; consulta isolada e tolerante a falhas |
| MVP-06 | P1 | Provedor de Game Runtimes (Winget / fontes oficiais) | `scan --include-games` identifica runtimes ausentes ou desatualizados |
| MVP-07 | P0 | Segurança e recuperação: Backup (`pnputil /export-driver`), Ponto de Restauração e Authenticode (`backup`) | Validador Authenticode testado; `backup` exporta driver com Admin e suporta `--dry-run` |
| MVP-08 | P0 | Download retomável, instalação (`pnputil`), `--dry-run`, `install`, `update`, `rollback` e `history` | `--dry-run` simula plano completo; testes cobrem fluxo, bloqueio de assinatura e rollback em SQLite |
| WEB-01 | P0 | Instalador nativo WUA COM (`IUpdateDownloader` + `IUpdateInstaller`) | Teste unitário do orquestrador cobrindo `wua:...` e persistência no SQLite |
| DSK-01 | P0 | Design System (`design-preview.html` + `style-guide.md`) — Obsidian Crimson + Geist + Silicon Core | Paleta Dark/Light, ícones vetoriais e layout validados sem AI-slop |
| DSK-02 | P0 | Software desktop nativo Windows em WPF (`DriverManager.Desktop`) | Janela nativa com tema Dark/Light, Scanner animado, Essencial/Opcional, Inventário e Rollback |
| DSK-03 | P0 | Performance paralela (`WmiHardwareScanner` + `DriverScanCoordinator`) e Autostart Windows | Enumeração e provedores paralelos; autostart em `HKCU\...\Run` e testes verdes |
| IDP-01 | P0 | Contrato `savano.app.json` + scripts `build.ps1`/`start.ps1` para Savano IDP | `savano.app.json` válido conforme `Rule 7.1` e build Release verde |
