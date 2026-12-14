# Diagnóstico de Provedores no Desktop (`OBS-04`)

## Objetivo

Expor na interface WPF os timings e as falhas por provedor coletados pelo scan
(`PERF-02`), sem duplicar lógica de coleta: a tela apenas apresenta os dados de
`ScanTimings` / `ProviderScanTiming`.

## Dados e contrato

- `ProviderScanTiming` agora carrega `LastError` (mensagem sanitizada da falha, sem
  stack trace; `null` quando o provedor concluiu com sucesso).
- `ScanTimingsCollector.RecordProvider` aceita `lastError` opcional e preserva o
  último resultado por provedor.
- `DriverScanCoordinator` registra `Succeeded = false` e o erro formatado
  (`TipoDaExcecao: mensagem`, quebras de linha normalizadas e limite de 240 caracteres).
- `ProviderDiagnosticRow.FromTimings(timings)` monta as linhas da tela com:
  - **Provedor** (`ProviderLabel` + chave técnica `wua`/`catalog`/`winget`);
  - **Tempo** (`N ms` ou `n/a` quando não executado);
  - **Status** (`OK`, `Falha` ou `Não executado`);
  - **Último erro** (mensagem da falha ou `-`).
- `MainViewModel.DiagnosticsRows` e `DiagnosticsSummary` são atualizados ao final de
  cada scan (`Reporter` → `ApplyDiagnosticTimings`).

## Navegação e acessibilidade

- Novo item na barra lateral: **Diagnóstico** (`NavDiagnostics`), com
  `AutomationProperties.Name="Navegação: Diagnóstico"` e `HelpText`.
- A tela `ViewDiagnostics` lista as linhas em uma tabela acessível (`ItemsControl`
  com bindings para provedor, tempo, status e último erro), usando apenas tokens de
  tipografia/raio e cores do tema Dark/Light/alto contraste.

## Evidência visual e reprodução

- Artefato local da captura: `.goal/evidence/obs04/diagnostics.png` (janela real
  `1160x740`, tema Dark, tela Diagnóstico após scan com WUA e Winget concluídos e
  Catalog não executado).
- Script reproduzível da captura: `.goal/evidence/obs04/capture-diagnostics.ps1`
  (inicia o `DriverManager.exe` de Release, aguarda o scan e seleciona a navegação
  "Diagnóstico" via UI Automation).
- Não há login no aplicativo desktop: a captura é de uma sessão local sem elevação
  (`Modo Leitura (Sem Admin)` visível no badge).
- Correção necessária de runtime encontrada ao abrir o app: os tokens de tipografia
  e raio em `Themes/Controls.xaml` foram movidos para antes do estilo `StateView`,
  que os referencia via `StaticResource` (evita `XamlParseException` na inicialização).

## Testes

- `tests/DriverManager.Tests/Desktop/ProviderDiagnosticTests.cs` (4 testes):
  provedores não executados, mapeamento de tempo/status/último erro, exposição via
  `MainViewModel` e bindings/navegação no XAML.
- `ScanTimingsCollectorTests` valida `LastError`; `DriverScanCoordinatorTests` valida
  que uma falha de provedor registra `Succeeded = false` e a mensagem do erro.

Comandos:

```powershell
dotnet build DriverManager.sln -c Release
dotnet test DriverManager.sln -c Release --no-build
```
