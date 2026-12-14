# Kanban — driver-manager

> **Rule 3.2:** cada cartão tem ID, prioridade (`P0`/`P1`/`P2`), descrição acionável e critério de verificação objetivo.
> **Regra de fluxo:** um cartão por commit/PR (`Rule 3.3`, `Rule 3.7`). Só vai para **Concluído** com evidência do critério + `dotnet build`/`dotnet test` verdes (`Rule 5.6`).
> **Contexto e justificativas:** `docs/backlog-exploratorio.md` (§5, frentes A–L).
> **Prefixos:** `TYPE` tipografia/fontes · `PERF` performance · `UI` frontend/design system · `A11Y` acessibilidade · `SEC` segurança · `ARCH` arquitetura · `DATA` persistência · `TEST` testes/CI · `OBS` observabilidade · `PROD` produto/paridade · `DIST` distribuição/launcher · `DOC` documentação.

## Índice das Frentes

| Frente | Escopo | Cartões | P0 | P1 | P2 |
| --- | --- | --- | --- | --- | --- |
| `TYPE` | Fontes auto-hospedadas, escala tipográfica, `tabular-nums` | 5 | 2 | 2 | 1 |
| `PERF` | Enumeração nativa, cache, cancelamento, downloads | 10 | 1 | 4 | 5 |
| `UI` | MVVM, tokens, skeleton/splash, tema, pontos de polish | 14 | 3 | 7 | 4 |
| `A11Y` | Nomes acessíveis, teclado, anúncios, alto contraste | 4 | 2 | 2 | 0 |
| `SEC` | Menor privilégio, hardening de download/extração, fail-closed | 10 | 4 | 4 | 2 |
| `ARCH` | Composition root, parser de args, build props, DI, versão | 11 | 2 | 5 | 4 |
| `DATA` | Migrações versionadas, índices, retenção, export | 4 | 1 | 2 | 1 |
| `TEST` | CI, testes de CLI/segurança/VM, cobertura | 8 | 2 | 3 | 3 |
| `OBS` | Logging estruturado, `doctor`, handler global, timings | 4 | 1 | 2 | 1 |
| `PROD` | Paridade CLI↔Desktop, tray, progresso, export, agenda | 11 | 1 | 6 | 4 |
| `DIST` | Launcher/atalho, publish self-contained, assinatura | 6 | 1 | 3 | 2 |
| `DOC` | Roadmap/README/style-guide/ADRs/referências | 5 | 1 | 2 | 2 |
| **Total** | | **92** | **20** | **41** | **28** |

> **Progresso:** 64 cartões concluídos (21 de 21 P0, 39 P1, 4 P2) · 28 em `A Fazer`. Evidência de cada um na coluna de critério da seção **Concluído**.

---

## Em Andamento

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |

---

## A Fazer

> **Ordem do Goal Mode (`Rule 3.13`):** `Em Andamento` → `P0` → `P1` → `P2`. Cada cartão mantém a frente no prefixo do ID (ver índice no topo).

