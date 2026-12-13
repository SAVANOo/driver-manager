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

---

## Em Andamento

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |

---

## A Fazer

### Fila P0 (ordem sugerida de execução)

> Esta fila é um **índice de prioridade**, não uma coluna do Kanban: cada cartão continua na tabela da sua frente.

| Ordem | ID | Cartão | Por que primeiro |
| --- | --- | --- | --- |
| 1 | `TEST-01` | CI mínimo (`build` + `test`) com `permissions: contents: read` | Sem gate automático, nenhuma regra é verificável |
| 2 | `SEC-01` | Menor privilégio (`asInvoker` + elevação por operação) | Risco de segurança estrutural e UX |
| 3 | `SEC-04` | Fail-closed: validação obrigatória antes de **qualquer** instalação | Fecha execução de `InstallCommand` sem validação |
| 4 | `SEC-02` | Hardening do downloader (HTTPS, host allowlist, limites) | Superfície de rede rodando elevado |
| 5 | `SEC-03` | Limites de extração (anti zip-bomb / zip-slip) | Integridade do disco do usuário |
| 6 | `DATA-01` | Migrações versionadas (`PRAGMA user_version`) | Evita corrupção de dados em evoluções |
| 7 | `OBS-01` | Logging estruturado em arquivo com rotação | Diagnóstico impossível hoje |
| 8 | `UI-03` | Zero vazamento de erro na UI (mapear `ex.Message` → mensagens catalogadas) | `Rule 4.6` |
| 9 | `ARCH-01` | Composition root único compartilhado CLI↔Desktop | Base para MVVM/DI/testes |
| 10 | `ARCH-02` | Parser de argumentos único + `record` de opções | Remove 8 duplicações; pré-req de `TEST-02` |
| 11 | `TEST-02` | Testes de parsing de opções e exit codes da CLI | Cobre o parser recém-unificado |
| 12 | `UI-01` | Migrar Desktop para MVVM (`ICommand`, ViewModels) | Habilita `A11Y`, `PROD`, `TEST-04` |
| 13 | `UI-02` | Centralizar strings de UI em recursos | Pré-req de i18n e de testes de texto |
| 14 | `TYPE-01` | Auto-hospedar Geist/Geist Mono | Identidade tipográfica real (`Rule 8.5`) |
| 15 | `TYPE-02` | `design-preview.html` sem CDN de fonte | `Rule 8.5`/`Rule 8.6` |
| 16 | `A11Y-01` | Nomes/labels acessíveis em todos os controles | `Rule 5.4` |
| 17 | `A11Y-02` | Navegação completa por teclado + foco visível | `Rule 5.4`/`8.3` |
| 18 | `PROD-01` | Paridade de fontes do scan no Desktop (Update Catalog + online) | Desktop esconde metade do catálogo |
| 19 | `DIST-01` | Launcher + atalho padronizados | `Rule 5.7` |
| 20 | `DOC-01` | Alinhar roadmap/README com o Desktop existente | Documento hoje contradiz o código |

### Frente A — Tipografia & Fontes (`TYPE`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `TYPE-01` | P0 | Auto-hospedar `Geist` + `Geist Mono` em `Assets/Fonts/` e registrar `FontFamily` via `pack://` em `Controls.xaml`, com arquivo de licença | App renderiza Geist em máquina sem a fonte instalada e **offline**; `Fonts.GetFontFamilies`/inspeção visual confirma; licença OFL registrada em `docs/style-guide.md` |
| `TYPE-02` | P0 | Remover CDN `fonts.googleapis.com` do `docs/design-preview.html` e apontar para cópias locais | Preview abre offline exibindo Geist/Geist Mono; `grep googleapis docs/design-preview.html` vazio; `Rule 8.6` citada no doc |
| `TYPE-03` | P1 | Criar tokens de escala tipográfica (`FontSizeCaption/Body/Title/Display`) e remover tamanhos literais/fracionários do XAML | `grep -E 'FontSize="[0-9]' MainWindow.xaml` retorna apenas tokens/estilos; diff visual sem regressão (screenshots dark/light) |
| `TYPE-04` | P1 | Aplicar `Typography.NumeralAlignment="Tabular"` em versões, contadores e métricas | Versões/contadores usam estilo `NumericText`; ao atualizar valores as colunas não deslocam (antes/depois em screenshot) |
| `TYPE-05` | P2 | Validar legibilidade/fallback em DPI 100/125/150% e com fonte indisponível | Screenshots nos 3 escalonamentos sem clipping; fallback declarado (`Segoe UI Variable`, `Cascadia Mono`) documentado |

