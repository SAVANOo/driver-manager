# Backlog Exploratório — driver-manager

> **Rule 3.1 / 3.2:** Este documento registra **objetivo, hipóteses, evidências, restrições e riscos** antes de codar. Cada frente abaixo foi quebrada em cartões verificáveis em `docs/kanban.md` (prefixo de ID = frente).
>
> **Última revisão exploratória:** 2026-06 (varredura completa do código, docs, temas e scripts).

---

## 1. Objetivo

Construir um gerenciador pessoal de drivers nativo para Windows — `DriverManager.Core` (motor), `DriverManager.Desktop` (WPF) e `DriverManager.Cli` — transparente e seguro, sem propagandas, bloatware ou restrições artificiais de recursos.

Esta rodada amplia o objetivo para **qualidade de produto**, não só funcionalidade: fechar dívidas de **fontes/tipografia**, **performance**, **padronização de frontend (Rule 8.0)**, **segurança/menor privilégio**, **arquitetura**, **testes/CI**, **observabilidade**, **paridade CLI↔Desktop**, **distribuição** e **governança de documentação**.

## 2. Como ler este documento

- Cada **frente** tem: motivação com **evidências rastreáveis** (`caminho:linha`), **hipóteses**, **restrições**, **riscos** e os **cartões** correspondentes.
- Um cartão só existe no Kanban se tiver **critério de verificação objetivo**.
- Prefixos de cartão: `TYPE` (tipografia/fontes), `PERF` (performance), `UI` (frontend/design system), `A11Y` (acessibilidade), `SEC` (segurança), `ARCH` (arquitetura/código limpo), `DATA` (persistência), `TEST` (testes/CI), `OBS` (observabilidade), `PROD` (produto/paridade), `DIST` (distribuição/launcher), `DOC` (documentação).
- Numeração `-NN` é estável; novos cartões entram no fim da respectiva frente.

---

## 3. Decisões Arquiteturais Fechadas

- **Linguagem / Runtime:** C# / .NET 9 (Windows x64).
- **Arquitetura de entrega:** `DriverManager.Core` (domínio/infra) + `DriverManager.Cli` + `DriverManager.Desktop` (WPF) + `DriverManager.Tests` (xUnit).
- **Catálogo híbrido e plugável (`IDriverCatalogProvider`)**: WUA COM (WHQL), Microsoft Update Catalog (por Hardware ID) e Game Runtimes (Winget/fontes oficiais).
- **Política de segurança estrita:**
  - Leitura (`inventory`, `scan`, `history`, `ignore list`) **sem** Administrador.
  - Escrita (`backup`, `install`, `update`, `rollback`) **com** elevação.
  - Backup do driver + Ponto de Restauração antes de instalar (desativável só com `--no-restore-point`).
  - Verificação Authenticode obrigatória e `--dry-run`.
  - Ranking `StabilityFirst` (padrão) vs `LatestFirst`.
- **Design System:** Obsidian Crimson + Geist/Geist Mono + símbolo Silicon Core (`docs/style-guide.md`, `docs/design-preview.html`).

## 4. Hipóteses Técnicas Validadas (Fase 1)

1. **Enumeração PnP sem Admin:** WMI (`Win32_PnPSignedDriver` + `Win32_PnPEntity`) coleta Hardware IDs, versão, data, `.inf` e `ConfigManagerErrorCode` sem UAC — implementado em `WmiPnpDataSource`/`WmiHardwareScanner`.
2. **Consulta WUA COM:** `WUApiLib` lista drivers pendentes — implementado em `ComWuaSearcher`/`WuaCatalogProvider`.
3. **Microsoft Update Catalog:** consulta por Hardware ID via HTTP + parsing de `.cab` — implementado em `MicrosoftUpdateCatalogProvider`/`UpdateCatalogHtmlParser`.
4. **Backup/instalação via `pnputil`:** `export-driver` + `add-driver /install` cobrem exportação/staging/install/rollback — implementado.
5. **Ponto de Restauração via WMI:** `SystemRestore` respeita cooldown de 24h do Windows — implementado com resultado tolerante a falha.

---

## 5. Mapa Exploratório de Melhorias

### Frente A — Tipografia & Fontes (`TYPE`)

