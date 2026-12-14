# Performance — Cold Start do Desktop (`PERF-08`) e Orçamento de CI (`PERF-10`)

## Objetivo

A janela principal precisa ficar interativa em **< 1.5s** no cold start, sem esperar a
inicialização do SQLite nem o auto-scan. O auto-scan continua em background e a UI
responde normalmente enquanto ele roda.

## Mudanças

- **SQLite/serviços fora do thread da UI:** `MainViewModel.InitializeDataAsync` executa
  `Repository.InitializeAsync()` e as leituras de histórico/ignorados via `Task.Run`
  (`Microsoft.Data.Sqlite` conclui chamadas `async` de forma síncrona; antes isso
  bloqueava o dispatcher).
- **Scan sem bloquear a UI:** `DriverScanCoordinator` inicia `GetIgnoredAsync` e cada
  `IDriverCatalogProvider.SearchAsync` em `Task.Run`, isolando cache SQLite e
  `Process.Start` síncronos do thread da UI. `MainViewModel.StartBackgroundScan` dispara
  o scan como tarefa de background (`BackgroundScanTask`).
- **Janela interativa antes do scan:** `MainWindow` é mostrada imediatamente e o splash
  (`UI-08`) virou um overlay interno (`SplashOverlay`) com o `SiliconCoreMark`, em vez de
  uma segunda janela WPF no caminho crítico. `StartStartupAsync` renderiza o overlay,
  carrega o estado inicial em background, fecha o overlay no orçamento de 300–750ms
  (`SplashSchedule`) e só então inicia o scan.
- **Tray fora do caminho crítico:** `TrayController`/`NotifyIcon` são criados depois de
  `MainWindow.Show()` (via `DispatcherPriority.ApplicationIdle`), evitando carregar
  WinForms/extrair ícone antes do primeiro frame.
- **Instrumentação:** `App` registra `desktop.start`, `desktop.splash` e `desktop.ready`
  (`interactiveMs`, `windowShownMs`, `withinBudget`) usando `StartupBudget` (1.5s).
  Testes: `StartupPerformanceTests`, `SplashStartupTests` e
  `DriverScanCoordinatorTests` (scan não bloqueia mesmo com provedor/repositório
  síncronos).

## Medição local (2026-12-14, Windows, `dotnet build -c Release`)

Binário medido: `src/DriverManager.Desktop/bin/Release/net9.0-windows/DriverManager.exe`
(5 execuções com `AutoScanOnStartup=true`, `OnlineWua=false`, `IncludeCatalog=false`).

| Métrica | Resultado |
| --- | --- |
| `desktop.ready windowShownMs` (App.OnStartup → `MainWindow.Show`) | `1013, 1049, 1079, 1125, 1149 ms` (máx. `1149 ms`, todos `< 1.5s`) |
| Processo → janela encontrada e responsiva (`SendMessageTimeout WM_NULL`) | `1181, 1277, 1289, 1303, 1523 ms` — mediana `1277 ms` (`< 1.5s`; 4/5 abaixo, 1ª execução após build com cache frio em `1523 ms`) |
| Splash overlay visível (`desktop.splash visibleMs`) | `309–392 ms` (`withinBudget=true`, faixa 300–750ms) |
| UI durante auto-scan (1,2s de pings a cada ~40ms) | 22–24 pings, latência máx. `41–81 ms`, `0` falhas |
| Regressão automatizada | `StartupBudget` 1500ms + `dotnet test -c Release`: 361 verdes |

Comandos:

```powershell
dotnet build DriverManager.sln -c Release
dotnet test DriverManager.sln -c Release --no-build
# script local de captura: .goal/evidence/perf08/measure-startup.ps1 (ignorado pelo git)
```

## Decisão

O orçamento de 1.5s é coberto por `StartupBudget.IsWithinInteractiveBudget` no log
`desktop.ready`. O splash deixou de ser uma janela separada para não pagar dois ciclos
de criação/render de janela WPF no cold start, mantendo o orçamento visual de 300–750ms
e a animação Silicon Core.

# Orçamento de Performance em CI (`PERF-10`)

## Objetivo

Impedir regressões no parser do Update Catalog e no ranking de drivers sem depender de
rede, disco ou banco. Os testes usam fixtures gerados em memória (determinísticos) e
rodam no job `build-test` do CI em um passo dedicado (`--filter "Category=Performance"`).

## Orçamentos

| Cenário | Carga por iteração | Iterações | Orçamento |
| --- | --- | --- | --- |
| `UpdateCatalogHtmlParser.ParseSearchResults` + `ParseDownloadUrl` | 32 linhas HTML + 1 diálogo | 100 | `1500 ms` |
| `VersionRankingEngine.Evaluate` (`StabilityFirst`/`LatestFirst`) | 24 dispositivos × 52 pacotes | 100 | `1500 ms` |

- **Warm-up:** 5 iterações fora da janela medida para absorver JIT e inicialização dos
  `GeneratedRegex`.
- **Falha acima do orçamento:** `PerformanceBudget.IsWithin` rejeita tempos negativos e
  maiores que o limite; o teste falha com mensagem indicando cenário, tempo medido e
  orçamento. `PerformanceBudget_RejectsElapsedAboveBudget` cobre o limite e o excesso.
- **Margem:** os budgets de 1500 ms ficam bem acima do medido localmente (~50–150 ms em
  Release), absorvendo ruído de runners compartilhados sem mascarar regressões de ordem
  de grandeza.

Testes: `tests/DriverManager.Tests/Catalog/CatalogPerformanceBudgetTests.cs` e
`tests/DriverManager.Tests/Performance/PerformanceBudget.cs`.

Comandos:

```powershell
dotnet build DriverManager.sln -c Release
dotnet test DriverManager.sln -c Release --no-build --filter "Category=Performance"
```
