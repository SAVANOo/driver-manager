# Auditoria de nomenclatura e arquivos (ARCH-11)

**Regra:** um tipo de nível superior por arquivo, arquivo nomeado com o nome exato do tipo
(genérico `OperationResult<T>` em `OperationResult.Generic.cs`) e interfaces prefixadas com `I`
com implementações nomeadas de forma descritiva e consistente com o contrato.

## Arquivos com múltiplos tipos (antes)

Levantamento feito em `src/` e `tests/` (`*.cs`, excluindo `bin/` e `obj/`):

| Arquivo original | Tipos de nível superior |
| --- | --- |
| `src/DriverManager.Cli/ArgParser.cs` | `ParsedArgs`, `ArgParser` |
| `src/DriverManager.Core/Backup/IBackupService.cs` | `BackupExecutionResult`, `IBackupService` |
| `src/DriverManager.Core/Backup/IRestorePointService.cs` | `RestorePointOutcome`, `RestorePointResult`, `IRestorePointService` |
| `src/DriverManager.Core/Catalog/DriverScanCoordinator.cs` | `ScanProgress`, `ScanCoordinatorResult`, `DriverScanCoordinator` |
| `src/DriverManager.Core/Catalog/GameRuntimeCatalog.cs` | `KnownGameRuntime`, `GameRuntimeCatalog` |
| `src/DriverManager.Core/Catalog/IWuaSearcher.cs` | `RawWuaDriverUpdate`, `IWuaSearcher` |
| `src/DriverManager.Core/Catalog/ScanProviderFactory.cs` | `ScanSourceOptions`, `ScanProviderFactory` |
| `src/DriverManager.Core/Catalog/ScanTimings.cs` | `ProviderScanTiming`, `ScanTimings`, `ScanTimingsCollector` |
| `src/DriverManager.Core/Catalog/UpdateCatalogHtmlParser.cs` | `CatalogSearchRow`, `UpdateCatalogHtmlParser` |
| `src/DriverManager.Core/Diagnostics/DoctorModels.cs` | `DoctorStatus`, `DoctorCheckResult`, `DoctorDatabaseResult`, `DoctorBinaryResult`, `DoctorReport` |
| `src/DriverManager.Core/Diagnostics/IDoctorProbes.cs` | `IDoctorDatabaseProbe`, `IDoctorFontProbe`, `IDoctorNetworkProbe`, `IDoctorBinaryProbe` |
| `src/DriverManager.Core/Diagnostics/SystemDoctorProbes.cs` | `SystemFontDoctorProbe`, `HttpNetworkDoctorProbe` |
| `src/DriverManager.Core/Elevation/ElevatedOperationRunner.cs` | `IElevatedProcessLauncher`, `ShellElevatedProcessLauncher`, `ElevatedOperationRunner` |
| `src/DriverManager.Core/Elevation/ElevationModels.cs` | `ElevatedOperationKind`, `ElevatedOperationRequest`, `ElevationResult`, `ElevationJson`, `ElevationArguments`, `IElevatedOperationExecutor` |
| `src/DriverManager.Core/Export/IExportService.cs` | `ExportDataType`, `ExportFormat`, `IExportService` |
| `src/DriverManager.Core/Hardware/IPnpDataSource.cs` | `RawPnpEntity`, `RawSignedDriver`, `IPnpDataSource` |
| `src/DriverManager.Core/Hardware/IPnpSnapshotDataSource.cs` | `PnpDataSourceSnapshot`, `IPnpSnapshotDataSource` |
| `src/DriverManager.Core/Installation/DriverUpdateOrchestrator.cs` | `OrchestrationResult`, `DriverUpdateOrchestrator` |
| `src/DriverManager.Core/Installation/IDriverInstaller.cs` | `InstallExecutionResult`, `IDriverInstaller` |
| `src/DriverManager.Core/Installation/InstallProgress.cs` | `InstallPhase`, `InstallProgress` |
| `src/DriverManager.Core/Presentation/IStringProvider.cs` | `IStringProvider`, `KeyStringProvider` |
| `src/DriverManager.Core/Presentation/PresentationModels.cs` | `ScanCandidateRow`, `InventoryRow`, `IgnoredUpdateRow`, `HistoryRow` |
| `src/DriverManager.Core/Presentation/ScanFilterState.cs` | `ScanFilterKind`, `ScanEmptyState`, `ScanFilterState` |
| `src/DriverManager.Core/Presentation/StateViewState.cs` | `StateViewKind`, `StateViewState` |
| `src/DriverManager.Core/Results/OperationResult.cs` | `OperationResult<T>`, `OperationResult`, `OperationException` |
| `src/DriverManager.Core/System/IProcessRunner.cs` | `ProcessExecutionResult`, `IProcessRunner` |
| `src/DriverManager.Desktop/Accessibility/StatusAnnouncement.cs` | `StatusAnnouncementKind`, `StatusAnnouncement` |
| `src/DriverManager.Desktop/Accessibility/StatusAnnouncementRegion.cs` | `StatusAnnouncementRegion`, `StatusAnnouncementAutomationPeer` |
| `src/DriverManager.Desktop/Infrastructure/WindowChromeInterop.cs` | `ScreenRect`, `MaximizePlacement`, `WindowChromeInterop` |
| `src/DriverManager.Desktop/ViewModels/MainViewModel.cs` | `InventoryDetail`, `MainViewModel` |
| `tests/DriverManager.Tests/Desktop/MessageDialogTests.cs` | `MessageDialogTests`, `DialogStaHost` |

## Correção mecânica

- Cada tipo de nível superior foi movido para `<NomeDoTipo>.cs` no mesmo diretório/namespace,
  mantendo `using`, documentação XML e assinatura originais.
- Arquivos "guarda-chuva" (`DoctorModels.cs`, `IDoctorProbes.cs`, `SystemDoctorProbes.cs`,
  `ElevationModels.cs`, `PresentationModels.cs`) foram removidos após a extração.
- O arquivo original permaneceu apenas quando seu nome já correspondia ao tipo principal
  (`IBackupService.cs`, `ScanTimings.cs`, `ArgParser.cs`, etc.).
- `OperationResult<T>` e `OperationResult` convivem em `OperationResult.Generic.cs` e
  `OperationResult.cs`, respectivamente.
- Tipos aninhados privados/internos de implementação (ex.: `NativePoint` dentro de
  `WindowChromeInterop`, fakes dentro das classes de teste) continuam junto ao tipo dono,
  pois não fazem parte da superfície de tipos de nível superior.

## Consistência de interfaces/implementações

- Todas as interfaces de nível superior usam prefixo `I` (`IBackupService`, `IDoctorFontProbe`,
  `IPnpDataSource`, `IStringProvider`, etc.).
- Implementações usam nomes descritivos alinhados ao contrato (`PnpUtilBackupService : IBackupService`,
  `SystemFontDoctorProbe : IDoctorFontProbe`, `KeyStringProvider : IStringProvider`, etc.).
- Nenhum arquivo ficou com mais de um tipo de nível superior no levantamento final
  (`multi_type_files=0` em `src/` e `tests/`, excluindo `bin/`/`obj/`).

## Verificação

```text
dotnet build DriverManager.sln -c Release --nologo
Compilação com êxito. 0 Aviso(s) 0 Erro(s)

dotnet test DriverManager.sln -c Release --no-build --nologo
Aprovado! – Com falha: 0, Aprovado: 404, Ignorado: 0, Total: 404
```