### Frente B — Performance & Fluidez (`PERF`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `PERF-01` | P0 | Implementar `NativePnpDataSource` (SetupAPI/CfgMgr32) mantendo `IPnpDataSource`, com seletor e fallback para WMI | `inventory --timings` mostra `< 300ms` warm e `< 700ms` cold na máquina de referência; teste de paridade (mesma contagem/IDs vs WMI com dados de fixture); fallback WMI testado |
| `PERF-02` | P1 | Medir e expor timings do scan (hardware + cada provedor) em log, CLI (`--timings`) e footer do Desktop | Saída lista `hardware`, `wua`, `winget`, `catalog` e total; teste unitário do coletor de timings; baseline registrado em `docs/backlog-exploratorio.md` §7 |
| `PERF-03` | P1 | Ativar `journal_mode=WAL`, `busy_timeout` e pooling no `SqliteStateRepository` | Testes de repositório verdes; teste afirma `PRAGMA journal_mode` = `wal`; benchmark antes/depois documentado (≥ 5x em leitura) |
| `PERF-04` | P1 | Cache de inventário em memória com invalidação por TTL/evento PnP e comando "Atualizar inventário" | Segundo scan em < TTL não reenumerá PnP (teste com mock contando chamadas); botão força reenumeração |
| `PERF-05` | P1 | Cancelamento real do scan (`CancellationTokenSource`, `Esc`, botão Cancelar) | Cancelar interrompe em `< 500ms`, restaura botões e não deixa binding parcial; teste do coordenador com token cancelado |
| `PERF-06` | P2 | Downloads paralelos com `SemaphoreSlim` (limite configurável) e progresso por item | Testes cobrem limite de concorrência, progresso reportado e retomada; download de 2 pacotes não excede o limite |
| `PERF-07` | P2 | Evitar rebind total do inventário a cada snapshot parcial (comparar hash/contagem + último item) | Teste de ViewModel confirma que `BindInventory` não reatribui `ItemsSource` quando o inventário é idêntico |
| `PERF-08` | P2 | Reduzir cold start: inicialização assíncrona do SQLite/serviços e janela interativa antes do scan | Medição documentada `< 1.5s` até janela interativa; auto-scan continua em background sem travar a UI |
| `PERF-09` | P2 | Cachear resultados WUA no `catalog_cache` com TTL e invalidação manual | Segundo scan dentro do TTL não executa COM WUA (mock com contador); botão "Forçar atualização" limpa cache |
| `PERF-10` | P2 | Instrumentar orçamento de performance em CI (teste de regressão do parser/ranking) | Teste de performance determinístico (sem I/O) falha acima do orçamento definido; documentado no PR |

