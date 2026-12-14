# Changelog

Todas as mudanças notáveis deste projeto são documentadas neste arquivo.
Formato baseado em Keep a Changelog; as entradas são geradas a partir de conventional commits.

## [1.1.0] - 2026-12-14

Primeira release pública consolidada após a rodada de hardening e padronização
(92 cartões do Kanban concluídos desde a 0.5.0 interna).

### Security
- Menor privilégio: app `asInvoker` com elevação por operação (`--elevated-run`).
- Downloader só HTTPS com allowlist de hosts, limite de bytes e timeout.
- Extração com proteção anti zip-bomb/zip-slip; `InstallCommand` restrito a `winget` (allowlist).
- SQLite com WAL, pooling, `busy_timeout` e migrações versionadas com backup automático.
- Logs estruturados JSONL com rotação/retenção; handler global de exceções sem vazamento de detalhes.
- Instância única, auditoria append-only, `privacy export/erase` (LGPD) e autenticação de binário no `doctor`.

### Added
- Desktop em MVVM com bindings, tema "seguir o sistema", alto contraste, skeletons, splash e animação Silicon Core.
- Tray icon (fechar minimiza para bandeja), busca/filtro no histórico, exportação CSV/JSON, tela de Diagnóstico.
- Agendamento opt-in de verificação (Task Scheduler) e confirmação com plano antes de atualizar em lote.
- Fontes Geist/Geist Mono embarcadas; `tabular-nums`; tokens de raio e de tipografia; paridade de tokens com o style guide.
- CLI: `doctor`, `privacy`, `ignore`/`history` na UI, parser único de argumentos, `--timings` e cache WUA/Update Catalog.
- Distribuição: publish self-contained single-file (win-x64, ReadyToRun), assinatura Authenticode, instalador Inno Setup e pacote portátil para a Savano Store.

### Changed
- Versão única em `Directory.Build.props` propagada para CLI, UI e `savano.app.json`.
- Composition root único (`AppServiceGraph`), DI no Desktop e apresentação testável no Core.
- Enumeracao PnP nativa (SetupAPI/CfgMgr32) com fallback WMI; cold start com inicialização assíncrona.

## [0.5.0] - 2026-12-14