**Por que (evidência):**
- `src/DriverManager.Desktop/Themes/Controls.xaml:5-6` declara `Geist` / `Geist Mono`, mas o app **não empacota nenhum arquivo de fonte** (`src/DriverManager.Desktop/Assets/` só contém `app.ico`). Em runtime cai silenciosamente em `Segoe UI`/`Cascadia Mono` — a identidade tipográfica aprovada não existe no produto.
- `docs/design-preview.html:7-9` carrega Geist via **CDN do Google Fonts**; a `Rule 8.5` exige **auto-hospedagem** ("sem CDN de terceiros em runtime") e licença registrada em `docs/style-guide.md`.
- `docs/style-guide.md` não registra **licença** de fonte nem a escala tipográfica.
- Tamanhos de fonte espalhados e fracionários (`11`, `11.5`, `12`, `12.5`, `13.5`, `25`) sem tokens (`MainWindow.xaml` e `Controls.xaml`).
- `tabular-nums` prometido no style-guide **não é aplicado** no WPF (`Typography.NumeralAlignment` ausente) — métricas/versões "dançam" ao atualizar.

**Hipóteses:**
- Empacotar `Geist`/`Geist Mono` como `FontFamily` composta (`pack://application:,,,/Assets/Fonts/#Geist`) funciona em WPF .NET 9 sem dependência de fonte instalada no SO.
- Substituir todos os `FontSize` literais por chaves de recurso é mecânico e não altera layout (validação visual).

**Restrições:** licença OFL permite redistribuição com aviso de copyright; nomes de família precisam bater com o nome interno do `.ttf`; WPF não tem `font-display` (usar `TextOptions`/fallback).

**Riscos:** fonte embarcada sem subconjunto aumenta o binário (~200–600 KB por família, aceitável); nomes de família errados falham silenciosamente (mitigar com teste/inspeção visual e `Fonts.GetFontFamilies`).

**Cartões:** `TYPE-01` … `TYPE-05`.

---

### Frente B — Performance & Fluidez (`PERF`)

**Por que (evidência):**
- `WmiHardwareScanner` executa **duas consultas WMI completas** (`ReadEntities` + `ReadSignedDrivers`) — a meta original registra **~7s**, alvo `< 300ms`.
- `SqliteStateRepository` abre conexão por operação com `Pooling = false` e **não ativa WAL/busy_timeout** (`SqliteStateRepository.cs:33`) — múltiplas leituras por scan pagam custo de I/O.
- Desktop executa `ScanAsync(..., CancellationToken.None, ...)` (`MainWindow.xaml.cs:165`) — **scan não cancelável**; botão "Verificar" fica travado.
- `ApplyCoordinatorSnapshot` chama `BindInventory` sempre que a contagem muda (`MainWindow.xaml.cs:190-192`), re-renderizando a lista inteira durante o scan.
- `WuaCatalogProvider(online:false)` no desktop **não usa cache** de catálogo, embora `catalog_cache` exista no SQLite.
- Nenhum **timing** coletado/exibido: performance é opinião, não medida.
- `ResumableHttpDownloader` baixa sequencialmente, sem progresso nem limite de concorrência.

**Hipóteses:**
- `SetupAPI`/`CfgMgr32` via P/Invoke (`SetupDiGetClassDevs` + `SetupDiGetDeviceRegistryProperty`) enumera o mesmo conjunto em < 300ms, mantendo `IPnpDataSource` como contrato e um `NativePnpDataSource` alternativo.
- WAL + pooling + `busy_timeout` reduzem latência por operação em > 5x em leitura concorrente.
- Cancelamento cooperativo limpa o estado da UI em < 500ms.

**Restrições:** P/Invoke exige structs corretas e testes de paridade com WMI; trimming pode remover interop (cuidado em publish); WAL cria arquivos `-wal`/`-shm` (limpeza/backup precisam considerar).

**Riscos:** enumeração nativa divergir do WMI (dispositivos fantasma, nomes locais); otimização prematura sem métrica (mitigar: `PERF-02` antes de `PERF-01`); cache obsoleto servir atualização inexistente (mitigar TTL + invalidação explícita).

**Cartões:** `PERF-01` … `PERF-10`.

---

### Frente C — Padronização de Frontend & Design System (`UI`)

