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
2. Remove `.pdb`/símbolos e gera `dist/win-x64/SHA256SUMS.txt` e
   `dist/win-x64/release-info.json` (versão, tamanho em bytes/MB e SHA-256).
3. Roda o smoke test nos binários publicados: `DriverManager.Cli.exe --version`,
   `inventory --json --limit 5` e `scan --json`.

Opções: `-SkipSmoke` pula o smoke test; `-Runtime` e `-Configuration` permitem
outros alvos (o padrão documentado é `win-x64`/`Release`).

> `dist/` é ignorado pelo Git (Rule 3.4); os artefatos são reproduzíveis pelo
> script. O build é determinístico (`Deterministic=true`): duas execuções locais
> com a mesma versão geraram os mesmos hashes.

## Versão 0.5.0 — artefatos publicados (win-x64)

| Artefato | Versão | Tamanho | SHA-256 |
| --- | --- | --- | --- |
| `dist/win-x64/Desktop/DriverManager.exe` | `0.5.0` | 78,28 MB (82.080.100 bytes) | `c48615a0f2ff076fb2ab7c8ba69e15f638596ff32e09ae4f3987e99a4a1bacfd` |
| `dist/win-x64/Cli/DriverManager.Cli.exe` | `0.5.0` | 39,22 MB (41.123.029 bytes) | `e8495d7a435edf3559cc7da3daf62fe8889fd983a63bc7fcc3651feb0125bfec` |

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

## Observações

- **Assinatura Authenticode:** ainda não aplicada neste cartão (`DIST-04` cobre o
  certificado/autossignado e o script reproduzível). O Windows SmartScreen pode
  alertar em executável não assinado.
- **Dados do usuário:** continuam em `%LOCALAPPDATA%\DriverManager`, preservados
  entre versões e independentes do diretório de publicação.
- **Privilégios:** o Desktop segue `asInvoker`; elevação ocorre por operação.