### Added
- **dist:** adiciona instalador Inno Setup com upgrade e desinstalacao preservando dados (DIST-05) (0acaa93)
- **desktop:** adiciona filtro e detalhe seguro no historico (PROD-11) (455d0da)
- **desktop:** adiciona verificacao periodica opt-in via Task Scheduler (PROD-08) (dcc85a6)
- **desktop:** adiciona tela de diagnostico de provedores (OBS-04) (cc469e1)
- **sec:** doctor reporta SHA-256 e Authenticode do proprio binario (SEC-09) (f73a50e)
- **ui:** unifica estados vazio, erro e loading no StateView (UI-14) (f2c1694)
- **ui:** padroniza raios concentricos em tokens (UI-13) (30b0349)
- **ui:** substitui dialogo nativo por dialogo in-app tematico (UI-11) (b039ce6)
- **perf:** cacheia resultados WUA no catalog_cache com TTL e invalidacao manual (PERF-09) (4d22ef2)
- **perf:** inicializa SQLite e auto-scan fora do thread da UI no cold start (PERF-08) (cca6731)
- **perf:** evita rebind total do inventario em snapshots identicos (PERF-07) (78d7631)
- **perf:** adiciona downloads paralelos com SemaphoreSlim e progresso por item (PERF-06) (#49) (3f5f0fc)
- **type:** valida DPI 100/125/150% e fallback tipográfico (TYPE-05) (#48) (9fbf374)
- **data:** adiciona retencao e limpeza configuraveis (DATA-03) (#47) (504fff5)
- **dist:** assina executaveis com Authenticode e documenta processo (DIST-04) (edf2315)
- **dist:** publica executaveis self-contained win-x64 (DIST-03) (b7a776d)
- **prod:** exporta inventario e historico em CSV e JSON (PROD-07) (05ef2ab)
- **prod:** adiciona tray icon e minimizacao para bandeja (PROD-06) (24192a7)
- **prod:** adiciona confirmacao com plano antes de atualizar todos (PROD-05) (7001db4)
- **prod:** reporta progresso por fase e permite cancelar atualizacao (PROD-04) (02088c0)
- **prod:** adiciona ignorar atualizacao contextual com toast de desfazer (PROD-03) (c10cdd8)
- **prod:** adiciona gestao de itens ignorados na UI desktop (PROD-02) (#38) (9bae6e4)
- **obs:** adiciona comando doctor somente leitura com suporte a json (OBS-02) (#37) (69e6898)
- **arch:** adotar OperationResult e ErrorCode nas operacoes (ARCH-07) (#36) (dc9f51d)
- **desktop:** injetar Microsoft.Extensions.DependencyInjection no composition root (4395a11)
- **arch:** centraliza versao unica para CLI, UI e savano.app.json (ARCH-05) (#34) (e38dc65)
- **sec:** adiciona exportacao e exclusao de dados pessoais (SEC-08) (f687079)
- **sec:** adiciona auditoria append-only de operacoes (SEC-07) (bf5bde0)
- **a11y:** adiciona tema de alto contraste reativo (A11Y-04) (#30) (5f4f02f)
- **a11y:** anuncia status do scan via UIA notification (A11Y-03) (4437fda)
- **ui:** add system theme option with live Windows theme reaction (UI-09) (f062bb5)
- **ui:** adiciona ciclo de splash Silicon Core com orcamento de cold start (UI-08) (29eece8)
- **ui:** adiciona skeleton loaders no Scanner, Inventário e Histórico (UI-07) (dad605c)
- **ui:** adiciona assinatura animada Silicon Core no scan e splash (UI-06) (bb78b7c)
- **hardware:** adiciona cache de inventário com TTL, invalidação PnP e atualização manual (PERF-04) (4e19e10)
- **scan:** expõe timings de hardware e provedores em log, CLI e footer (PERF-02) (a1d260a)
- **ui:** adiciona tokens de escala tipográfica (#21) (38f2c24)
- **hardware:** enumeração PnP nativa via SetupAPI/CfgMgr32 com fallback WMI (PERF-01) (17ca9de)
- **ui,docs:** tabular-nums, ADRs e inventario de referencias (TYPE-04, DOC-04, DOC-05) (e8d4cfa)
- handler global, instancia unica e cobertura no CI (OBS-03, SEC-06, TEST-05, TEST-07) (053bb71)
- **ui,dist,docs:** paridade de tokens, savano.app.json e README (UI-04, DIST-02, DOC-02) (cfd7f0b)
- paridade de fontes do scan entre CLI e Desktop (PROD-01) (2725aa1)
- **a11y:** navegacao por teclado, foco visivel e cancelamento (A11Y-01/02, PERF-05) (b966a89)
- **ui:** elimina vazamento de erro cru na interface (UI-03) (9f33445)
- **ui:** design-preview usa fontes locais sem CDN (TYPE-02) (01376d3)
- **ui:** auto-hospeda Geist e Geist Mono no app WPF (TYPE-01) (110deff)
- **security:** eleva por operacao com app asInvoker (SEC-01) (fb3a85a)
- **data:** migracoes versionadas com user_version e backup (DATA-01) (fd95cb0)
- **security:** fail-closed para InstallCommand com allowlist estrita (SEC-04) (bb81f65)
- **security:** limita extracao de pacotes contra zip bomb e zip-slip (SEC-03) (7b350d6)
- **security:** endurece downloader com budget e allowlist (SEC-02) (38e6f94)
- logging estruturado em JSONL com rotacao e retencao (OBS-01) (b5a9743)

### Fixed
- **arch:** elimina async void com SafeExecute central e cobertura de excecao (ARCH-09) (92cdc9f)
- **sec:** isola COM/WUA em thread STA com timeout e erro tipado (SEC-10) (#59) (8d5de0d)
- **ui:** corrige maximizacao, snap layouts e duplo-clique do WindowChrome (UI-12) (#55) (f58e73b)
- **sec:** isola scraping do Update Catalog com limites e allowlist (SEC-05) (77e025c)
- **ui:** corrige contraste WCAG AA nos temas dark/light (UI-10) (67a6886)

### Performance
- **data:** WAL/pooling/busy_timeout e consultas otimizadas (PERF-03, DATA-02) (3edc1f3)

### Changed
- **arch:** separa tipos em arquivos proprios e padroniza nomenclatura (ARCH-11) (87a938d)
- **core:** document public API and clean WmiHardwareScanner (ARCH-10) (#62) (502316d)
- substitui ramos duplicados por tabelas em version ranking (#60) (d02d617)
- **ui:** migra MainWindow para ViewModel com bindings (UI-01) (0df3a94)
- **ui:** centraliza strings do code-behind em Themes/Strings.xaml (UI-02) (83ac8de)
- **cli:** parser unico de argumentos para os 8 comandos (ARCH-02) (6a39d99)
- composition root unico no Core para CLI e Desktop (ARCH-01) (be1f720)

### Documentation
- **ghost-devices:** registra spike de limpeza de dispositivos fantasma (PROD-10) (5997feb)
- **offline:** registra spike de modo offline e decisao de seguir (PROD-09) (17a5780)
- **kanban:** move SEC-09 para Concluido com evidencia (b6eb3e5)
- documenta estados da UI e licenca OFL no style guide (DOC-03) (6c48842)
- registra decisoes da rodada 2 e torna kanban compativel com goal-run (f3014fb)
- OBS-03, SEC-06, TEST-05 e TEST-07 concluidos (6ee0b90)
- UI-01 concluido (20/21 P0; resta PERF-01) (9fdce69)
- UI-02 concluido (19 P0, resta apenas UI-01) (9c0d76c)
- ARCH-02 e TEST-02 concluidos (18 P0 restantes resolvidos) (fdb19f7)
- PROD-01 concluido no kanban (16 P0 concluidos) (0b46423)
- ARCH-01 concluido no kanban (15 P0 restantes) (677979e)
- atualiza kanban e backlog com 17 cartoes concluidos (f61460d)
- alinha roadmap com a realidade do projeto (DOC-01) (d17ed62)
- mapeia 12 frentes de melhoria e detalha 92 cartoes no kanban (35de76a)

### Tests
- **catalog:** adiciona fixtures reais do Update Catalog e testes offline (TEST-06) (21d4ddd)
- **catalog:** usa WaitAsync no timeout e elimina CA2027 do CI (d8b91ae)
- **perf:** adiciona orcamento de performance CI para parser e ranking (PERF-10) (6b5f82b)
- **desktop:** serializa testes de tema com estado estatico compartilhado (0e4dc0e)

### Build & CI
- adiciona workflow build+test com privilegio minimo (TEST-01) (b53cc6c)

### Chores
- launcher e atalhos padronizados para o desktop (DIST-01) (14f0fc3)
- habilita analyzers .NET e .editorconfig com correcoes (ARCH-04) (b40e044)
- centraliza versao de pacotes e propriedades de build (ARCH-03) (fce178a)