**Por que (evidência):**
- `MainWindow.xaml.cs` tem **641 linhas** de lógica de UI (filtros, empty state, tooltips, orquestração, MessageBox) e `MainWindow.xaml` 650 — **sem MVVM**, sem `ICommand`, violando `Rule 6.4` (apresentação não deve conter regra/persistência).
- **54 strings em português hardcoded** no code-behind + dezenas no XAML — sem catálogo de recursos (`Rule 6.3`).
- Erros crus na UI: `StatusFooterText.Text = $"Erro ao carregar inventário: {ex.Message}"` (`MainWindow.xaml.cs:127`) — viola `Rule 4.6` (zero vazamento de erro).
- **Drift de tokens**: `docs/style-guide.md` define `AccentSoft` dark como `#24E04848`; `DarkTheme.xaml:14` usa `#291A1D`. `OkSoft/WarnSoft/DangerSoft` existem no tema e **não** no style-guide. Fonte única de verdade inexistente.
- Loading usa **radar girando + barra pulsante genérica** (`StartRadarAnimation`) — contraria `Rule 5.8` (assinatura animada própria Silicon Core, ex. `stroke-dashoffset`).
- Não há **skeleton loaders** nem splash/entrada animada (`Rule 5.7`).
- Tema só `dark`/`light`; sem **"seguir o sistema"** e sem reação a mudança de tema do Windows (`ThemeManager` aplica uma vez no startup).
- `WindowChrome` com `CornerRadius=12` e maximização não tratada (overlap de taskbar / snap layouts em WPF são falhas conhecidas).
- `MessageBox` nativo do Windows quebra o tema (aparece claro em Dark) e não é testável.

**Hipóteses:**
- MVVM completo (ViewModels + `ICommand` + `INotifyPropertyChanged`) reduz o code-behind a ~100 linhas (só chrome) e torna filtros/estados testáveis sem WPF.
- Um dicionário `Strings.xaml` (ou `ResourceManager`) elimina strings mágicas e prepara i18n futura sem custo.
- Skeleton com altura igual ao conteúdo final evita salto de layout (equivalente a CLS).

**Restrições:** WPF data binding não substitui `Dispatcher` para progresso; testes de ViewModel não podem referenciar `Window`; `MessageBox` deve ser substituído por janela própria com `Owner` e `ShowDialog`.

**Riscos:** refatoração MVVM regride comportamento (mitigar com testes de ViewModel e checklist manual); troca de tokens altera contraste (mitigar `UI-10`).

**Cartões:** `UI-01` … `UI-14`.

---

### Frente D — Acessibilidade & Teclado (`A11Y`)

**Por que (evidência):**
- `grep AutomationProperties` no Desktop retorna **zero** ocorrências; botões de ícone (minimizar/maximizar/fechar) e nav não têm nome acessível.
- Nenhum `AccessKey`, `TabIndex` ou `FocusVisualStyle` próprio; só **um** `IsKeyboardFocused` trigger em `Controls.xaml:236`.
- `Rule 5.4` (WCAG AA) e `Rule 8.3` (teclado completo, anéis de foco visíveis) não são atendidos.
- Alto contraste do Windows não é considerado (`SystemParameters.HighContrast`).

**Hipóteses:** `AutomationProperties.Name/HelpText` + `KeyboardNavigation` + `FocusVisualStyle` cobrem AA em app desktop; live regions via `AutomationPeer.RaiseNotificationEvent` (Win10+) anunciam scan/footer.

**Restrições:** WPF expõe pouco de ARIA; validar com **Inspect.exe / UI Automation**, não com axe.

**Riscos:** foco visível conflitar com o visual aprovado (mitigar token de foco dedicado); alto contraste exigir paleta alternativa.

**Cartões:** `A11Y-01` … `A11Y-04`.

---

### Frente E — Segurança & Menor Privilégio (`SEC`)

