# Roadmap & Arquitetura — driver-manager

## 1. Visão Geral e Decisões Arquiteturais

O **driver-manager** é um gerenciador pessoal de drivers nativo para Windows, focado em transparência, segurança e controle total pelo usuário — sem propagandas, bloatware ou bloqueio de recursos essenciais (como backup e runtimes de jogos).

### Decisões Validadas
- **Stack principal:** C# / .NET 9 (Windows x64).
- **Estratégia de entrega:**
  - **Fase 1 (MVP):** `DriverManager.Core` (Class Library) + `DriverManager.Cli` (CLI) + `DriverManager.Tests` (xUnit).
  - **Fase 2 (Futura):** Interface gráfica nativa (WPF ou WinUI 3) consumindo diretamente o `DriverManager.Core`.
  - **Fase 3 (Futura / Opcional):** Utilitários complementares (Offline Driver Updater, Clean Invalid Devices, diagnósticos guiados, Game Boost, automação/agendamento).
- **Política de segurança padrão:**
  - Comandos de leitura (`inventory`, `scan`, `history`, `ignore list`) executam sem privilégios de Administrador.
  - Comandos de escrita (`backup`, `install`, `update`, `rollback`) exigem elevação (Admin/UAC).
  - Criação automática de **Ponto de Restauração** e **Backup do driver atual** antes de qualquer instalação (desabilitável apenas por flag explícita `--no-restore-point`).
  - Validação obrigatória de assinatura **Authenticode** (`WinVerifyTrust`) por padrão.
  - Suporte a `--dry-run` em operações de escrita e modos de seleção `StabilityFirst` (padrão) vs `LatestFirst`.

---

## 2. Estrutura da Solução

```text
driver-manager/
├── docs/
│   ├── initial-prompt.md
│   ├── backlog-exploratorio.md
│   ├── kanban.md
│   ├── roadmap.md
│   ├── style-guide.md
│   ├── design-preview.html
│   └── references/fonts/      # Fontes do preview (OFL) — Rule 8.5
├── scripts/                   # build, start, launcher e atalhos (Rule 5.7)
├── src/
│   ├── DriverManager.Core/
│   │   ├── Hardware/          # Enumeração PnP e leitura de drivers instalados
│   │   ├── Catalog/           # Provedores plugáveis e ranking de versões
│   │   ├── Security/          # Validação Authenticode / checksum / privilégios
│   │   ├── Backup/            # Exportação via pnputil e Ponto de Restauração
│   │   ├── Installation/      # Download retomável, extração, staging e rollback
│   │   ├── Persistence/       # Repositório SQLite + migrações versionadas
│   │   ├── Observability/     # Logging estruturado (JSONL) e AppLog
│   │   ├── Elevation/         # Pedido/resultado de operação elevada (UAC)
│   │   ├── Settings/          # Preferências do desktop
│   │   ├── System/            # Runner de processos e autostart
│   │   └── Models/            # Entidades de domínio
│   ├── DriverManager.Cli/     # Interface de linha de comando
│   └── DriverManager.Desktop/ # App WPF nativo (temas, elevação por operação; migração para MVVM em andamento)
│       ├── Assets/            # Ícone e fontes auto-hospedadas (Geist)
│       ├── Elevation/         # Composição desktop e host elevado
│       ├── Themes/            # Tokens Dark/Light, controles e fontes
│       └── ViewModels/        # Modelos de apresentação
└── tests/
    └── DriverManager.Tests/   # xUnit: core, segurança, persistência, elevação
```

---

## 3. Módulos do Core e Interfaces Principais

| Interface | Responsabilidade | Tecnologias / APIs |
| --- | --- | --- |
| `IHardwareScanner` | Enumerar dispositivos PnP, Hardware IDs, Compatible IDs, classe, status e driver instalado | SetupAPI / CfgMgr32 / WMI (`Win32_PnPSignedDriver`, `Win32_PnPEntity`) |
| `IDriverCatalogProvider` | Consultar atualizações/pacotes disponíveis por Hardware ID ou runtime | WUA COM (`WUApiLib`), Microsoft Update Catalog (HTTP), Winget / fontes oficiais |
| `IVersionRankingEngine` | Comparar versões, classificar status (`Outdated`, `Missing`, `Faulty`, `GameRuntimes`) e ordenar candidatos | Políticas `StabilityFirst` (WHQL/estabilidade) vs `LatestFirst` |
| `ISignatureValidator` | Verificar integridade (SHA-256) e assinatura digital Authenticode de pacotes `.cab`/`.inf`/`.exe`/`.msi` | `WinVerifyTrust` (Win32 P/Invoke) |
| `IBackupService` | Exportar driver atual antes da troca e criar Ponto de Restauração do Windows | `pnputil /export-driver` + WMI `SystemRestore` |
| `IDriverInstaller` | Baixar pacotes (com retomada), extrair, fazer staging no Driver Store, instalar e executar rollback | `HttpClient` (Range), `pnputil /add-driver ... /install`, `pnputil /delete-driver` |
| `IStateRepository` | Persistir histórico de operações, atualizações ignoradas e cache do catálogo | SQLite (`Microsoft.Data.Sqlite`) |

---

## 4. Modelo de Dados