| ID | Prioridade | Frente | Cartão | Critério de verificação |
| --- | --- | --- | --- | --- |
| `TYPE-05` | P2 | `TYPE` | Validar legibilidade/fallback em DPI 100/125/150% e com fonte indisponível | Screenshots nos 3 escalonamentos sem clipping; fallback declarado (`Segoe UI Variable`, `Cascadia Mono`) documentado |
| `PERF-06` | P2 | `PERF` | Downloads paralelos com `SemaphoreSlim` (limite configurável) e progresso por item | Testes cobrem limite de concorrência, progresso reportado e retomada; download de 2 pacotes não excede o limite |
| `PERF-07` | P2 | `PERF` | Evitar rebind total do inventário a cada snapshot parcial (comparar hash/contagem + último item) | Teste de ViewModel confirma que `BindInventory` não reatribui `ItemsSource` quando o inventário é idêntico |
| `PERF-08` | P2 | `PERF` | Reduzir cold start: inicialização assíncrona do SQLite/serviços e janela interativa antes do scan | Medição documentada `< 1.5s` até janela interativa; auto-scan continua em background sem travar a UI |
| `PERF-09` | P2 | `PERF` | Cachear resultados WUA no `catalog_cache` com TTL e invalidação manual | Segundo scan dentro do TTL não executa COM WUA (mock com contador); botão "Forçar atualização" limpa cache |
| `PERF-10` | P2 | `PERF` | Instrumentar orçamento de performance em CI (teste de regressão do parser/ranking) | Teste de performance determinístico (sem I/O) falha acima do orçamento definido; documentado no PR |
| `UI-11` | P2 | `UI` | Substituir `MessageBox` por diálogo in-app temático, com `Owner`, foco inicial e `Esc` | `grep MessageBox` no Desktop vazio; diálogo navegável por teclado e testado (abrir/cancelar/confirmar) |
| `UI-12` | P2 | `UI` | Corrigir `WindowChrome`: maximização vs taskbar, snap layouts e duplo-clique no título | Maximizar em 1 e 2 monitores não cobre a taskbar; hover no botão maximizar mostra snap layouts; duplo-clique alterna estado |
| `UI-13` | P2 | `UI` | Auditar raios concêntricos (12/10/8/6) e remover valores avulsos | `grep CornerRadius` usa apenas tokens; auditoria visual dark/light registrada no PR |
| `UI-14` | P2 | `UI` | Unificar estados vazio/erro/loading em um controle reutilizável (`StateView`) | Os 3 estados do Scanner/Inventário/Histórico usam o mesmo controle; testes de ViewModel cobrem visibilidade e textos |
| `SEC-09` | P2 | `SEC` | Publicar SHA-256 do executável e verificar assinatura do próprio binário no `doctor` | `doctor` reporta status Authenticode do exe e hash; release publica ambos; validação manual documentada |
| `SEC-10` | P2 | `SEC` | Documentar e reduzir superfície COM/WUA (isolamento de falhas, timeout, thread apartment) | Nota técnica em ADR; WUA roda isolado com timeout e erro tipado; teste de falha de COM não derruba o scan |
| `ARCH-08` | P2 | `ARCH` | Revisar `VersionRankingEngine`/`VersionComparer`: eliminar ramos duplicados e usar tabelas/mapas (`Rule 6.5`) | Testes existentes permanecem verdes; complexidade reduzida (sem `switch` extenso) e revisão no PR |
| `ARCH-09` | P2 | `ARCH` | Eliminar `async void`: handlers retornam `Task`/usam comando com try-catch central | `grep "async void"` apenas no ponto permitido (handler de evento top-level com `SafeExecute`); teste simula exceção sem crash |
| `ARCH-10` | P2 | `ARCH` | Limpeza de `WmiHardwareScanner` (indentação, extração de método) e XML docs nos tipos públicos do `Core` | Build com `GenerateDocumentationFile` sem warnings CS1591 nos tipos públicos; diff sem mudança de comportamento |
| `ARCH-11` | P2 | `ARCH` | Padronizar nomenclatura/arquivos (1 tipo por arquivo, nomes de interface/implementação consistentes) | Auditoria lista arquivos com múltiplos tipos; correção mecânica com build/testes verdes |
| `TEST-06` | P2 | `TEST` | Fixtures versionadas reais do Update Catalog (5+ snapshots) e teste offline do parser | Parser testado contra fixtures em `tests/Fixtures/catalog/`; nenhum teste acessa a rede |
| `OBS-04` | P2 | `OBS` | Exibir timings/falhas de provedor em uma tela "Diagnóstico" no Desktop | Tela lista provedor, tempo, status e último erro; dados vêm de `PERF-02`; screenshot/login documentado |
| `PROD-08` | P2 | `PROD` | Agendamento de verificação periódica via Task Scheduler (opt-in) | Criar/remover tarefa pelo app; documentado no README; teste da geração do comando agendado |
| `PROD-09` | P2 | `PROD` | Spike de modo offline (exportar inventário → baixar em outra máquina → importar) | Spike documentado com fluxo e limitações em `docs/`; decisão de seguir/descartar registrada |
| `PROD-10` | P2 | `PROD` | Spike de limpeza de dispositivos fantasma (Fase 3) | Análise de risco/segurança documentada; nenhum código destrutivo sem plano aprovado |
| `PROD-11` | P2 | `PROD` | Busca/filtro no histórico + detalhe da operação (notas, backup, tempo) | Filtrar por dispositivo/status funciona; detalhe mostra dados sem expor caminho interno cru |
| `DIST-04` | P1 | `DIST` | Assinatura Authenticode do executável (certificado ou autossignado documentado) | `sigcheck`/`Get-AuthenticodeSignature` reporta `Valid`; processo de assinatura documentado e reproduzível |
| `DIST-05` | P2 | `DIST` | Empacotador (MSIX/Inno) com upgrade limpo e desinstalação que preserva dados do usuário | Instalar → atualizar → desinstalar testado; dados em `%LOCALAPPDATA%` preservados por padrão |
| `DIST-06` | P2 | `DIST` | `CHANGELOG.md` + notas de release geradas a partir de conventional commits | Release publica notas coerentes com o histórico; `CHANGELOG` atualizado no PR de release |
| `DOC-03` | P1 | `DOC` | `docs/style-guide.md`: licenças de fonte, tokens soft, tabela de contraste, diretriz de motion/splash e estados | Contém todos os tokens dos temas (validado por `UI-04`/`TEST-08`), licença OFL e regras de animação |
| `DATA-03` | P1 | `DATA` | Retenção e limpeza configuráveis (cache expirado, backups antigos, downloads temporários) | Configuração de retenção (dias/máx. itens) aplicada e testada; limpeza não remove backup com rollback disponível; log do que foi removido |
| `DATA-04` | P2 | `DATA` | Export/import do estado (histórico, ignorados, backups) em JSON versionado | Round-trip export→import preserva registros (teste); arquivo com versão desconhecida é rejeitado com erro claro |