### Frente C — Padronização de Frontend & Design System (`UI`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `UI-01` | P0 | Migrar `MainWindow` para MVVM: `MainViewModel`, `ScannerViewModel`, `InventoryViewModel`, `HistoryViewModel`, `SettingsViewModel` + `ICommand`; code-behind só com chrome | `MainWindow.xaml.cs` ≤ 120 linhas e sem `MessageBox`/regra de negócio; filtros/empty state/tooltips cobertos por testes de ViewModel; app funcional (scan, filtros, tema, backup) |
| `UI-02` | P0 | Extrair strings para `Themes/Strings.xaml` (ou `ResourceManager`) e referenciar por chave | `grep` não encontra texto em português literal no code-behind; troca de uma string em recurso reflete na UI; teste de paridade de chaves |
| `UI-03` | P0 | Substituir `ex.Message` por mensagens catalogadas + log detalhado (SafeError/`ErrorPresenter`) | Simular exceção em inventário/scan/instalação: UI mostra mensagem amigável, log contém detalhe técnico, nenhum stack trace/caminho interno na tela; teste do mapeador |
| `UI-04` | P1 | Corrigir drift de tokens entre `docs/style-guide.md` e `Themes/*.xaml` (ex.: `AccentSoft` dark) e adicionar script de paridade | Script compara chaves/cores dos 2 temas com o style-guide e falha em divergência; doc corrigido; CI roda o script |
| `UI-05` | P1 | Documentar tokens ausentes no style-guide (`OkSoft`, `WarnSoft`, `DangerSoft`, `BtnInk`, `BorderStrong`) para dark e light | Tabela do style-guide contém todos os `x:Key` dos temas (verificado pelo script de `UI-04`) |
| `UI-06` | P1 | Substituir radar/pulso genéricos pela assinatura animada Silicon Core (`stroke-dashoffset`) no loading | Animação aprovada em `design-preview.html`; dura ≤ 1.2s e respeita `SystemParameters.ClientAreaAnimation`; usada em scan e splash |
| `UI-07` | P1 | Skeleton loaders no Scanner, Inventário e Histórico (`Rule 5.7`) | Skeleton visível antes do primeiro dado; altura do skeleton = altura do conteúdo final (sem salto); screenshot dos 3 estados |
| `UI-08` | P1 | Splash/entrada animada com logo Silicon Core (`Rule 5.7`) | Cold start exibe splash < 800ms sem flicker e sem bloquear o scan assíncrono; screenshot/gif de evidência |
| `UI-09` | P1 | Adicionar tema "Seguir o sistema" e reagir a mudança de tema do Windows em runtime | Combo com 3 opções; alterar tema do Windows troca o app ao vivo; preferência persiste em `settings.json` |
| `UI-10` | P1 | Auditar contraste WCAG AA (texto normal ≥ 4.5:1) e corrigir `Muted`/`AccentText`/badges nos 2 temas | Tabela de contraste calculada no style-guide; todos os pares texto/fundo usados passam ≥ 4.5:1 (ou justificativa documentada para texto grande) |
| `UI-11` | P2 | Substituir `MessageBox` por diálogo in-app temático, com `Owner`, foco inicial e `Esc` | `grep MessageBox` no Desktop vazio; diálogo navegável por teclado e testado (abrir/cancelar/confirmar) |
| `UI-12` | P2 | Corrigir `WindowChrome`: maximização vs taskbar, snap layouts e duplo-clique no título | Maximizar em 1 e 2 monitores não cobre a taskbar; hover no botão maximizar mostra snap layouts; duplo-clique alterna estado |
| `UI-13` | P2 | Auditar raios concêntricos (12/10/8/6) e remover valores avulsos | `grep CornerRadius` usa apenas tokens; auditoria visual dark/light registrada no PR |
| `UI-14` | P2 | Unificar estados vazio/erro/loading em um controle reutilizável (`StateView`) | Os 3 estados do Scanner/Inventário/Histórico usam o mesmo controle; testes de ViewModel cobrem visibilidade e textos |

### Frente D — Acessibilidade & Teclado (`A11Y`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `A11Y-01` | P0 | Adicionar `AutomationProperties.Name`/`HelpText` a botões de ícone, nav, inputs, combos e badges | Árvore UIA (Inspect.exe) mostra todo controle interativo com nome significativo; nenhum `Button` sem nome |
| `A11Y-02` | P0 | Garantir navegação por teclado: ordem de tab lógica, atalhos (`Ctrl+R` scan, `Esc` cancelar), anel de foco visível em todos os controles | Checklist executado **somente com teclado** (trocar tema, filtrar, selecionar dispositivo, iniciar scan, abrir diálogo); foco visível em cada parada de tab |
| `A11Y-03` | P1 | Anunciar mudanças de status (fim de scan, erro, progresso) via `AutomationPeer.RaiseNotificationEvent` | UIA recebe notificação ao concluir scan e ao falhar; teste manual com Narrator documentado |
| `A11Y-04` | P1 | Suporte a alto contraste (`SystemParameters.HighContrast`): tema alternativo legível | Em modo Alto Contraste o app permanece utilizável (texto/foco/badges legíveis); screenshot comparativo |

