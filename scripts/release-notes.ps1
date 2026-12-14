# Gera notas de release a partir de conventional commits (Rule 3.3).
# Pode publicar somente as notas (-OutputPath) e/ou atualizar o CHANGELOG.md
# (-ChangelogPath) de forma idempotente para o PR de release.
param(
    [string]$Version,
    [string]$From,
    [string]$To = 'HEAD',
    [string]$Date,
    [string]$OutputPath,
    [string]$ChangelogPath,
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$ExcludePattern = '^chore\(playbook\):'
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
try { [Console]::OutputEncoding = $utf8NoBom } catch { }
$OutputEncoding = $utf8NoBom

function Invoke-Git {
    param([string[]]$Arguments)
    $output = & git -C $RepositoryRoot @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments -join ' ') falhou: $($output -join "`n")"
    }
    return @($output)
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $propsPath = Join-Path $RepositoryRoot 'Directory.Build.props'
    if (Test-Path $propsPath) {
        [xml]$props = Get-Content -Raw -Path $propsPath
        $node = $props.SelectSingleNode('//Version')
        if ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) {
            $Version = $node.InnerText.Trim()
        }
    }
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = 'Unreleased'
    }
}

if ([string]::IsNullOrWhiteSpace($Date)) {
    $Date = Get-Date -Format 'yyyy-MM-dd'
}

if ([string]::IsNullOrWhiteSpace($From)) {
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $describeLines = @(& git -C $RepositoryRoot describe --tags --abbrev=0 $To 2>$null)
    $describeExit = $LASTEXITCODE
    $ErrorActionPreference = $previousErrorAction
    if ($describeExit -eq 0 -and $describeLines.Count -gt 0) {
        $describe = [string]$describeLines[0]
        if (-not [string]::IsNullOrWhiteSpace($describe)) {
            $From = $describe.Trim()
        }
    }
}

$range = if ([string]::IsNullOrWhiteSpace($From)) { $To } else { "$From..$To" }

$separatorField = [char]31
$separatorRecord = [char]30
$format = "%h$separatorField%s$separatorField%b$separatorRecord"
$rawLines = Invoke-Git @('log', '--no-merges', "--pretty=format:$format", $range)
$raw = ($rawLines -join "`n")

$typePattern = '^(?<type>[A-Za-z]+)(?:\((?<scope>[^)]+)\))?(?<breaking>!)?:\s+(?<desc>.+)$'
$sectionOrder = @(
    @{ Key = 'feat'; Title = 'Added' },
    @{ Key = 'fix'; Title = 'Fixed' },
    @{ Key = 'perf'; Title = 'Performance' },
    @{ Key = 'refactor'; Title = 'Changed' },
    @{ Key = 'docs'; Title = 'Documentation' },
    @{ Key = 'test'; Title = 'Tests' },
    @{ Key = 'ci'; Title = 'Build & CI' },
    @{ Key = 'build'; Title = 'Build & CI' },
    @{ Key = 'chore'; Title = 'Chores' },
    @{ Key = 'style'; Title = 'Chores' },
    @{ Key = 'revert'; Title = 'Reverts' }
)

$sections = @{}
$breaking = New-Object System.Collections.Generic.List[string]

