# Spike — Modo Offline (`PROD-09`)

## Objetivo

Validar se é viável oferecer o fluxo "atualizar drivers sem internet no PC de
destino":

1. **PC A (sem internet):** exportar o inventário de dispositivos e drivers instalados.
2. **PC B (com internet):** resolver pacotes compatíveis e baixá-los para um pacote
   transferível.
3. **PC A (sem internet):** importar o pacote e instalar os drivers necessários.

Este cartão é apenas um spike (Fase 3): documenta o desenho, o que já existe no
repositório, as limitações e a decisão. Nenhum código de produto foi alterado.

## O que o código atual já oferece

| Peça existente | Reuso no modo offline | Lacuna |
| --- | --- | --- |
| `ExportService.ExportInventoryAsync(..., ExportFormat.Json)` | Exporta `DeviceInventoryItem[]` com `Device` (DeviceId, HardwareIds, CompatibleIds, classe, status) e `InstalledDriver` | JSON é uma lista crua, sem envelope/versão de schema; não há comando de importação |
| `PrivacyService.ExportAsync` (`privacy export`) | Exporta histórico, ignorados e backups em JSON versionado (`SchemaVersion = 1`) | Também não tem importação; não inclui inventário de hardware |
| `MicrosoftUpdateCatalogProvider` + `UpdateCatalogHtmlParser` | Recebe `IReadOnlyList<DeviceInventoryItem>` e busca pacotes por Hardware ID sem depender do SO local | Consome inventário em memória; não lê inventário de arquivo; depende de rede no PC B |
| `VersionRankingEngine` | Ranking determinístico (`StabilityFirst`/`LatestFirst`) e classificação de compatibilidade | Precisa ser reaplicado no PC B sobre o inventário importado |
| `ResumableHttpDownloader` + `DownloadPolicy` | Download HTTPS retomável, com allowlist/limites e validação de redirect | Não gera bundle com manifesto de integridade |
| `SignatureValidator` (Authenticode) + `ExtractionPolicy` | Validação de assinatura e extração anti zip-slip/zip-bomb | Precisa rodar no PC B para o download e novamente no PC A antes de instalar |
| `PnpUtilDriverInstaller` + `DriverUpdateOrchestrator` | Backup obrigatório, ponto de restauração, instalação via `pnputil /add-driver`, histórico e rollback | Só instala pacote local via `install <caminho>`; não há comando `offline import` que leia um bundle e mapeie dispositivo → pacote |

O provedor WUA COM (`WuaCatalogProvider`) e o Winget (`WingetGameRuntimeProvider`) são
específicos da máquina/rede e **não** entram no fluxo offline do MVP.

## Fluxo proposto (MVP CLI, faseado)

### 1. PC A — exportar inventário (offline)

- Novo comando sugerido: `driver-manager offline export --out <arquivo.json>`.
- Reutiliza `IHardwareScanner` e grava um **envelope JSON versionado** (ex.:
  `SchemaVersion: 1`, `ExportedAt`, `AppVersion`, `Inventory`), em vez do array cru atual.
- Campos necessários para resolução: `DeviceId`, `HardwareIds`, `CompatibleIds`,
  `Name`, `Manufacturer`, `DeviceClass`, `Status` e `InstalledDriver`.
- Não requer Administrador e não acessa a rede.
- O arquivo deve ser tratado como dado pessoal (contém IDs de hardware/serial):
  transferência manual pelo usuário (USB), sem upload/telemetria.

### 2. PC B — resolver e baixar pacotes (online)

- Novo comando sugerido:
  `driver-manager offline resolve --in <arquivo.json> --out <pacote.zip>`.
- Lê o inventário do arquivo, valida `SchemaVersion` (fail-closed em versão
  desconhecida e em JSON malformado), e executa apenas o provedor Microsoft Update
  Catalog sobre o inventário importado.
- Aplica `VersionRankingEngine` e seleciona candidatos compatíveis (drivers com
  `DownloadUrl`; descarta Winget/games).
- Baixa os pacotes com `ResumableHttpDownloader`/`DownloadPolicy`, valida
  Authenticode/WHQL e grava um bundle com:
  - `manifest.json` (schema versionado, inventário de origem, pacote → dispositivos
    alvo, URL de origem, versão, SHA-256 do arquivo baixado, tamanho e status de
    assinatura);
  - arquivos de driver (preferencialmente `.cab`, `.zip` ou `.inf`) em diretório
    isolado.
