# Distribuição — build self-contained (win-x64)

Este repositório publica o **Desktop (WPF)** e a **CLI** como executáveis únicos,
self-contained, ReadyToRun e comprimidos. A máquina de destino **não precisa do
runtime .NET 9 instalado** (o runtime e as bibliotecas nativas, incluindo SQLite,
viajam embutidos no `.exe` e são extraídos automaticamente para o diretório
temporário do usuário).

## Como gerar

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

O script:

1. Executa `dotnet publish` de `DriverManager.Desktop` e `DriverManager.Cli` com
   `-c Release -r win-x64 --self-contained true`
   `-p:PublishSingleFile=true -p:PublishReadyToRun=true`
   `-p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`.
2. Remove `.pdb`/símbolos e gera `dist/win-x64/SHA256SUMS.txt`,
   `dist/win-x64/release-info.json` (versão, tamanho em bytes/MB e SHA-256,
   com `releaseNotes: "release-notes.md"`) e `dist/win-x64/release-notes.md`
   a partir dos conventional commits desde a última tag.
3. Assina os dois executáveis com Authenticode (SHA-256) e falha se a assinatura
   não verificar como `Valid`; o status e o signatário entram no `release-info.json`.
4. Roda o smoke test nos binários publicados: `DriverManager.Cli.exe --version`,
   `inventory --json --limit 5` e `scan --json`.

Opções: `-SkipSmoke` pula o smoke test; `-SkipSign` pula a assinatura;
`-CertificateThumbprint`, `-PfxPath` e `-TimestampServer` controlam o certificado;
`-Runtime` e `-Configuration` permitem outros alvos (o padrão documentado é
`win-x64`/`Release`).

> `dist/` é ignorado pelo Git (Rule 3.4); os artefatos são reproduzíveis pelo
> script. O build é determinístico (`Deterministic=true`): duas execuções locais
> com a mesma versão geraram os mesmos hashes.

## Changelog e notas de release (DIST-06)

`CHANGELOG.md` segue o formato Keep a Changelog e é atualizado **no PR de
release** a partir dos conventional commits (`feat:`, `fix:`, `perf:`,
`refactor:`, `docs:`, `test:`, `ci:`, `build:`, `chore:`; `!` ou
`BREAKING CHANGE:` destaca mudanças incompatíveis). O script ignora commits de
merge e a sincronização `chore(playbook)`.

```powershell
# Notas da próxima versão (intervalo padrão: última tag..HEAD)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release-notes.ps1 `
  -Version 0.6.0 -OutputPath dist\win-x64\release-notes.md

# Atualizar o CHANGELOG.md no PR de release (idempotente por versão)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release-notes.ps1 `
  -Version 0.6.0 -From v0.5.0 -ChangelogPath CHANGELOG.md