**Por que (evidência):**
- `src/DriverManager.Desktop/app.manifest` declara `requestedExecutionLevel level="requireAdministrator"` — **o app inteiro roda elevado**, contrariando a política (leitura sem Admin) e violando menor privilégio; agrava superfície de ataque (scraping HTTP e parsing de HTML rodando como Administrador).
- `DriverUpdateOrchestrator` executa `candidate.Package.InstallCommand` **antes de qualquer validação de assinatura/checksum** (`DriverUpdateOrchestrator.cs:120-123`); `.inf` local **pula** checagem Authenticode (`InstallLocalPackageAsync`, `ext != .inf`).
- `ResumableHttpDownloader`: aceita qualquer esquema/URL, **sem limite de tamanho**, sem validar `Content-Length`, sem restringir hosts de redirect.
- `WindowsPackageExtractor` extrai `.zip`/`.cab` **sem limite de bytes/arquivos** (risco de zip-bomb) e sem verificação de path traversal explícita.
- `MicrosoftUpdateCatalogProvider` faz scraping sem timeout próprio nem limite de corpo (HttpClient passado de fora com configurações divergentes: CLI 15s vs Desktop 5min).
- `JsonSettingsStore.LoadAsync` engole **qualquer** exceção (`catch { return new AppSettings(); }`) — corrupção silenciosa.
- Sem **instância única** (dois apps podem escrever o mesmo SQLite) e sem log de auditoria persistente.
- `History.Notes` grava `installResult.Output` cru (stdout do `pnputil`, pode conter caminhos internos).

**Hipóteses:**
- `asInvoker` + elevação **por operação** (relançar helper elevado com args/pipe) mantém leitura sem UAC e escrita com UAC.
- Limites de download/extração (ex.: 2 GB, 5.000 arquivos, razão de compressão 200x) bloqueiam bombas sem quebrar pacotes legítimos.
- Fail-closed: pacote sem checksum **ou** sem Authenticode válido nunca é instalado.

**Restrições:** `pnputil`/WMI restore point exigem elevação real; helper elevado precisa comunicar resultado (arquivo/pipe/exit code) e não pode herdar o HTTP client; Authenticode não cobre todos os `.inf` (assinatura em `.cat`).

**Riscos:** elevação por operação adiciona complexidade de IPC e UX (mitigar spec em cartão); limites agressivos podem rejeitar driver grande legítimo (mitigar configurável + mensagem clara).

**Cartões:** `SEC-01` … `SEC-10`.

---

### Frente F — Arquitetura & Código Limpo (`ARCH`)

**Por que (evidência):**
- **Composition root duplicado**: `Program.cs` e `MainWindow.xaml.cs` constroem os mesmos ~10 serviços manualmente (`Rule 6.3`).
- Parsing de opções **repetido em 8 comandos** com `switch`/`for` próprios (`Rule 6.5`).
- Sem `Directory.Build.props` / `Directory.Packages.props`: `Version`, `Nullable`, `TargetFramework` e versões NuGet repetidos/divergentes; sem idioma padrão.
- Versão **tripla e divergente**: UI exibe `v0.4.0 · Desktop` (`MainWindow.xaml:68`), CLI responde `0.2.0` (`Program.cs:21`), `savano.app.json` sem versão.
- Sem `.editorconfig`/analyzers/TreatWarningsAsErrors — `Rule 5.1` não é executável em C#.
- Handlers `async void` no Desktop (exceções não tratadas derrubam o app).
- `WmiHardwareScanner` com bloco indentado incorretamente e método longo (legibilidade).

**Hipóteses:** `Microsoft.Extensions.DependencyInjection` + `ServiceCollection` compartilhado é suficiente e não pesa no startup; um `ArgParser` mínimo (sem dependência) elimina a duplicação; CPM (`Directory.Packages.props`) resolve drift de versões.

**Restrições:** WPF e CLI compartilham `Core`, mas não o host; container deve ser criado em `App.OnStartup` e em `Program.Main`.

**Riscos:** refatoração ampla quebrar binário (mitigar commit por cartão e testes); DI "por DI" sem ganho (mitigar exigindo teste de resolução e redução de linhas).

**Cartões:** `ARCH-01` … `ARCH-11`.

---

### Frente G — Testes, CI & Qualidade (`TEST`)

**Por que (evidência):**
- **Não existe workflow de CI** em `.github/` (apenas `pull_request_template.md`) — `Rule 3.6`/`Rule 5.x` não são aplicados automaticamente.
- **104 testes** (eram 32 no início da rodada); segurança (downloader, extração, fail-closed, elevação), migrações e logging já cobertos. Ainda **zero** para WPF (`DriverManager.Desktop`), parsing de opções da CLI, `WindowsPrivilegeChecker`/`WindowsRegistryStartupManager`/`ThemeManager` e `ComWua*`.
- Sem medição de cobertura (coverlet collector presente, threshold ausente).
- Parser do Update Catalog depende de fixtures inline (não há snapshot versionado do HTML real).
- `savano.app.json`/scripts sem validação automatizada.

