# A11Y-03 — Anúncio de status via UI Automation Notification

## Implementação

- `MainViewModel` expõe `StatusAnnouncementRequested` com `StatusAnnouncement(Message, Kind, ActivityId)`.
- Eventos emitidos no fluxo de scan:
  - `Progress` (`scan.progress`) a cada marco de 25% (25/50/75%) — evita spam no leitor de tela;
  - `Completed` (`scan.completed`) ao concluir com `StatusText` final;
  - `Cancelled` (`scan.cancelled`) ao cancelar via `Esc`;
  - `Error` (`scan.failed`) ao falhar, com a mensagem segura do `UserErrorMapper`.
- `MainWindow` recebe o evento e chama `StatusAnnouncementRegion.Announce`.
- `StatusAnnouncementRegion` é um `FrameworkElement` não visual com
  `StatusAnnouncementAutomationPeer` (`FrameworkElementAutomationPeer`), que chama
  `AutomationPeer.RaiseNotificationEvent(kind, processing, message, activityId)`.
- Mapeamento UIA:
  - `Completed` → `AutomationNotificationKind.ActionCompleted` / `ImportantMostRecent`;
  - `Error` → `AutomationNotificationKind.ActionAborted` / `ImportantMostRecent`;
  - `Cancelled` → `AutomationNotificationKind.ActionAborted` / `MostRecent`;
  - `Progress` → `AutomationNotificationKind.Other` / `MostRecent`.

## Evidência automatizada

- `tests/DriverManager.Tests/Desktop/StatusAnnouncementTests.cs`
  - `RunScanAsync_WhenCompletes_RaisesCompletedAndProgressAnnouncements`
  - `RunScanAsync_WhenFails_RaisesErrorAnnouncement`
  - `MapNotification_MapsKindsToUiaNotificationContract`

## Teste manual com Narrator (checklist reproduzível)

Pré-requisito: sessão Windows 10/11 com Narrator habilitado (`Win + Ctrl + Enter`).

1. Inicie o app Desktop (`scripts/start.ps1` ou `dotnet run --project src/DriverManager.Desktop`).
2. Acione **Escanear Agora** (`Ctrl + R`).
3. Esperado durante o scan: Narrator anuncia os marcos de progresso (25%, 50%, 75%,
   com contagem de dispositivos quando disponível), sem repetir a cada 1%.
4. Esperado ao concluir: Narrator anuncia a mensagem de `StatusText`
   (`Verificação concluída: N item(ns) pendente(s).`).
5. Durante um scan, pressione `Esc`: esperado anúncio de cancelamento
   (`Verificação cancelada pelo usuário.`).
6. Para o caminho de falha, o teste automatizado cobre o evento `Error` e o
   mapeamento para `ActionAborted`; numa sessão com áudio, force uma falha de
   enumeração de hardware (por exemplo, serviço WMI indisponível) e confirme que
   Narrator lê a mensagem segura de erro do scan.

Observação: o anúncio só é enviado ao leitor de tela quando o UIA está ativo
(Narrator ou cliente UIA equivalente); sem leitor ativo o app continua exibindo o
`StatusText` no rodapé normalmente.