# Publicar a release com as mesmas notas
git tag v0.6.0
gh release create v0.6.0 dist\win-x64\release-notes.md --notes-file dist\win-x64\release-notes.md
```

`scripts/publish.ps1` gera automaticamente `dist/win-x64/release-notes.md` e
registra o arquivo em `release-info.json`; o PR de release inclui o diff de
`CHANGELOG.md` gerado pelo script antes da tag.

## Versão 1.1.0 — release pública (win-x64)

Release `v1.1.0` (2026-12-14), primeira publicação consolidada após os 92 cartões
do Kanban. Artefatos anexados à GitHub Release e registrados na Savano Store:

| Artefato | Versão | Tamanho | SHA-256 |
| --- | --- | --- | --- |
| `dist/win-x64/Desktop/DriverManager.exe` | `1.1.0` | 78,45 MB (82.257.928 bytes) | `6610edadc3c540bb12a012dee747a37508f36d2c0753e700c1faa7042794cfa9` |
| `dist/win-x64/Cli/DriverManager.Cli.exe` | `1.1.0` | 39,38 MB (41.298.056 bytes) | `6fb4895a92fe656bb88a7aa23f5b7cf8954439b3c84b73b694d2bdcb9c6a0db5` |
| `dist/installer/DriverManager-Setup-1.1.0.exe` | `1.1.0` | 105,99 MB (111.140.562 bytes) | `284daaa6e9a9f5911ff558aec4d0db3646b35d842318094b561a8d56c25b8647` |
| `dist/release/driver-manager-v1.1.0-win-x64.zip` (portátil) | `1.1.0` | 106,90 MB (112.095.888 bytes) | `295d20eb47c539c314f092fa2793a2126f0bc387d21e704306cd3668014f17c8` |

- Os dois `.exe` são **self-contained single-file** (win-x64, ReadyToRun), assinados
  com Authenticode (`Valid`, `CN=Driver Manager Self-Signed`) — `release-info.json`
  e `SHA256SUMS.txt` em `dist/win-x64`.
- O **zip portátil** contém `DriverManager.exe` e `DriverManager.Cli.exe` na raiz
  (mais `README.md`/`CHANGELOG.md`) e é o artefato consumido pela Savano Store
  (`format: "zip"`, `executable: "DriverManager.exe"`), que não instala
  instaladores NSIS/Inno. O `.sha256` acompanha o zip.
- Pacote da store: `com.savano.drivermanager` v`1.1.0` em
  `SAVANOo/savano-store/catalog/catalog.json` (url do asset `v1.1.0`, sha256 e
  sizeBytes conferidos pelo `scripts/publish-release.mjs --desktop-manifest`).

Smoke test (execução local, 2026-12):
`driver-manager 1.1.0` · `inventory --json --limit 5: OK (5 item(ns))` ·
`scan --json: OK (42 candidato(s))`.

## Versão 0.5.0 — artefatos publicados (win-x64)

| Artefato | Versão | Tamanho | SHA-256 |
| --- | --- | --- | --- |
| `dist/win-x64/Desktop/DriverManager.exe` | `0.5.0` | 78,28 MB (82.081.544 bytes) | `1242cb06b9b067210d6ffefecb2137d5ede297c3ef5c607a1032687032882853` |
| `dist/win-x64/Cli/DriverManager.Cli.exe` | `0.5.0` | 39,22 MB (41.124.464 bytes) | `318522ebb3c55c9ff955299c5a106776699e1e81a22dc05b1f5790d7e8895c18` |

Conferência de integridade:

```powershell
Get-FileHash -Algorithm SHA256 dist\win-x64\Desktop\DriverManager.exe
Get-FileHash -Algorithm SHA256 dist\win-x64\Cli\DriverManager.Cli.exe
```

## Smoke test (execução local em 2026-12)

```text
PS> powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
driver-manager 0.5.0
inventory --json --limit 5: OK (5 item(ns))
scan --json: OK (0 candidato(s))
Publicacao concluida em: ...\dist\win-x64
```

Os binários foram executados diretamente de `dist/win-x64` (sem `dotnet` no
processo): `--version` reportou `driver-manager 0.5.0`, `inventory --json`
retornou dispositivos PnP e `scan --json` retornou JSON válido com exit code 0.

## Assinatura Authenticode

`scripts/publish.ps1` chama `scripts/sign-artifacts.ps1` para assinar
`Desktop/DriverManager.exe` e `Cli/DriverManager.Cli.exe` com SHA-256 e exigir
`Get-AuthenticodeSignature` com status `Valid`. O processo é reproduzível em
qualquer máquina Windows sem privilégio de administrador.

### Certificado autoassinado de desenvolvimento (padrão, sem segredos)

Na primeira vez em cada máquina, crie e confie no certificado de code signing
de desenvolvimento (`CN=Driver Manager Self-Signed`, válido por 3 anos):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/sign-artifacts.ps1 -TrustSelfSigned
```

O Windows exibe um único aviso de segurança ("Aviso de Segurança") para instalar
o certificado raiz em `Cert:\CurrentUser\Root`; confirme em **Sim**. Depois:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
Get-AuthenticodeSignature dist\win-x64\Desktop\DriverManager.exe
Get-AuthenticodeSignature dist\win-x64\Cli\DriverManager.Cli.exe
```

Ambos devem reportar `Status : Valid` e `SignerCertificate.Subject :
CN=Driver Manager Self-Signed`. O certificado público pode ser exportado com
`Export-Certificate` para confiar em outra máquina de teste; ele é apenas para
desenvolvimento/testes internos, não para distribuição pública.

### Certificado de produção (PFX ou repositório de certificados)

Para usar um certificado de uma autoridade pública (ou interno da organização):

```powershell
# opção A: certificado já instalado em Cert:\CurrentUser\My
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 `
  -CertificateThumbprint <SHA1>

# opção B: PFX fora do repositório, senha via variável de ambiente
$env:DRIVER_MANAGER_SIGN_PFX_PASSWORD = '<senha>'
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 `
  -PfxPath C:\caminho\fora-do-repo\code-signing.pfx