### Frente E — Segurança & Menor Privilégio (`SEC`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `SEC-01` | P0 | Migrar `app.manifest` de `requireAdministrator` para `asInvoker` e elevar **por operação** (helper relançado com args, resultado via exit code/arquivo temporário) | App abre sem UAC; `inventory`/`scan`/`history` funcionam não-elevado; `backup`/`update`/`install`/`rollback` disparam UAC **somente** ao executar e retornam o resultado ao processo pai; teste do parser de relançamento e README documentando |
| `SEC-02` | P0 | Hardening do downloader: apenas `https`, allowlist de hosts (redirecionamento incluso), `MaxBytes`, `Content-Length`, timeout e `Content-Type` esperado | Testes rejeitam `http://`, redirect cross-host, corpo acima do limite e content-type inesperado; download legítimo continua verde |
| `SEC-03` | P0 | Limites de extração: máximo de bytes/arquivos, razão de compressão e validação de caminho (zip-slip) | Teste com zip bomb e com entrada `../evil.inf` aborta com erro claro e sem escrever fora do diretório; pacote normal extrai |
| `SEC-04` | P0 | Fail-closed antes de instalar: nenhum caminho executa `InstallCommand`/`.inf` sem checksum **ou** Authenticode válido | Testes do orquestrador bloqueiam pacote sem checksum e assinatura inválida em **todos** os caminhos (download, `.inf` local, `InstallCommand`, WUA); histórico registra `Failed` com motivo |
| `SEC-05` | P1 | Isolar scraping: `HttpClient` dedicado com timeout/tamanho máximo, allowlist `catalog.update.microsoft.com` e limite de paginação | Testes de provedor com handler falso cobrem timeout, corpo grande e host inválido; cache continua funcionando |
| `SEC-06` | P1 | Instância única (Mutex nomeado) + lock de escrita SQLite; segunda instância foca a primeira | Abrir 2 instâncias: a segunda foca a existente e não abre; nenhum `SQLITE_BUSY` em execução paralela de teste |
| `SEC-07` | P1 | Auditoria append-only (`operations.log` JSONL) com `correlationId`, operação, resultado e versão | Toda operação de escrita gera linha no log; teste valida campos e ausência de secrets/caminhos sensíveis |
| `SEC-08` | P1 | Privacidade (LGPD): exportar e apagar histórico/backups/ignorados (`privacy export\|erase` + botões na UI) | Comando exporta JSON completo e `erase` limpa tabelas/arquivos com confirmação; testes em DB temporário; `Rule 4.7` referenciada |
| `SEC-09` | P2 | Publicar SHA-256 do executável e verificar assinatura do próprio binário no `doctor` | `doctor` reporta status Authenticode do exe e hash; release publica ambos; validação manual documentada |
| `SEC-10` | P2 | Documentar e reduzir superfície COM/WUA (isolamento de falhas, timeout, thread apartment) | Nota técnica em ADR; WUA roda isolado com timeout e erro tipado; teste de falha de COM não derruba o scan |

