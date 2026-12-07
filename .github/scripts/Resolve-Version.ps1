param(
    [Parameter(Mandatory)] [string] $Ref,
    [Parameter(Mandatory)] [string] $RunNumber,
    [string] $PullRequestNumber = ''
)

$ErrorActionPreference = 'Stop'

$props = [xml](Get-Content -Raw -Path 'Directory.Build.props')
$prefix = ($props.Project.PropertyGroup | ForEach-Object { $_.VersionPrefix } | Where-Object { $_ } | Select-Object -First 1)
if ($prefix -notmatch '^\d+\.\d+\.\d+$') {
    throw "VersionPrefix de Directory.Build.props no es X.Y.Z: '$prefix'"
}

$isRelease = $false
$isFinal = $false

if ($Ref -match '^refs/tags/v(?<core>\d+\.\d+\.\d+)(?<pre>-[0-9A-Za-z.]+)?$') {
    if ($Matches.core -ne $prefix) {
        throw "El tag v$($Matches.core) no coincide con VersionPrefix $prefix de Directory.Build.props."
    }
    $version = $Matches.core + $Matches.pre
    $isRelease = $true
    $isFinal = [string]::IsNullOrEmpty($Matches.pre)
    if ($isFinal) {
        $pattern = '^## \[' + [regex]::Escape($prefix) + '\]'
        if (-not (Select-String -Path 'CHANGELOG.md' -Pattern $pattern -Quiet)) {
            throw "CHANGELOG.md no tiene la sección '## [$prefix]'. Una versión final necesita su entrada."
        }
    }
}
elseif ($Ref -like 'refs/tags/*') {
    throw "Tag con formato no válido: $Ref. Usar vX.Y.Z o vX.Y.Z-rc.N."
}
elseif ($Ref -eq 'refs/heads/main') {
    $version = "$prefix-main.$RunNumber"
}
elseif ($Ref -eq 'refs/heads/develop') {
    $version = "$prefix-dev.$RunNumber"
}
elseif ($Ref -eq 'refs/heads/uat') {
    $version = "$prefix-uat.$RunNumber"
}
elseif ($Ref -like 'refs/pull/*') {
    $version = "$prefix-pr.$PullRequestNumber.$RunNumber"
}
else {
    $branch = ($Ref -replace '^refs/heads/', '') -replace '[^0-9A-Za-z]', '-'
    if ($branch.Length -gt 30) { $branch = $branch.Substring(0, 30) }
    $version = "$prefix-ci.$branch.$RunNumber"
}

Write-Host "Versión: $version (release: $isRelease, final: $isFinal)"

$utf8 = New-Object System.Text.UTF8Encoding($false)
if ($env:GITHUB_OUTPUT) {
    $lines = "version=$version`nis-release=$($isRelease.ToString().ToLower())`nis-final=$($isFinal.ToString().ToLower())`n"
    [System.IO.File]::AppendAllText($env:GITHUB_OUTPUT, $lines, $utf8)
}
if ($env:GITHUB_STEP_SUMMARY) {
    [System.IO.File]::AppendAllText($env:GITHUB_STEP_SUMMARY, "### AuraStay $version`n", $utf8)
}
