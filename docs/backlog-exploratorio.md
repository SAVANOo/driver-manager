# Backlog Exploratório — driver-manager

## Objetivo
Construir um gerenciador pessoal de drivers nativo para Windows (`DriverManager.Core` + `DriverManager.Cli` na Fase 1), transparente e seguro, sem propagandas, bloatware ou restrições artificiais de recursos.

## Decisões Arquiteturais Fechadas
- **Linguagem / Runtime:** C# / .NET 9 (Windows x64).
- **Arquitetura de entrega:** `DriverManager.Core` (biblioteca de domínio/infraestrutura) + `DriverManager.Cli` (CLI) + `DriverManager.Tests` (xUnit). GUI nativa (WPF ou WinUI 3) prevista para a Fase 2 sobre o mesmo Core.
- **Catálogo híbrido e plugável (`IDriverCatalogProvider`):**
  1. Windows Update API (WUA COM) para drivers oficiais/WHQL.
  2. Microsoft Update Catalog para busca direta por Hardware ID.
  3. Provedor de Game Runtimes e GPUs (Winget / fontes oficiais: DirectX, VC++ Redist, OpenAL, PhysX, NVIDIA/AMD/Intel).
- **Política de segurança estrita:**
  - Comandos de leitura (`inventory`, `scan`, `history`, `ignore`) rodam sem privilégios de Administrador.
  - Comandos de escrita (`backup`, `install`, `update`, `rollback`) exigem elevação Admin/UAC.
  - Backup do driver atual + criação de Ponto de Restauração automáticos antes de instalar (desativável apenas com `--no-restore-point`).
  - Verificação de assinatura digital **Authenticode** obrigatória por padrão e suporte a `--dry-run`.
  - Ranking configurável entre `StabilityFirst` (padrão) e `LatestFirst`.

## Hipóteses Técnicas (para validar na Fase 1)
1. **Enumeração PnP sem Admin:** `SetupAPI` / `CfgMgr32` ou WMI (`Win32_PnPSignedDriver` / `Win32_PnPEntity`) conseguem coletar Hardware IDs, Compatible IDs, versão, data, `.inf` e status (`ConfigManagerErrorCode`) sem elevação UAC.
2. **Consulta WUA COM:** `WUApiLib` (`UpdateSearcher` com filtro `Type='Driver'`) funciona de forma confiável a partir de .NET 9 para listar drivers pendentes no Windows Update.
3. **Microsoft Update Catalog:** é possível consultar por Hardware ID via HTTP e extrair links `.cab` oficiais de forma resiliente, tratando eventuais mudanças de markup sem quebrar os demais provedores.
4. **Backup e Instalação via `pnputil`:** `pnputil /export-driver`, `pnputil /add-driver ... /install` e `pnputil /delete-driver` cobrem exportação, staging no Driver Store, instalação e rollback sem depender de instaladores proprietários de terceiros.
5. **Ponto de Restauração via WMI:** `SystemRestore.CreateRestorePoint` funciona em máquinas Windows 10/11 com Proteção do Sistema ativa, respeitando o comportamento padrão do Windows de throttling/cooldown (24h) quando aplicável.

## Restrições & Riscos
- **Capabilities ativas:** `core`, `cli`.
- **Privilégios UAC:** operações de escrita falharão se invocadas sem elevação; a CLI deve detectar e orientar claramente o usuário.
- **Regressão de drivers:** versão mais recente nem sempre é mais estável; mitigado por `StabilityFirst`, lista de ignorados, backup prévio e rollback.
- **Fragilidade de scraping (Update Catalog):** o Microsoft Update Catalog não possui API JSON oficial documentada; o provedor deve ser isolado e tolerante a falhas.
- **Políticas de assinatura:** pacotes de terceiros ou utilitários de jogos podem usar instaladores `.exe`/`.msi` assinados em vez de `.inf`/`.cat`; o validador Authenticode precisa cobrir ambos.

## Metas de Performance & Desktop (Pós-Design System)
- **Enumeração PnP de baixa latência:** substituir/acelerar a consulta WMI (~7s) por P/Invoke nativo (`SetupAPI` / `CfgMgr32`) ou paralelismo + cache em memória (`< 300ms`).
- **Downloads e cache otimizados:** downloads paralelos/retomáveis com buffer otimizado e cache local em SQLite com invalidação inteligente.
- **Inicialização rápida e Autostart:** cold start enxuto no app desktop WPF, opção de iniciar automaticamente com o Windows (minimizado/bandeja) e execução assíncrona da verificação inicial em segundo plano.
