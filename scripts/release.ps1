param(
    [Parameter(Position = 0)]
    [ValidateSet('patch', 'minor', 'major')]
    [string]$Bump = 'patch',

    [Parameter(Position = 1)]
    [string]$Tag = '',

    [switch]$DryRun,
    [switch]$NoPush
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

Push-Location $repoRoot
try {
    if (-not $DryRun) {
        $dirty = git status --porcelain
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        if ($dirty) {
            Write-Error "作業ツリーに未コミットの変更があります。先にコミットするか、確認のみの場合は -DryRun を指定してください。"
            exit 1
        }
    }

    git fetch --tags --force 2>$null
    if ($LASTEXITCODE -ne 0) {
        if ($DryRun) {
            Write-Warning "git fetch --tags に失敗しました。ローカルタグのみを使用して計算します。"
        } else {
            Write-Error "git fetch --tags に失敗しました。"
            exit 1
        }
    }

    $bestMajor = 0
    $bestMinor = 0
    $bestPatch = 0
    $found = $false

    foreach ($t in (git tag -l 'v*')) {
        if ($t -match '^v(\d+)\.(\d+)\.(\d+)$') {
            $maj = [int]$matches[1]
            $min = [int]$matches[2]
            $pat = [int]$matches[3]
            if (-not $found -or
                ($maj -gt $bestMajor) -or
                ($maj -eq $bestMajor -and $min -gt $bestMinor) -or
                ($maj -eq $bestMajor -and $min -eq $bestMinor -and $pat -gt $bestPatch)) {
                $bestMajor = $maj
                $bestMinor = $min
                $bestPatch = $pat
                $found = $true
            }
        }
    }

    $currentTag = if ($found) { "v$bestMajor.$bestMinor.$bestPatch" } else { "(none)" }

    if (-not [string]::IsNullOrWhiteSpace($Tag)) {
        $nextTag = $Tag.Trim()
        if (-not $nextTag.StartsWith('v')) {
            $nextTag = "v$nextTag"
        }
        if ($nextTag -notmatch '^v\d+\.\d+\.\d+$') {
            Write-Error "タグ形式が不正です: '$nextTag' (例: v1.0.2)"
            exit 1
        }
    } else {
        if (-not $found) {
            $nextMajor = 1; $nextMinor = 0; $nextPatch = 0
        } elseif ($Bump -eq 'major') {
            $nextMajor = $bestMajor + 1; $nextMinor = 0; $nextPatch = 0
        } elseif ($Bump -eq 'minor') {
            $nextMajor = $bestMajor; $nextMinor = $bestMinor + 1; $nextPatch = 0
        } else {
            $nextMajor = $bestMajor; $nextMinor = $bestMinor; $nextPatch = $bestPatch + 1
        }
        $nextTag = "v$nextMajor.$nextMinor.$nextPatch"
    }

    git rev-parse -q --verify "refs/tags/$nextTag" 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) {
        Write-Error "タグ '$nextTag' はすでに存在します。"
        exit 1
    }

    $clean = $nextTag -replace '^v', ''
    $parts = $clean.Split('.')
    while ($parts.Count -lt 4) { $parts += '0' }
    $fileVer = ($parts[0..3] -join '.')

    Write-Host "Current latest tag : $currentTag"
    Write-Host "Next release tag   : $nextTag (AssemblyFileVersion: $fileVer)"

    if ($DryRun) {
        Write-Host "[DryRun] No files or git tags were modified."
        exit 0
    }

    $assemblyContent = @"
using System.Reflection;

[assembly: AssemblyTitle("Riot Akakiri")]
[assembly: AssemblyDescription("Riot Client Account Switcher")]
[assembly: AssemblyProduct("Riot Akakiri")]
[assembly: AssemblyVersion("$fileVer")]
[assembly: AssemblyFileVersion("$fileVer")]
[assembly: AssemblyInformationalVersion("$clean")]
"@
    [System.IO.File]::WriteAllText((Join-Path $repoRoot "src\AssemblyInfo.cs"), $assemblyContent + "`n", (New-Object System.Text.UTF8Encoding($false)))

    git add src/AssemblyInfo.cs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    git commit -m "Release $nextTag"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    git tag -a $nextTag -m "Release $nextTag"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not $NoPush) {
        git push origin HEAD
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        git push origin $nextTag
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Write-Host "Pushed $nextTag to origin. GitHub Actions will build and publish the release."
    } else {
        Write-Host "Created commit and tag $nextTag locally (-NoPush specified)."
    }
}
finally {
    Pop-Location
}