- **Não instala nada** no PC B e não precisa de Administrador para baixar.

### 3. PC A — importar e instalar (offline)

- Novo comando sugerido:
  `driver-manager offline import <pacote.zip> [--dry-run] [--no-restore-point]`.
- Valida `manifest.json` (versão, tamanho máximo, caminhos relativos sem traversal,
  SHA-256 de cada arquivo) e revalida Authenticode localmente — fail-closed em
  qualquer divergência.
- Confere se o inventário atual da máquina ainda casa com o bundle por
  `HardwareIds`/`CompatibleIds` (não apenas `DeviceId`, que pode mudar após
  reinstalação do Windows).
- `--dry-run` lista pacote → dispositivo, backup necessário e espaço em disco.
- Com Administrador, reutiliza o pipeline do `DriverUpdateOrchestrator`: backup do
  driver atual, ponto de restauração (opcional via flag), instalação via
  `pnputil /add-driver /install`, registro no histórico SQLite e rollback.
- O bundle pode ser rejeitado integralmente se qualquer hash/assinatura falhar.

## Limitações e riscos

- **Cobertura de catálogo:** o Microsoft Update Catalog não contém todos os drivers
  (OEM, GPUs, periféricos, firmware). O modo offline só resolve o que o Catalog
  publica; WUA e Winget ficam de fora.
- **Catálogo é online e externo:** disponibilidade, rate limit, mudanças de HTML e
  termos de uso do Catalog podem quebrar ou restringir o download. Os links podem
  expirar; o bundle precisa guardar os arquivos, não só URLs.
- **Licenciamento/redistribuição:** pacotes de fabricantes são baixados para uso na
  própria máquina; o bundle não deve ser redistribuído como catálogo público.
- **Tipos de pacote:** instaladores `.exe`/`.msi` com UI ou lógica própria não são
  seguros para execução silenciosa offline. O MVP deve aceitar apenas pacotes
  instaláveis por `pnputil` (`.cab`/`.zip`/`.inf`); o restante fica como limitação
  explícita.
- **Compatibilidade de hardware/SO:** o inventário é um snapshot. O bundle pode não
  servir após troca de hardware, reinstalação ou mudança de versão/arquitetura do
  Windows; a conferência por Hardware IDs reduz falsos positivos, mas não garante
  compatibilidade.
- **Drivers de boot/rede/armazenamento:** instalar driver de rede, disco ou
  controladora sem conectividade local pode deixar a máquina sem recuperação online;
  o MVP exige ponto de restauração por padrão e recomenda exclusão desses casos em
  versões futuras.
- **Integridade e segurança:** bundle é entrada não confiável — validação de schema,
  limite de tamanho, anti zip-slip/zip-bomb, hash SHA-256, Authenticode e rejeição
  total em falha. O download continua sujeito ao `DownloadPolicy`.
- **Privacidade (LGPD):** inventário e manifesto carregam IDs de dispositivo; devem
  ficar locais, sem telemetria, e o comando de exportação deve avisar o usuário.
- **Experiência multi-máquina:** o PC B não conhece o estado do PC A (histórico,
  ignorados, backups); o bundle não transporta o banco de estado. Importar histórico
  é escopo do `DATA-04`, não deste fluxo.
- **Tamanho e armazenamento:** múltiplos drivers podem gerar bundles grandes; é
  necessário orçamento de disco e opção de resolver apenas dispositivos com
  pendência.

## Decisão

**Seguir** com o modo offline em escopo reduzido e faseado (CLI primeiro, sem UI):
`offline export` (inventário versionado) → `offline resolve` (somente Microsoft
Update Catalog + bundle com manifesto/SHA-256/assinatura) → `offline import`
(`--dry-run` antes de instalar, reusando backup/restauração/`pnputil`/histórico).

Ficam **descartados** para o MVP: WUA/Winget offline, instalação de `.exe`/`.msi`,
transferência automática pela rede, sincronização de banco de estado e UI dedicada.
A decisão de implementar cada fase deve virar cartão próprio no Kanban com testes de
round-trip do bundle, rejeição de schema/hash/assinatura inválidos e `--dry-run`.