**Hipóteses:** `dotnet test` + `dotnet build -warnaserror` em GitHub Actions (windows-latest) cobre o gate mínimo; ViewModels testáveis (após `UI-01`) permitem cobertura de UI sem WPF.

**Restrições:** runner Windows obrigatório (WPF, P/Invoke, COM); testes de WUA/pnputil precisam de mocks (já existem interfaces); não executar operações destrutivas em CI.

**Riscos:** CI lento/infrequente; cobertura virar vaidade (mitigar threshold só no Core e foco em caminhos críticos de segurança).

**Cartões:** `TEST-01` … `TEST-08`.

---

### Frente H — Observabilidade & Diagnóstico (`OBS`)

**Por que (evidência):**
- **Nenhum logging**: `grep ILogger/Log(` retorna zero; erros vão só para `Console.Error` ou footer da UI. Sem rastro para diagnosticar falha de `pnputil`/WUA em máquina do usuário.
- `Rule 4.6` pede logger estruturado privado e `Rule 5.2` cita scripts `doctor` — nenhum dos dois existe.
- Sem handler global de exceções no Desktop (`async void` pode encerrar o processo sem relatório).
- Sem timings de provedor (quem foi lento: WUA, Catalog ou Winget?).

**Hipóteses:** um `IAppLogger` próprio (JSONL em `%LOCALAPPDATA%\DriverManager\logs`, rotação por tamanho/dia) resolve sem trazer Serilog; `doctor` read-only em JSON é testável e útil para suporte.

**Restrições:** logs não podem conter secrets/PII desnecessária (`Rule 4.7`); `doctor` **nunca** escreve.

**Riscos:** log verboso crescer sem limite (mitigar rotação + retenção); vazar caminho de usuário em relatório compartilhado (mitigar scrub).

**Cartões:** `OBS-01` … `OBS-04`.

---

### Frente I — Produto & Paridade CLI ↔ Desktop (`PROD`)

**Por que (evidência):**
- **Fontes divergentes**: o Desktop escaneia só `WuaCatalogProvider(online:false)` + `WingetGameRuntimeProvider` (`MainWindow.xaml.cs:155-159`), enquanto a CLI suporta `--online`, `--include-catalog`, `--include-games`. O Update Catalog **nunca** é consultado pelo app gráfico.
- Gestão de ignorados e `history --json` existem só na CLI; não há UI para ignorar/desfazer.
- Atualização em lote sem **dry-run/confirmação com plano** e sem progresso por item — só texto no footer.
- `savano.app.json` declara `supportsTrayLaunch: true` e o autostart escreve `--minimized`, mas **não existe tray icon** — iniciar com o Windows deixa o app inacessível/minimizado na taskbar.
- Sem exportação de inventário/histórico, sem agendamento, sem detalhe de operação.
- Sem splash (ver `UI-08`) e sem feedback de bloqueio quando falta Admin além de `MessageBox`.

**Hipóteses:** a paridade pode ser garantida por uma camada `ScanOptions`/`AppSettings` compartilhada, consumida por CLI e Desktop, reduzindo divergência; bandeja via `NotifyIcon` (WinForms interop) ou `Shell_NotifyIcon` P/Invoke é viável em WPF.

**Restrições:** tray exige `Application.ShutdownMode` explícito para não encerrar ao fechar janela; agendamento usa Task Scheduler (requer consentimento do usuário).

**Riscos:** paridade forçar UI poluída (mitigar toggles em Configurações, não na tela principal); tray mal implementado deixa processo zumbi (mitigar teste manual + encerramento limpo).

**Cartões:** `PROD-01` … `PROD-11`.

---

### Frente J — Distribuição, Empacotamento & Launcher (`DIST`)