### Frente F — Arquitetura & Código Limpo (`ARCH`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `ARCH-01` | P0 | Extrair composition root único (`DriverManager.Composition`/`ServiceFactory`) consumido por CLI e Desktop | `Program.cs` e `MainWindow` não instanciam serviços de infra diretamente; teste resolve todos os serviços e verifica dependências |
| `ARCH-02` | P0 | Parser de argumentos único (`ArgParser` + `record` de opções por comando) e remover `switch` duplicados | 8 comandos usam o parser; testes cobrem opção desconhecida, valor ausente, `--help`, aliases; `grep` não acha loops de parsing duplicados |
| `ARCH-03` | P1 | Adicionar `Directory.Build.props` (LangVersion, Nullable, `TreatWarningsAsErrors`, `Version`, determinístico) e `Directory.Packages.props` (CPM) | Build Release com 0 warnings; versões NuGet centralizadas; `dotnet build` falha se warning novo aparecer |
| `ARCH-04` | P1 | `.editorconfig` + analyzers (`EnableNETAnalyzers`, `AnalysisLevel`) e correção dos achados | `dotnet format --verify-no-changes` e build sem warnings de analyzer; regras documentadas |
| `ARCH-05` | P1 | Versão única em `Directory.Build.props` consumida por CLI `--version`, badge da UI e `savano.app.json` | As 3 superfícies exibem a mesma versão; teste da CLI `--version` compara com `AppVersion` |
| `ARCH-06` | P1 | Injetar `Microsoft.Extensions.DependencyInjection` no Desktop (com `ARCH-01`) | `App.OnStartup` monta o container; nenhum serviço `new`-ado na janela; app funcional e testes verdes |
| `ARCH-07` | P1 | Tipos de resultado (`OperationResult<T>`/`ErrorCode`) substituindo strings de erro mágicas | Nenhuma comparação por substring de mensagem; códigos enumerados; UI mapeia código → mensagem (`UI-03`) |
| `ARCH-08` | P2 | Revisar `VersionRankingEngine`/`VersionComparer`: eliminar ramos duplicados e usar tabelas/mapas (`Rule 6.5`) | Testes existentes permanecem verdes; complexidade reduzida (sem `switch` extenso) e revisão no PR |
| `ARCH-09` | P2 | Eliminar `async void`: handlers retornam `Task`/usam comando com try-catch central | `grep "async void"` apenas no ponto permitido (handler de evento top-level com `SafeExecute`); teste simula exceção sem crash |
| `ARCH-10` | P2 | Limpeza de `WmiHardwareScanner` (indentação, extração de método) e XML docs nos tipos públicos do `Core` | Build com `GenerateDocumentationFile` sem warnings CS1591 nos tipos públicos; diff sem mudança de comportamento |
| `ARCH-11` | P2 | Padronizar nomenclatura/arquivos (1 tipo por arquivo, nomes de interface/implementação consistentes) | Auditoria lista arquivos com múltiplos tipos; correção mecânica com build/testes verdes |

### Frente G — Testes, CI & Qualidade (`TEST`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `TEST-01` | P0 | Criar `.github/workflows/ci.yml`: `restore`, `build -c Release`, `test`, `permissions: contents: read`, actions pinadas por SHA | Pipeline verde no PR; PR sem permissão de escrita; `Rule 3.6` citada; falha de teste barra merge |
| `TEST-02` | P0 | Testes de CLI: parsing de opções (todos os comandos), `--help`, opção desconhecida, exit codes | ≥ 25 casos cobrindo `inventory`, `scan`, `backup`, `update`, `install`, `rollback`, `history`, `ignore`; nenhuma chamada real a WUA/pnputil |
| `TEST-03` | P1 | Testes de segurança: downloader (SEC-02), extractor (SEC-03) e orquestrador fail-closed (SEC-04) | Testes cobrem os casos de rejeição e o caminho feliz; nomes descrevem o invariante de segurança |
| `TEST-04` | P1 | Testes de ViewModel (filtros, empty state, tooltips, contadores, comando de scan) sem dependência de WPF | Projeto de testes referencia apenas ViewModels/abstrações; 0 `Window` instanciada; cobertura dos filtros |
| `TEST-05` | P1 | Medir cobertura (`coverlet`) e publicar no CI com threshold no `Core` (≥ 70%) | CI publica relatório e falha abaixo do threshold; badge/artefato disponível |
| `TEST-06` | P2 | Fixtures versionadas reais do Update Catalog (5+ snapshots) e teste offline do parser | Parser testado contra fixtures em `tests/Fixtures/catalog/`; nenhum teste acessa a rede |
| `TEST-07` | P2 | Teste de contrato do `savano.app.json` e dos scripts (`build.ps1`/`start.ps1`/launcher) | Teste/script valida schema, arquivos referenciados e paths; falha se runtime declarado não existir |
| `TEST-08` | P2 | Teste de paridade de tokens/tema (`ThemeManager` + dicionários + style-guide) | Teste falha se um tema não tiver a mesma lista de `x:Key` do outro; integra com `UI-04` |