# opção C: PFX/thumbprint + carimbo de tempo RFC 3161 (recomendado em release)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 `
  -PfxPath C:\caminho\fora-do-repo\code-signing.pfx `
  -TimestampServer http://timestamp.digicert.com
```

Nunca commite PFX, senha ou chave privada (`Rule 4.1`). Em CI sem certificado
configurado, use `-SkipSign` ou rode apenas `dotnet build`/`dotnet test`.

### Publicação de hash e assinatura no release

`scripts/publish.ps1` grava os dois dados no diretório de saída a cada release:

- `dist/win-x64/SHA256SUMS.txt` — uma linha `<sha256>  <caminho-relativo>` por
  executável (`Desktop/DriverManager.exe`, `Cli/DriverManager.Cli.exe`).
- `dist/win-x64/release-info.json` — para cada artefato: `sha256`, `bytes`,
  `version`, `signatureStatus` (`Valid`, `NotSigned`, ...), `signerSubject` e
  `signerThumbprint`, além de `version`/`runtime` no topo.

### Verificação

```powershell
Get-AuthenticodeSignature dist\win-x64\Desktop\DriverManager.exe | Format-List Status,StatusMessage,SignerCertificate
Get-AuthenticodeSignature dist\win-x64\Cli\DriverManager.Cli.exe | Format-List Status,StatusMessage,SignerCertificate
# ou, se disponível:
sigcheck.exe -accepteula -nobanner -q -h dist\win-x64\Desktop\DriverManager.exe
```

### Validação manual documentada (`doctor`)

O próprio executável publicado reporta o SHA-256 e o status Authenticode do
binário em execução (`doctor` é somente leitura):

```powershell
dist\win-x64\Cli\DriverManager.Cli.exe doctor
dist\win-x64\Cli\DriverManager.Cli.exe doctor --json
```

Saída humana esperada (exemplo de build assinado com certificado de
desenvolvimento confiado):

```text
Binário: [Ok] Executável com assinatura Authenticode válida. sha256=<64 hex minúsculos> authenticode=Valid
```

No JSON, o campo `binary` traz `path`, `sha256`, `authenticodeStatus` e
`status`. Mapeamento de status: `Valid` → `Ok`; `Unsigned`/`Unknown` →
`Warning` (build local sem assinatura não marca o ambiente como falha);
`Invalid` → `Error` (deixa `healthy=false` e exit code 1).

Passo a passo de validação manual em uma release:

1. Rode `scripts/publish.ps1` (sem `-SkipSign`).
2. Execute `dist\win-x64\Cli\DriverManager.Cli.exe doctor --json` e copie
   `binary.sha256` e `binary.authenticodeStatus`.
3. Compare `binary.sha256` com a linha correspondente em
   `dist/win-x64/SHA256SUMS.txt`, com `Get-FileHash -Algorithm SHA256` e com
   `sha256` de `release-info.json` — os três devem ser idênticos.
4. Compare `binary.authenticodeStatus` com `signatureStatus` de
   `release-info.json` e com `Get-AuthenticodeSignature` — todos devem reportar
   `Valid` (ou `NotSigned`/`Unsigned` quando `-SkipSign` foi usado).

Evidência local (2026-12): `DriverManager.Cli.exe doctor --json` reportou
`"binary": { "sha256": ..., "authenticodeStatus": "Unsigned", "status": "Warning" }`
para o binário de build local, consistente com `Get-FileHash`.

## Instalador (Inno Setup) — DIST-05