**Por que (evidência):**
- `Rule 5.7` exige `scripts/install-desktop-shortcut.ps1` + `scripts/launch-<app>.ps1` + `assets/<app>.ico` — só existem `build.ps1`/`start.ps1`; `start.ps1` exige build prévio e não cria atalho.
- `savano.app.json` declara `runtime: "bridge"` (não existe bridge; é app desktop nativo) e `supportsTrayLaunch: true` sem implementação.
- Publicação é **framework-dependent** (`bin/Release/net9.0-windows`) — exige .NET 9 instalado.
- Executável **não assinado**; sem CHANGELOG; sem hash publicado.
- `app.manifest` sem declaração de DPI-aware/compatibilidade (verificar nitidez em 125/150%).

**Hipóteses:** `dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true` gera executável único funcional; Authenticode com certificado de assinatura de código (ou autossignado para uso pessoal, documentado) resolve reputação/smartscreen.

**Restrições:** self-contained aumenta tamanho (~70–150 MB); WPF não suporta trimming agressivo plenamente (usar ReadyToRun/compressão).

**Riscos:** SmartScreen bloquear exe não assinado (documentar); publish single-file quebrar interop/WUA (validar teste de fumaça).

**Cartões:** `DIST-01` … `DIST-06`.

---

### Frente K — Documentação & Governança (`DOC`)

**Por que (evidência):**
- `docs/roadmap.md` §7 trata GUI como "Fase 2 — Futura", mas o `DriverManager.Desktop` **já existe**; §2 (estrutura) não lista `Desktop` nem `Themes/ViewModels`.
- `README.md` não cita Desktop features (tray, temas, auto-scan), nem arquitetura, nem diagnóstico.
- `docs/style-guide.md` sem licença de fontes, sem tokens soft, sem tabela de contraste, sem diretriz de movimento/splash.
- Sem ADRs apesar de decisões fortes (COM WUA, SQLite, `asInvoker`, scraping).
- `docs/references/` sem inventário/proveniência (`Rule 8.6`).
- Kanban estava vazio (agora preenchido).

**Hipóteses:** documentar decisões em ADRs curtos reduz retrabalho e acelera onboarding; README com "5 comandos" verificado é o teste de onboarding.

**Restrições:** docs não podem divergir do código (mitigar: cartão de doc só conclui com grep/validação); `Rule 0.2` proíbe editar `.savano-playbook/`.

**Riscos:** doc apodrecer (mitigar critério "consistente com código" e revisão no PR).

**Cartões:** `DOC-01` … `DOC-05`.

---

### Frente L — Persistência & Dados (`DATA`)

**Por que (evidência):**
- Schema criado com `CREATE TABLE IF NOT EXISTS` **sem versionamento** (`SqliteStateRepository.cs:62-110`): alterar coluna em versão futura **não migra** bancos existentes — corrupção/erro silencioso.
- `IsIgnoredAsync` carrega **toda** a tabela de ignorados a cada verificação (`SqliteStateRepository.cs:284-297`).
- `GetBackupsAsync` sem `LIMIT`; sem retenção/limpeza de cache e backups antigos (crescimento infinito).
- Sem export/import de estado (migração de máquina impossível).
- `Pooling=false` e sem WAL (ver `PERF-03`).

**Hipóteses:** `PRAGMA user_version` + migrações incrementais idempotentes resolve evolução de schema; consulta `EXISTS` por chave remove carga desnecessária.

**Restrições:** migração precisa rodar em banco temporário nos testes (`Rule 5.2`) e nunca perder histórico; WAL exige checkpoint no fechamento.

**Riscos:** migração destrutiva (mitigar backup `.db.bak` antes de migrar + teste de upgrade com seed).

**Cartões:** `DATA-01` … `DATA-04`.

---

## 6. Restrições & Riscos Transversais

- **Privilégios UAC:** qualquer cartão de escrita só passa se testado nos dois modos (Admin e não-Admin).
- **Regressão de drivers:** versão mais nova ≠ mais estável; mitigado por `StabilityFirst`, ignorados, backup, rollback.
- **Fragilidade do Update Catalog:** sem API oficial; provedor isolado, parsing tolerante e cache com TTL.
- **Assinatura de pacotes:** terceiros podem usar `.exe`/`.msi` assinados em vez de `.inf`/`.cat`; validador deve cobrir ambos (hoje cobre arquivo baixado, mas não `InstallCommand`).
- **Rule 0.2:** `.savano-playbook/` e `.claude/skills/savano-*` são somente leitura.
- **Sem CI** hoje: nenhum gate automático sustenta os demais cartões — por isso `TEST-01` e `SEC-01` são P0.