### Frente H — Observabilidade & Diagnóstico (`OBS`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `OBS-01` | P0 | `IAppLogger` estruturado (JSONL em `%LOCALAPPDATA%\DriverManager\logs`, rotação por dia/tamanho, nível configurável) | Operações de scan/install/backup geram linhas com timestamp, nível, operação, duração e resultado; rotação testada; nenhum secret logado |
| `OBS-02` | P1 | Comando `driver-manager doctor` **somente leitura**: versão, admin, PnP, DB (schema/integridade), fontes, rede, autostart | Executa sem escrever (verificado por diff de arquivos/DB); suporta `--json`; testes com fakes; doc no README |
| `OBS-03` | P1 | Handler global de exceções no Desktop (`DispatcherUnhandledException`, `AppDomain`, `TaskScheduler`) com log + diálogo amigável | Simular exceção não tratada: app não fecha silenciosamente, gera log e mostra mensagem sem stack trace |
| `OBS-04` | P2 | Exibir timings/falhas de provedor em uma tela "Diagnóstico" no Desktop | Tela lista provedor, tempo, status e último erro; dados vêm de `PERF-02`; screenshot/login documentado |

### Frente I — Produto & Paridade CLI ↔ Desktop (`PROD`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `PROD-01` | P0 | Paridade de fontes no Desktop: incluir `MicrosoftUpdateCatalogProvider` (toggle) e `--online` (WUA online) em Configurações | Toggle ligado consulta o Catalog e respeita cache/ignorados; teste do `ScanOptions` compartilhado; scan funcional offline também |
| `PROD-02` | P1 | Gestão de ignorados na UI: listar, adicionar, remover e desfazer | Operações refletem no próximo scan; paridade com `ignore list/add/remove`; testes de ViewModel + repositório |
| `PROD-03` | P1 | Ação contextual "Ignorar esta atualização" (menu/overflow, nunca botão redundante por linha) com toast de desfazer | Estilo documentado no style-guide; item ignorado some do scan; desfazer restaura; teste de ViewModel |
| `PROD-04` | P1 | Progresso por item com fases (backup → download → validação → instalação) e cancelamento | Orquestrador reporta progresso por fase; UI mostra etapa atual e permite cancelar; teste do orquestrador com progresso |
| `PROD-05` | P1 | Confirmação com plano (dry-run na UI) antes de "Atualizar Todos" | Modal lista itens, versões e se haverá backup/restore point; cancelar não instala nada; teste do ViewModel |
| `PROD-06` | P1 | Tray icon + minimizar para bandeja coerente com `supportsTrayLaunch`/`--minimized` | Fechar janela minimiza para bandeja (não encerra); duplo-clique restaura; menu com Sair encerra limpo; autostart abre minimizado |
| `PROD-07` | P1 | Exportar inventário e histórico (CSV e JSON) pela UI e CLI | Arquivos gerados são válidos e abrem corretamente; teste de serialização; caminho padrão em Documentos |
| `PROD-08` | P2 | Agendamento de verificação periódica via Task Scheduler (opt-in) | Criar/remover tarefa pelo app; documentado no README; teste da geração do comando agendado |
| `PROD-09` | P2 | Spike de modo offline (exportar inventário → baixar em outra máquina → importar) | Spike documentado com fluxo e limitações em `docs/`; decisão de seguir/descartar registrada |
| `PROD-10` | P2 | Spike de limpeza de dispositivos fantasma (Fase 3) | Análise de risco/segurança documentada; nenhum código destrutivo sem plano aprovado |
| `PROD-11` | P2 | Busca/filtro no histórico + detalhe da operação (notas, backup, tempo) | Filtrar por dispositivo/status funciona; detalhe mostra dados sem expor caminho interno cru |