Decisão registrada (`docs/backlog-exploratorio.md` §9): **Inno Setup** em vez de
MSIX (sem identidade Store, instalação por usuário e controle explícito do
ciclo instalar → atualizar → desinstalar).

### Gerar o instalador

Pré-requisito: Inno Setup 6/7 (`ISCC.exe`) no `PATH`, em `INNO_SETUP_ISCC`, em
`-IsccPath` ou nos diretórios padrão de instalação (inclusive por usuário em
`%LOCALAPPDATA%\Programs\Inno Setup 6|7`).

```powershell
# 1) Artefatos self-contained (DIST-03/04)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
# 2) Instalador versionado em dist/installer/DriverManager-Setup-<versao>.exe
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1
# aceita -Version (padrão: Directory.Build.props), -OutputDir, -DistRoot, -IsccPath
```

O script `scripts/build-installer.ps1` falha com exit code 2 se `ISCC.exe` não
estiver disponível e com exit code 1 se faltarem os binários em
`dist/win-x64/Desktop/DriverManager.exe` e `dist/win-x64/Cli/DriverManager.Cli.exe`.

### Comportamento do pacote (`installer/DriverManager.iss`)

- **Instalação por usuário:** `PrivilegesRequired=lowest`, sem UAC, em
  `{localappdata}\Programs\DriverManager` (Desktop + CLI no mesmo diretório,
  atalhos no Menu Iniciar e atalho opcional na área de trabalho).
- **Upgrade limpo:** `AppId` estável (`{6A9B0E1C-4C7E-4D20-A3B5-2F8A1C9D4E77}`,
  uma única entrada de desinstalação por usuário), `UsePreviousAppDir=yes`,
  `CloseApplications=yes`, `RestartApplications=no`; a versão nova sobrescreve os
  binários e atualiza `DisplayVersion`.
- **Desinstalação preserva dados:** o `.iss` não declara `[UninstallDelete]` nem
  `[UninstallRun]`; a desinstalação remove apenas os arquivos instalados em
  `{app}`. Os dados do usuário continuam em
  `%LOCALAPPDATA%\DriverManager` (`state.db`, `settings.json`, `logs/`,
  `backups/`, `downloads/`) e só saem por ação explícita
  (`DriverManager.Cli.exe privacy erase [--include-backups]`).

### Teste do ciclo instalar → atualizar → desinstalar

`scripts/verify-installer-lifecycle.ps1` compila dois instaladores reais
(versão antiga e nova), instala a antiga em um diretório temporário
(`/DIR=...`, sem tocar em `{localappdata}\Programs\DriverManager`), atualiza para
a nova no mesmo diretório, confere a entrada única de desinstalação e o binário
substituído, desinstala silenciosamente e compara um snapshot SHA-256 de
`%LOCALAPPDATA%\DriverManager` antes/depois (mais um arquivo sentinela temporário
removido no `finally`).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-installer-lifecycle.ps1
# opcional: -IsccPath <caminho> -VersionOld 0.4.9 -VersionNew 0.5.1 -DistRoot dist\win-x64
```

Evidência local (2026-12, Inno Setup 7.1.1, binários 0.5.0 em `dist/win-x64`):

```text
[1/4] Instalando 0.4.9...           OK: instalado, DisplayVersion=0.4.9
[2/4] Atualizando para 0.5.1...     OK: upgrade limpo, DisplayVersion=0.5.1, binario substituido
[3/4] Desinstalando silenciosamente... OK: arquivos do app e entrada de desinstalacao removidos
[4/4] Conferindo dados do usuario... OK: 339 arquivo(s) pre-existentes preservados + sentinela mantida
CICLO INSTALAR -> ATUALIZAR -> DESINSTALAR: OK (dados preservados)
```

## Observações

- **Assinatura Authenticode:** executáveis publicados são assinados; o Windows
  SmartScreen ainda pode alertar para certificado autoassinado de desenvolvimento
  em máquinas sem o certificado confiado.
- **Dados do usuário:** continuam em `%LOCALAPPDATA%\DriverManager`, preservados
  entre versões, independentes do diretório de publicação e preservados por
  padrão na desinstalação do instalador Inno Setup.
- **Privilégios:** o Desktop segue `asInvoker`; elevação ocorre por operação.