```text
Device
 ├── DeviceId (InstanceId)
 ├── HardwareIds (string[])
 ├── CompatibleIds (string[])
 ├── Name
 ├── Manufacturer
 ├── DeviceClass
 └── Status (Ok | MissingDriver | Faulty | Disconnected)

InstalledDriver
 ├── DeviceId
 ├── DriverVersion
 ├── DriverDate
 ├── ProviderName
 ├── InfName / InfPath
 └── IsSigned

DriverPackage
 ├── PackageId
 ├── ProviderSource (WUA | UpdateCatalog | GameRuntime)
 ├── Manufacturer
 ├── MatchingHardwareIds (string[])
 ├── SupportedOS / Architecture
 ├── Version
 ├── ReleaseDate
 ├── DownloadUrl
 ├── ChecksumSha256
 └── SignatureStatus (Valid | Invalid | Unsigned | Unknown)

DriverCandidate
 ├── Device
 ├── InstalledDriver?
 ├── AvailablePackage
 ├── Classification (Outdated | Missing | Faulty | GameRuntime)
 └── RankScore

UpdateHistoryEntry
 ├── Id
 ├── DeviceId
 ├── DeviceName
 ├── PreviousVersion
 ├── NewVersion
 ├── BackupPath
 ├── OperationDate
 ├── OperationStatus (Success | Failed | RolledBack | DryRun)
 └── RollbackAvailable

BackupRecord
 ├── Id
 ├── DeviceId
 ├── InfName
 ├── DriverVersion
 ├── BackupDirectory
 └── CreatedAt
```

---

## 5. Comandos CLI Previstos (Fase 1)

| Comando | Privilégio | Descrição |
| --- | --- | --- |
| `driver-manager inventory [--json] [--faulty-only]` | Padrão | Lista dispositivos PnP, Hardware IDs e drivers instalados |
| `driver-manager scan [--policy stability\|latest] [--include-games]` | Padrão | Consulta provedores, classifica pendências e exibe atualizações disponíveis |
| `driver-manager backup [--device <id>] [--all]` | Admin | Exporta drivers instalados e registra metadados de backup |
| `driver-manager update [--all \| --device <id>] [--dry-run] [--no-restore-point]` | Admin | Executa backup + ponto de restauração + download + validação + instalação |
| `driver-manager install <package-or-inf> [--dry-run]` | Admin | Instala pacote/INF local após validação Authenticode |
| `driver-manager rollback <history-id>` | Admin | Restaura versão anterior a partir do backup salvo |
| `driver-manager history [--limit <n>]` | Padrão | Exibe histórico de instalações e rollbacks |
| `driver-manager ignore <list\|add\|remove> [id]` | Padrão | Gerencia lista de atualizações/dispositivos ignorados |

---

## 6. Roteiro de Implementação — Fase 1 (MVP)

| Marco | Cartão | Escopo | Critério de Verificação |
| --- | --- | --- | --- |
| **M1** | `MVP-01` | Criar solução `.NET 9` (`DriverManager.Core`, `DriverManager.Cli`, `DriverManager.Tests`) e configurar build/testes | `dotnet build` e `dotnet test` executam sem erros |
| **M2** | `MVP-02` | Implementar `IHardwareScanner` e comando `inventory` (sem exigir Admin) | CLI lista dispositivos reais com Hardware IDs, versão e status; testes unitários do parser passam |
| **M3** | `MVP-03` | Implementar `IStateRepository` em SQLite (`UpdateHistory`, `IgnoredUpdates`, `BackupRecords`, `CatalogCache`) | Testes de persistência e migração inicial passam em banco temporário |
| **M4** | `MVP-04` | Implementar provedor **WUA** (`IDriverCatalogProvider`), motor de comparação/classificação e comando `scan` | `scan` detecta drivers reais ou simulados via mock; respeita lista de ignorados |
| **M5** | `MVP-05` | Implementar provedor **Microsoft Update Catalog** (consulta por Hardware ID) + ranking `StabilityFirst` vs `LatestFirst` | Testes de parsing/ranking com payloads simulados e consulta real controlada |
| **M6** | `MVP-06` | Implementar provedor **Game Runtimes** (Winget / fontes oficiais: DirectX, VC++ Redist, etc.) | `scan --include-games` lista runtimes ausentes ou desatualizados |
| **M7** | `MVP-07` | Implementar `IBackupService` (`pnputil /export-driver` + Ponto de Restauração WMI) e `ISignatureValidator` (`WinVerifyTrust`) | Testes de verificação de assinatura em binário assinado vs não assinado; comando `backup` exporta driver com sucesso em terminal Admin |
| **M8** | `MVP-08` | Implementar download retomável, `IDriverInstaller` (`pnputil`), `--dry-run`, `update`, `install`, `rollback` e `history` | `--dry-run` simula plano completo sem alterar o sistema; testes cobrem fluxo de instalação/rollback via mocks e histórico em SQLite |

---

## 7. Fases

- **Fase 1 — MVP (Core + CLI):** concluída (cartões `MVP-01` a `MVP-08`, `WEB-01`).
- **Fase 2 — Desktop nativo (implementado):** app WPF `DriverManager.Desktop` consumindo o Core, com Scanner, Inventário, Histórico/Rollback, tema Dark/Light, autostart e elevação **por operação** (UAC apenas na escrita).
- **Fase 3 — Utilitários Opcionais (backlog):**
  - *Offline Driver Updater* (exportar inventário de máquina sem rede → baixar pacotes em outra → importar e instalar).
  - *Clean Invalid Device Data* (remoção segura de dispositivos fantasma/desconectados).
  - Diagnósticos guiados (áudio, rede, vídeo, erros de dispositivo), *Game Boost* e automação em segundo plano.
- **Fase 4 — Distribuição:** publish self-contained, assinatura de código, instalador e integração com a Savano Store (`Rule 7.5`).
