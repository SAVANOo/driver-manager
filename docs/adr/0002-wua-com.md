# ADR 0002 — Windows Update Agent via COM

## Contexto
Drivers WHQL oficiais são distribuídos pelo Windows Update; consultar e instalar por API nativa evita scraping e mantém o fluxo oficial da Microsoft. A API WUA é COM (`Microsoft.Update.Session`) e concentra riscos: apartment/threading, travamentos do agente, ProgID ausente em edições reduzidas do Windows e exceções de interop (HRESULT) que não devem derrubar o scan nem a UI.

## Decisão
Usar `WUApiLib`/COM somente atrás de `IWuaSearcher`/`IWuaInstaller` (`ComWuaSearcher`/`ComWuaInstaller`) e executar toda chamada COM por meio de `WuaComRunner`:

- **Isolamento de thread apartment:** cada chamada roda em thread dedicada com `ApartmentState.STA`, sem ocupar o thread da UI nem o pool MTA do chamador.
- **Timeout:** `WuaComRunner.DefaultTimeout` (30s), configurável por `WuaCatalogProvider.ComTimeout` e `ComWuaInstaller(comTimeout)`.
- **Erro tipado:** falhas COM, ausência de ProgID e timeout viram `WuaComException` com `ErrorCode` (`WuaComUnavailable`, `WuaComFailure` ou `WuaComTimeout`).
- **Falha isolada:** `WuaCatalogProvider` captura `WuaComException`, registra `AppLog.Warn("wua.com", ...)` e devolve lista vazia; o `DriverScanCoordinator` continua e mantém os demais provedores. `ComWuaInstaller` converte a falha em `InstallExecutionResult` com o mesmo `ErrorCode`.
- **Superfície reduzida:** apenas `ComWuaSearcher` e `ComWuaInstaller` conhecem COM/`dynamic`/ProgIDs; o restante do Core, CLI e Desktop depende só das interfaces e de `ErrorCode`. Cancelamento do scan (`CancellationToken`) continua propagando como cancelamento, não como falha COM.

## Consequências
- Instalação de pacotes `wua:` usa downloader/instalador nativo do Windows.
- Dependência de COM/Windows-only; testes usam interfaces (`IWuaSearcher`, `IWuaInstaller`) com fakes e `WuaComRunnerTests` cobre thread STA, timeout e erro tipado.
- Falha de COM degrada apenas a fonte WUA (scan segue com Update Catalog/Winget e inventário); timeout não bloqueia a thread chamadora mesmo se o agente COM ficar preso.
- `WuaComTimeout` é apresentado na UI pelo mapeamento existente de `ErrorWuaFailed` (`OperationErrorPresenter`).