foreach ($record in ($raw -split [regex]::Escape([string]$separatorRecord))) {
    $entry = $record.Trim()
    if ([string]::IsNullOrWhiteSpace($entry)) { continue }
    $parts = $entry -split [regex]::Escape([string]$separatorField), 3
    if ($parts.Count -lt 2) { continue }
    $sha = $parts[0].Trim()
    $subject = $parts[1].Trim()
    $body = if ($parts.Count -ge 3) { $parts[2] } else { '' }

    if (-not [string]::IsNullOrWhiteSpace($ExcludePattern) -and $subject -match $ExcludePattern) {
        continue
    }

    $match = [regex]::Match($subject, $typePattern)
    if (-not $match.Success) { continue }

    $type = $match.Groups['type'].Value.ToLowerInvariant()
    $scope = $match.Groups['scope'].Value.Trim()
    $description = $match.Groups['desc'].Value.Trim()
    $isBreaking = $match.Groups['breaking'].Success -or ($body -match '(?m)^BREAKING[ -]CHANGE:')
    $line = if ([string]::IsNullOrWhiteSpace($scope)) {
        "- $description ($sha)"
    } else {
        "- **${scope}:** $description ($sha)"
    }

    if ($isBreaking) {
        $breaking.Add($line)
    }

    $title = $null
    foreach ($section in $sectionOrder) {
        if ($section.Key -eq $type) {
            $title = $section.Title
            break
        }
    }
    if ($null -eq $title) {
        $title = 'Other'
    }
    if (-not $sections.ContainsKey($title)) {
        $sections[$title] = New-Object System.Collections.Generic.List[string]
    }
    $sections[$title].Add($line)
}

$notes = New-Object System.Collections.Generic.List[string]
$notes.Add("## [$Version] - $Date")

if ($breaking.Count -gt 0) {
    $notes.Add('')
    $notes.Add('### Breaking Changes')
    foreach ($line in $breaking) { $notes.Add($line) }
}

$titleOrder = @('Added', 'Fixed', 'Performance', 'Changed', 'Documentation', 'Tests', 'Build & CI', 'Chores', 'Reverts', 'Other')
foreach ($title in $titleOrder) {
    if (-not $sections.ContainsKey($title)) { continue }
    $lines = $sections[$title]
    if ($lines.Count -eq 0) { continue }
    $notes.Add('')
    $notes.Add("### $title")
    foreach ($line in $lines) { $notes.Add($line) }
}

if ($notes.Count -eq 1) {
    $notes.Add('')
    $notes.Add('- Sem mudanças registradas neste intervalo.')
}

$notesText = ($notes -join "`n") + "`n"

if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
    $directory = Split-Path -Parent $OutputPath
    if (-not [string]::IsNullOrWhiteSpace($directory) -and -not (Test-Path $directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
    [System.IO.File]::WriteAllText($OutputPath, $notesText, (New-Object System.Text.UTF8Encoding($false)))
}

if (-not [string]::IsNullOrWhiteSpace($ChangelogPath)) {
    $header = @(
        '# Changelog',
        '',
        'Todas as mudanças notáveis deste projeto são documentadas neste arquivo.',
        'Formato baseado em Keep a Changelog; as entradas são geradas a partir de conventional commits.',
        ''
    ) -join "`n"
    $existing = if (Test-Path $ChangelogPath) {
        [System.IO.File]::ReadAllText($ChangelogPath).Replace("`r`n", "`n")
    } else {
        "$header`n"
    }

    $escapedVersion = [regex]::Escape($Version)
    $sectionPattern = "(?ms)^## \[$escapedVersion\][^\n]*\n.*?(?=^## \[|\z)"
    $existing = [regex]::Replace($existing, $sectionPattern, '')

    if ($existing -notmatch '(?m)^## \[') {
        if (-not $existing.EndsWith("`n`n")) {
            $existing = $existing.TrimEnd("`n") + "`n`n"
        }
        $updated = $existing + $notesText
    } else {
        $first = [regex]::Match($existing, '(?m)^## \[')
        $updated = $existing.Substring(0, $first.Index) + $notesText + "`n" + $existing.Substring($first.Index)
    }

    $directory = Split-Path -Parent $ChangelogPath
    if (-not [string]::IsNullOrWhiteSpace($directory) -and -not (Test-Path $directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
    [System.IO.File]::WriteAllText($ChangelogPath, $updated, (New-Object System.Text.UTF8Encoding($false)))
}

if ([string]::IsNullOrWhiteSpace($OutputPath) -and [string]::IsNullOrWhiteSpace($ChangelogPath)) {
    Write-Output $notesText
}