### Frente J — Distribuição, Empacotamento & Launcher (`DIST`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `DIST-01` | P0 | Criar `scripts/install-desktop-shortcut.ps1` e `scripts/launch-driver-manager.ps1` referenciando `Assets/app.ico` (`Rule 5.7`) | Script cria atalho no Menu Iniciar/Desktop apontando para o exe Release e ícone correto; idempotente; execução documentada no README |
| `DIST-02` | P1 | Corrigir `savano.app.json`: runtime real, justificativa de ausência de `ports`/`healthUrl`, tray coerente | Schema válido; launcher padrão funciona; `TEST-07` verde; nenhuma flag declarada sem implementação |
| `DIST-03` | P1 | `dotnet publish` self-contained win-x64 single-file + ReadyToRun + versão/hash publicados | Exe roda em máquina sem .NET 9; tamanho e hash documentados; smoke test (inventory/scan) passa |
| `DIST-04` | P1 | Assinatura Authenticode do executável (certificado ou autossignado documentado) | `sigcheck`/`Get-AuthenticodeSignature` reporta `Valid`; processo de assinatura documentado e reproduzível |
| `DIST-05` | P2 | Empacotador (MSIX/Inno) com upgrade limpo e desinstalação que preserva dados do usuário | Instalar → atualizar → desinstalar testado; dados em `%LOCALAPPDATA%` preservados por padrão |
| `DIST-06` | P2 | `CHANGELOG.md` + notas de release geradas a partir de conventional commits | Release publica notas coerentes com o histórico; `CHANGELOG` atualizado no PR de release |

### Frente K — Documentação & Governança (`DOC`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `DOC-01` | P0 | Alinhar `docs/roadmap.md` com a realidade (Desktop existe; §2 sem `Desktop`/`Themes`/`ViewModels`; fases) | Diagrama e fases refletem os 4 projetos; nenhuma menção a GUI "futura"; revisão cruzada com `find src -name *.csproj` |
| `DOC-02` | P1 | README completo: features do Desktop (scan, temas, tray, autostart), arquitetura, diagnóstico, requisitos e onboarding em 5 comandos | Um dev consegue build/run/test seguindo só o README; cada comando foi executado; link para backlog/kanban/style-guide |
| `DOC-03` | P1 | `docs/style-guide.md`: licenças de fonte, tokens soft, tabela de contraste, diretriz de motion/splash e estados | Contém todos os tokens dos temas (validado por `UI-04`/`TEST-08`), licença OFL e regras de animação |
| `DOC-04` | P2 | ADRs curtos em `docs/adr/` (asInvoker + elevação por operação, WUA COM, SQLite/WAL, scraping Catalog) | 4 ADRs com contexto/decisão/consequências; links a partir do roadmap |
| `DOC-05` | P2 | Inventário de `docs/references/` com proveniência e licença (`Rule 8.6`) | Cada referência tem origem, licença e uso previsto/real; nada de asset sem procedência |

### Frente L — Persistência & Dados (`DATA`)

| ID | Prioridade | Cartão | Critério de verificação |
| --- | --- | --- | --- |
| `DATA-01` | P0 | Versionar schema com `PRAGMA user_version` + migrações incrementais idempotentes (backup `.db.bak` antes de migrar) | Teste cria banco v1 com seed, abre com app novo e migra para v2 preservando dados; migração repetida é no-op; `doctor` reporta versão do schema |
| `DATA-02` | P1 | Otimizar consultas: `IsIgnoredAsync` via `EXISTS`/`IN` parametrizado e `LIMIT` em `GetBackupsAsync` | Nenhuma consulta carrega tabela inteira para checar uma chave (teste com contador/plano); testes de repositório verdes; benchmark antes/depois |
| `DATA-03` | P1 | Retenção e limpeza configuráveis (cache expirado, backups antigos, downloads temporários) | Configuração de retenção (dias/máx. itens) aplicada e testada; limpeza não remove backup com rollback disponível; log do que foi removido |
| `DATA-04` | P2 | Export/import do estado (histórico, ignorados, backups) em JSON versionado | Round-trip export→import preserva registros (teste); arquivo com versão desconhecida é rejeitado com erro claro |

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