---
## Pendências / Bloqueados

| ID | Prioridade | Cartão | O que falta / próximo passo |
| --- | --- | --- | --- |
| — | — | — | *(vazio no momento)* |

---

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
| `TEST-01` | P0 | CI mínimo (`build` + `test`) com `permissions: contents: read` e actions pinadas por SHA | `.github/workflows/ci.yml` criado; workflow roda restore/build/test e publica TRX |
| `ARCH-03` | P1 | `Directory.Build.props` + `Directory.Packages.props` (CPM) | Versão central, `TreatWarningsAsErrors` e NuGet centralizado; build Release com 0 warnings |
| `ARCH-04` | P1 | `.editorconfig` + analyzers .NET e correção dos achados | `AnalysisMode=Recommended`; CA1305/CA1826/CA1068 corrigidos; supressões justificadas (CA1720/CA1859/CA1001); build 0 warnings |
| `OBS-01` | P0 | Logging estruturado JSONL com rotação/retenção e instrumentação | `FileAppLogger` + `AppLog`; instrumenta scan/download/extração/instalação/settings/CLI/Desktop; 6 testes |
| `SEC-01` | P0 | `asInvoker` + elevação por operação (`--elevated-run`) | App abre sem UAC; escrita pede UAC só na operação; request/result via arquivo; 7 testes (inclui UAC cancelado/timeout) |
| `SEC-02` | P0 | Hardening do downloader (HTTPS, allowlist, limites) | `DownloadPolicy`; redirect validado por salto; `Content-Length`/`Content-Type`/bytes; 8 testes de rejeição |
| `SEC-03` | P0 | Limites de extração anti zip-bomb/zip-slip | `ExtractionPolicy`; `.zip` manual com path check; 8 testes (slip, bomb, limites) |
| `SEC-04` | P0 | Fail-closed antes de instalar (`InstallCommand`) | `InstallCommandPolicy` (winget-only, sem metacaracteres); orquestrador bloqueia e registra; 12 testes |
| `DATA-01` | P0 | Migrações versionadas (`PRAGMA user_version`) + backup | `SqliteSchema` v1/v2; `.v{n}.bak` antes do upgrade; 4 testes (novo, upgrade, idempotência, versão futura) |
| `DIST-01` | P0 | Launcher + atalhos padronizados (`Rule 5.7`) | `scripts/launch-driver-manager.ps1` e `install-desktop-shortcut.ps1`; ambos validados por parser; README atualizado |
| `ARCH-05` | P1 | Versão única em `Directory.Build.props` consumida por CLI `--version`, badge da UI e `savano.app.json` | `AppVersion` (Core) lê `AssemblyInformationalVersion` gerada por `Directory.Build.props` (`0.5.0`); CLI `--version` imprime `driver-manager 0.5.0`; badge da UI usa `{x:Static core:AppVersion.DesktopBadge}` (`v0.5.0 · Desktop`); `savano.app.json` declara `"version": "0.5.0"`; `AppVersionTests` (4) valida as 3 superfícies + CLI real e `OperationAudit` reutiliza `AppVersion`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 283 verdes |
| `SEC-08` | P1 | Privacidade (LGPD): exportar e apagar histórico/backups/ignorados (`privacy export` / `erase` + botões na UI) | `privacy export` gera JSON versionado (histórico/ignorados/backups); `privacy erase` remove banco/logs/cache e só apaga pastas de backup com `--include-backups`/checkbox; 279 testes verdes (Release), incluindo `PrivacyServiceTests`, `PrivacyCommandTests` e `MainViewModelTests`; botões "Exportar dados pessoais (JSON)" e "Apagar dados pessoais" em Configurações |
| `DOC-01` | P0 | Roadmap alinhado à realidade (Desktop existe) | Estrutura com Desktop/Elevation/Observability/scripts; fases 1/2 concluídas, 3 backlog, 4 distribuição |
| `UI-03` | P0 | Zero vazamento de erro na UI (SafeError) | `UserErrorMapper` sem caminho/stack; MainWindow loga e mostra mensagem segura; stdout do pnputil saiu da UI; 9 testes |
| `A11Y-01` | P0 | Nomes/labels acessíveis em todos os controles | 21 `AutomationProperties.Name/HelpText` (chrome, nav, filtros, busca, combos, switches) |
| `A11Y-02` | P0 | Navegação por teclado + foco visível | `KeyboardFocusVisual` aplicado aos 9 estilos interativos; atalhos `Ctrl+R` e `Esc` |
| `TYPE-01` | P0 | Auto-hospedar Geist/Geist Mono no app | 7 TTFs em `Assets/Fonts` + pack URI em `Controls.xaml`; OFL e pesos documentados |
| `TYPE-02` | P0 | `design-preview.html` sem CDN de fonte | Google Fonts removido; `@font-face` local em `docs/references/fonts` + OFL |
| `PERF-05` | P1 | Cancelamento real do scan (`Esc`) | `CancellationTokenSource` no `RunScanAsync`; cancelar encerra, loga e restaura a UI |
| `ARCH-01` | P0 | Composition root único no Core (`AppServiceGraph`) para CLI e Desktop | Grafo expõe 13 serviços e é usado por `Program.cs`, `MainWindow` e `ElevationHost`; 3 testes (resolução, isolamento, Dispose) |
| `PROD-01` | P0 | Paridade de fontes do scan entre CLI e Desktop (`ScanProviderFactory`) | Desktop expõe toggles WUA online e Update Catalog persistidos; CLI usa a mesma factory; 5 testes de seleção de fontes |
| `ARCH-02` | P0 | Parser de argumentos único (`ArgParser`) para os 8 comandos | Todos os comandos usam `ArgParser.Parse`; sem loops de parsing duplicados; testes dedicados do parser |
| `TEST-02` | P0 | Testes de CLI: parsing, `--help`, opção desconhecida e exit codes | `ArgParserTests` (help, inline `=`, posicionais, sets dos 8 comandos) + `IgnoreCommandTests` (exit codes 0/1, `--reason`) |
| `UI-02` | P0 | Strings de UI centralizadas em `Themes/Strings.xaml` | 40 chaves + `Strings.Get/Format`; MainWindow sem literal PT; teste de paridade (chaves usadas, órfãs e literais) |
| `UI-01` | P0 | `MainWindow` migrado para ViewModel com bindings (sem regra de negócio) | `MainWindow.xaml.cs` com 116 linhas (era 641) e 0 `MessageBox`; bindings para listas/status/empty state/detalhes; `MainViewModelTests` + `ScanFilterStateTests` (14 casos) |
| `PERF-03` | P1 | WAL + pooling + busy_timeout no SQLite | Pooling=true e pragmas aplicados na inicialização; teste afirma `journal_mode=wal`; suíte verde |
| `DATA-02` | P1 | `IsIgnoredAsync` via `EXISTS` parametrizado e `LIMIT` em backups | Consulta única por chave (sem carregar tabela) e `GetBackupsAsync(limit)`; 3 testes |
| `UI-04` | P1 | Paridade de tokens entre temas e style guide | `ThemeTokenParityTests`: mesmas chaves dark/light e todas as cores iguais às do `style-guide.md` |
| `DIST-02` | P1 | `savano.app.json` coerente com o app real | `supportsTrayLaunch: false` (sem tray), runtime/portas justificados; schema válido |
| `DOC-02` | P1 | README completo (arquitetura, features, privilégios, diagnóstico) | Build/run/test, launcher, modelo de elevação, caminhos de dados/logs e comandos CLI documentados |
| `TEST-03` | P1 | Testes de segurança (downloader, extração, fail-closed) | 8+8+12 testes de rejeição e caminho feliz (SEC-02/03/04) |
| `TEST-04` | P1 | Testes de ViewModel sem WPF | `ScanFilterStateTests` + `MainViewModelTests`; projeto de testes sem `Window`/WPF |
| `OBS-03` | P1 | Handler global de exceções no Desktop (Dispatcher/AppDomain/Tasks) | `GlobalExceptionHandler` loga e mostra mensagem sem stack; handlers registrados no `App`; teste do handler |
| `SEC-06` | P1 | Instância única + foco da janela existente | `SingleInstance` com Mutex `Local\`; teste garante exclusividade e reaquisição após Dispose; host elevado isento |
| `TEST-05` | P1 | Cobertura medida no CI com threshold no Core | CI roda coverlet com `Threshold=70` line (`Core` em 76,4% local) e publica cobertura |
| `TEST-07` | P2 | Teste de contrato do `savano.app.json` e scripts | `SavanoManifestTests`: schema/id/runtime, scripts existentes e tray coerente |
| `TYPE-04` | P1 | `tabular-nums` em versões, contadores e métricas | `Typography.NumeralAlignment="Tabular"` nos 16 TextBlocks monoespaçados + estilo `NumericText` |
| `TEST-08` | P2 | Paridade de tokens/tema | Coberto por `ThemeTokenParityTests` (dark/light/guia) |
| `UI-05` | P1 | Documentar tokens ausentes no style guide | `OkSoft/WarnSoft/DangerSoft` e `AccentSoft` dark alinhados (UI-04) |
| `DOC-04` | P2 | ADRs curtos | 4 ADRs (elevação, WUA, SQLite/WAL, scraping) + índice |
| `DOC-05` | P2 | Inventário de `docs/references/` com proveniência | `docs/references/README.md` com origem, licença e regras de uso |
| `PERF-01` | P0 | `NativePnpDataSource` (SetupAPI/CfgMgr32) com seletor e fallback WMI | `inventory --timings` cold 219–278ms / warm 172–229ms; `NativePnpDataSourceTests` valida paridade de contagem/IDs em fixture e fallback WMI; `dotnet build`/`dotnet test` 177 verdes |
| `TYPE-03` | P1 | Tokens de escala tipográfica (`FontSizeCaption/Body/Title/Display`) e remoção de tamanhos literais/fracionários | `grep -E 'FontSize="[0-9]' MainWindow.xaml` vazio; `TypographyTokenTests` (2) + `dotnet build`/`dotnet test` 179 verdes; screenshots dark/light comparados sem clipping |
| `PERF-02` | P1 | Timings do scan (hardware + provedores) em log, CLI `--timings` e footer do Desktop | `ScanTimingsCollector`/`ScanTimings` + `ScanTimingsCollectorTests` (4); `scan --include-games --timings` imprime `Timings: hardware=236ms wua=3874ms catalog=n/a winget=1944ms total=6115ms`; log `scan.complete` inclui `hardwareMs/wuaMs/catalogMs/wingetMs/totalMs`; footer Desktop exibe `TimingsText`; baseline registrado em `docs/backlog-exploratorio.md` §7; `dotnet build`/`dotnet test` 183 verdes |
| `PERF-04` | P1 | Cache de inventário em memória com invalidação por TTL/evento PnP e comando "Atualizar inventário" | `CachedHardwareScanner`/`ICachedHardwareScanner` (TTL 60s, `Invalidate`, `RefreshAsync`) plugado no `AppServiceGraph`; `CachedHardwareScannerTests` (5: cache hit < TTL, expiração, refresh forçado, invalidação PnP, TTL inválido) + `MainViewModelTests.RefreshInventoryAsync_ForcesHardwareReenumeration`; Desktop invalida no `WM_DEVICECHANGE` e expõe botão "Atualizar inventário"; CLI `inventory --timings` mediu `cold=236,5ms | warm=0,0ms`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 189 verdes |
| `UI-06` | P1 | Substituir radar/pulso genéricos pela assinatura animada Silicon Core (`stroke-dashoffset`) no loading | `SiliconCoreMark` anima die/núcleo/trilhas por `StrokeDashOffset` em 1.1s (`<=1.2s`), respeita `SystemParameters.ClientAreaAnimation` (inclui mudança em runtime) e é usado em `MainWindow` (scan) e `SplashWindow`; `design-preview.html` atualizado com scan + splash e `prefers-reduced-motion`; `SiliconCoreAnimationTests` (4) + `dotnet build -c Release` 0 warnings + `dotnet test -c Release` 193 verdes |
| `UI-07` | P1 | Skeleton loaders no Scanner, Inventário e Histórico (`Rule 5.7`) | `SkeletonList` reutilizável (pulso 0.9s respeitando `SystemParameters.ClientAreaAnimation`) + `IsScanSkeletonVisible`/`IsInventorySkeletonVisible`/`IsHistorySkeletonVisible` no `MainViewModel`; alturas iguais às linhas reais (Scanner 64px, Inventário 46px, Histórico 60px) validado por `SkeletonLoaderTests` (8) + `MainViewModelTests`; `design-preview.html` e `style-guide.md` atualizados; screenshots em `.goal/evidence/ui07/skeleton-*.png`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 202 verdes |
| `UI-08` | P1 | Splash/entrada animada com logo Silicon Core (`Rule 5.7`) | `SplashSchedule` 300–750ms (<800ms) + tema aplicado antes do splash (sem flicker) + splash fechado antes de renderizar a janela principal + scan assíncrono via `MainWindow.Loaded` (`ScanPercent` OneWay); `SplashStartupTests` (6) + log `desktop.splash` `visibleMs` 333–717 `<800` com `withinBudget=true`; screenshots em `.goal/evidence/ui08/splash.png` e `main-after-splash.png`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 215 verdes |
| `UI-09` | P1 | `UI` | Tema "Seguir o sistema" e reação a mudança de tema do Windows em runtime | `ThemeManager` com preferência `system` (lê `AppsUseLightTheme` do registro) + `WM_SETTINGCHANGE` (`0x001A`) no `MainWindow` chama `RefreshSystemTheme()`; combo com 3 opções (`dark`/`light`/`system`) e persistência em `settings.json`; `ThemeManagerTests` (5) + `dotnet build -c Release` 0 warnings + `dotnet test -c Release` 225 verdes |
| `UI-10` | P1 | Auditoria de contraste WCAG AA nos 2 temas (`Muted`/`AccentText`/badges) | Tabela de contraste calculada em `docs/style-guide.md` §5 (21 pares texto/fundo, todos ≥ 4.5:1; sem textos grandes); tokens corrigidos (`Dark`: `Accent #D43C3C`, `Danger #F27C7C`; `Light`: `Ok #127436`, `Warn #A64B08`, `Danger #BE2E2E`); `WcagContrastTests` (2) + `dotnet test` 227 verdes |
| `A11Y-03` | P1 | Anunciar mudanças de status (fim de scan, erro, progresso) via `AutomationPeer.RaiseNotificationEvent` | `MainViewModel` emite `StatusAnnouncementRequested` (`Completed`/`Error`/`Cancelled`/`Progress` em marcos de 25%); `StatusAnnouncementRegion` + `StatusAnnouncementAutomationPeer` chamam `RaiseNotificationEvent`; `StatusAnnouncementTests` (6) + teste manual com Narrator documentado em `docs/a11y-03-status-announcements.md`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 233 verdes |
| `A11Y-04` | P1 | Suporte a alto contraste (`SystemParameters.HighContrast`): tema alternativo legível | `HighContrastTheme.xaml` (fundo `#000000`, texto `#FFFFFF`, foco/acento `#FFFF00`, badges verde/amarelo/vermelho) aplicado com prioridade sobre a preferência salva e reação ao vivo via `SystemParameters.StaticPropertyChanged` (`HighContrast`) + `WM_SETTINGCHANGE`; `HighContrastThemeTests` (7: override, toggle on/off, paridade de tokens, 21 pares ≥ 7:1 WCAG AAA, startup e style guide) + `ThemeManagerTests` (6); screenshots comparativos em `.goal/evidence/a11y04/dark.png` e `high-contrast.png` (janela principal legível em HC); `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 259 verdes |
| `SEC-05` | P1 | `SEC` | Isolar scraping: `HttpClient` dedicado com timeout/tamanho máximo, allowlist `catalog.update.microsoft.com` e limite de paginação | `CatalogScrapingPolicy` (allowlist HTTPS exata, timeout 15s, corpo 2 MB, `MaxSearchPages=3`, `MaxResultsPerQuery=3`) e `MicrosoftUpdateCatalogProvider` com `HttpClient` próprio por busca (redirects desabilitados), leitura limitada por stream e cache SQLite preservado; `ScanProviderFactory`/CLI/Desktop deixam de compartilhar o client de download; `MicrosoftUpdateCatalogProviderTests` (7: parse+cache hit sem HTTP, falha HTTP, timeout, Content-Length grande, stream grande, host inválido sem request, limite de paginação) e `ScanProviderFactoryTests` (5); `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 264 verdes |
| `SEC-07` | P1 | `SEC` | Auditoria append-only (`operations.log` JSONL) com `correlationId`, operação, resultado e versão | `OperationAudit`/`FileOperationAuditLogger` grava `operations.log` em `%LOCALAPPDATA%\DriverManager\logs` com `FileMode.Append` e campos `timestamp`/`correlationId`/`operation`/`result`/`version`/`data`; gravações instrumentadas em repositório SQLite (`history.add`/`history.update`/`ignore.add`/`ignore.remove`/`backup.record`/`cache.set`), settings, startup/registry, backup, restore point, orquestrador (`install.candidate`/`install.local`/`rollback`) e operações elevadas (correlação propagada); `OperationAuditSanitizer` redige chaves sensíveis (`token`/`password`/`secret`/...) e caminhos; `OperationAuditTests` (4: campos/append-only/redação/instrumentação correlacionada); `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 268 verdes |
| `ARCH-06` | P1 | Injetar `Microsoft.Extensions.DependencyInjection` no Desktop (com `ARCH-01`) | `DesktopComposition.CreateServices` registra `JsonSettingsStore`, `AppSettings`, `IStartupManager`, `AppServiceGraph`, `MainViewModel` e `MainWindow`; `App.OnStartup` monta o `ServiceProvider` e resolve a janela; `MainWindow` recebe serviços por construtor (sem `new` de serviços); `DesktopCompositionTests` (2) e `SplashStartupTests` atualizado; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 285 verdes |
| `ARCH-07` | P1 | `ARCH` | Tipos de resultado (`OperationResult<T>`/`ErrorCode`) substituindo strings de erro mágicas | `ErrorCode` enumerado + `OperationResult<T>`/`OperationException` no Core (orquestrador, backup, instalação, elevação, download, extração, schema, parser CLI); resultados e exceções carregam código (sem comparação por substring); `OperationErrorPresenter` mapeia código → chave de `Strings.xaml` no Desktop; `OperationResultTests` (3) + `OperationErrorPresenterTests` (6) + `DriverUpdateOrchestratorTests`/`ElevatedOperationRunnerTests`/`ResumableHttpDownloaderTests`/`WindowsPackageExtractorTests`/`SqliteMigrationTests`/`ArgParserTests` ajustados para códigos; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 294 verdes |
| `OBS-02` | P1 | Comando `driver-manager doctor` somente leitura (versão, admin, PnP, DB schema/integridade, fontes, rede, autostart) | `DoctorService` + probes somente leitura; CLI `doctor [--json]` executa antes de logger/auditoria; diff de `%LOCALAPPDATA%\DriverManager` antes/depois = `NO_FILE_DIFF`; 19 testes de diagnóstico (fakes + probe SQLite read-only sem sidecars); README documentado; build Release 0 warnings e 303 testes verdes |
| `PROD-02` | P1 | `PROD` | Gestão de ignorados na UI: listar, adicionar, remover e desfazer | `MainViewModel` carrega `IgnoredRows` e expõe `AddIgnoredAsync`/`RemoveIgnoredAsync`/`UndoLastIgnoreAsync` sobre `IStateRepository` (paridade com `ignore list/add/remove`); seção "Itens ignorados" em Configurações lista, adiciona com motivo, remove e desfaz; `MainViewModelTests` (6: persistência/case-insensitive/undo adicionar e remover/validação) + `SqliteStateRepositoryTests.IgnoreCrud_RemoveThenReAdd_RestoresKeyAndReason` + `DriverScanCoordinatorTests.ScanAsync_ReflectsIgnoredAddedAndRemovedOnNextScan`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 310 verdes |
| `PROD-03` | P1 | `PROD` | Ação contextual "Ignorar esta atualização" (menu/overflow, nunca botão redundante por linha) com toast de desfazer | Estilo documentado em `docs/style-guide.md` §7; overflow `⋯` + `ContextMenu` temático abre "Ignorar esta atualização" (sem botão redundante por linha); item sai de `VisibleScanRows` e é persistido no repositório; toast inferior com "Desfazer" restaura o item e limpa o ignore; `MainViewModelTests.IgnoreScanRowAsync_RemovesFromScanShowsToastAndUndoRestores` cobre scan/toast/undo; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 311 verdes |
| `PROD-04` | P1 | `PROD` | Progresso por item com fases (backup → download → validação → instalação) e cancelamento | `InstallProgress`/`InstallPhase` reportados pelo `DriverUpdateOrchestrator` em cada fase (backup → download → validação → instalação) com propagação por elevação (arquivo de progresso) e cancelamento real (`CancellationToken` + kill do processo elevado); `MainViewModel` expõe `IsUpdating`/`UpdateStage`/`UpdateItemText`/`UpdatePercent`/`CancelUpdate` e painel no Scanner mostra etapa atual com botão Cancelar; `DriverUpdateOrchestratorTests.ApplyCandidateAsync_ReportsProgressForEachPhaseInOrder` + `ApplyCandidateAsync_WhenCancelled_ThrowsWithoutInstalling` + `MainViewModelTests.UpdateAllAsync_ReportsPhaseProgressAndAllowsCancel`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 314 verdes |
| `PROD-07` | P1 | `PROD` | Exportar inventário e histórico (CSV e JSON) pela UI e CLI | `ExportService` gera CSV RFC 4180 (UTF-8 BOM) e JSON válido para inventário/histórico, com caminho padrão `Documentos\DriverManager`; CLI `inventory --export csv|json [--out]` e `history --export csv|json [--out]`; botões "Exportar CSV/JSON" no Inventário e "Histórico CSV/JSON" em Backup & Histórico; `ExportServiceTests` (6: CSV escapado, JSON parseável, histórico, caminho padrão, formato inválido), `ExportCommandTests` (4) e `MainViewModelTests` (2) — `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 338 verdes |
| `PROD-05` | P1 | `PROD` | Confirmação com plano (dry-run na UI) antes de "Atualizar Todos" | `MainViewModel.OpenUpdateAllPlan`/`ConfirmUpdateAllAsync`/`CancelUpdatePlan` montam o plano com `UpdatePlanItems` (título, origem, `CurrentVersion`→`TargetVersion`, ação) e flags/textos de backup e Ponto de Restauração conforme config; modal `UpdatePlanOverlay` no Scanner lista os itens e proteções, `Cancelar`/`Esc` fecha sem elevar/instalar e `Instalar plano` só então executa; `MainViewModelTests.OpenUpdateAllPlan_ListsVersionsAndProtection_CancelDoesNotInstall` + `OpenUpdateAllPlan_WithoutRestorePointSetting_ReportsNoRestorePoint` + `ConfirmUpdateAllAsync_ExecutesPlanOnlyAfterConfirmation`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 317 verdes |
| `PROD-06` | P1 | `PROD` | Tray icon + minimizar para bandeja coerente com `supportsTrayLaunch`/`--minimized` | `NotifyIconTrayIcon`/`TrayController`/`TraySession` (`ShutdownMode=OnExplicitShutdown`): fechar oculta na bandeja, duplo-clique/menu "Abrir" restaura, "Sair" encerra limpo, `--minimized` inicia oculto; `savano.app.json` com `supportsTrayLaunch: true`; `TraySessionTests` (9) + `SavanoManifestTests.Manifest_DeclaresTraySupportImplementedByDesktop`; `dotnet build -c Release` 0 warnings e `dotnet test -c Release` 326 verdes |
| `DIST-03` | P1 | `DIST` | `dotnet publish` self-contained win-x64 single-file + ReadyToRun + versão/hash publicados | `scripts/publish.ps1` publica Desktop e CLI com `-r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true` e gera `SHA256SUMS.txt`/`release-info.json`; Desktop 0.5.0 = 78,28 MB (`c48615a0...a1bacfd`), CLI = 39,22 MB (`e8495d7a...125bfec`), hashes idênticos em duas execuções; smoke test nos binários publicados: `driver-manager 0.5.0`, `inventory --json --limit 5: OK (5 itens)`, `scan --json: OK`; tamanho/hash/como reproduzir em `docs/distribution.md` e README |