## 7. Metas de Performance & Desktop (mensuráveis)

| Métrica | Baseline atual | Meta | Cartão |
| --- | --- | --- | --- |
| Enumeração PnP | ~7s (WMI, 2 queries) | `< 300ms` warm / `< 700ms` cold | `PERF-01` |
| Scan completo (WUA + Winget) | `hardware=236ms wua=3874ms winget=1944ms total=6115ms` (CLI `scan --include-games --timings`, 2026-06) | medido e exibido; regressão barrada em CI (alvo ≤ 5s) | `PERF-02` |
| Operação SQLite (leitura) | conexão nova por operação | `> 5x` mais rápida (WAL + pooling) | `PERF-03` |
| Cancelamento de scan | implementado (`Esc`) | `< 500ms` | `PERF-05` (concluído) |
| Cold start do Desktop | `1013–1149ms` interno (`desktop.ready windowShownMs`); mediana `1277ms` processo→janela responsiva (`docs/performance.md`) | `< 1.5s` até janela interativa | `PERF-08`/`DIST-03` |
| Download retomável | sequencial, sem progresso | paralelo limitado + progresso por item | `PERF-06` |

## 8. Definition of Done Global (aplicada a todo cartão)

1. `dotnet build -c Release` limpo (0 warnings com `TreatWarningsAsErrors` quando `ARCH-03` entrar).
2. `dotnet test DriverManager.sln` verde em banco/arquivo temporário (`Rule 5.2`).
3. Testes novos/atualizados cobrindo o caminho alterado (inclusive fail-closed de segurança).
4. Critério de verificação do cartão **evidenciado** (saída de comando, teste, screenshot ou diff de token).
5. Docs afetados atualizados (`style-guide`, `roadmap`, `README`, este backlog, `kanban`).
6. Sem regressão de privilégio: leitura continua funcionando sem Admin.

---

## 9. Decisões Registradas — Rodada 2 (defaults aprovados)

O usuário autorizou seguir com os defaults recomendados no Goal Mode sem novas confirmações.

1. **Runtime do desktop no contrato IDP:** manter `runtime: "bridge"` no `savano.app.json` (não há tipo `desktop-native` na Rule 7.1). Ajuste do contrato é mudança cross-repo no playbook/IDP, fora do escopo deste repositório.
2. **Tray icon (`PROD-06`):** implementar com `NotifyIcon` (WinForms interop) e então atualizar `supportsTrayLaunch` para `true`; fechar minimiza para bandeja, duplo-clique restaura.
3. **Assinatura de código (`DIST-04`, `SEC-09`):** usar certificado **autossignado documentado** e script de assinatura reproduzível; trocar por OV/EV no futuro é só apontar o certificado.
4. **Empacotador (`DIST-05`):** Inno Setup (upgrade limpo, preserva `%LOCALAPPDATA%`, sem identidade MSIX/Store).
5. **Publicação (`DIST-03`):** self-contained single-file win-x64 + ReadyToRun, com tamanho e SHA-256 documentados.
6. **Aprovação visual (`UI-06`, `UI-08`):** conceito de assinatura animada `stroke-dashoffset` da Silicon Core e splash aprovados; respeitar `SystemParameters.ClientAreaAnimation`.
7. **Fase 3 (`PROD-09`, `PROD-10`):** executar apenas **spikes documentados** (offline e dispositivos fantasma); nenhum código destrutivo sem plano aprovado.
8. **Agendamento (`PROD-08`):** incluir, opt-in desligado por padrão, com criação/remoção da tarefa pelo app.
9. **LGPD/privacidade (`SEC-08`):** `privacy erase` remove banco/ignorados/cache/logs; pastas de backup exportadas só são removidas com confirmação explícita (`--include-backups` / checkbox).
10. **Retenção (`DATA-03`):** cache/downloads 30 dias; máximo 200 backups; nunca remover backup com rollback disponível.
11. **Ordem do último P0:** implementar `PERF-02` (timings) como baseline e em seguida `PERF-01` (PnP nativo) com meta `< 300ms` warm / `< 700ms` cold.
