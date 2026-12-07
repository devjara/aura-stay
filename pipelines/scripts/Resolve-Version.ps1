param(
    [Parameter(Mandatory)] [string] $SourceBranch,
    [Parameter(Mandatory)] [string] $BuildId,
    [string] $PullRequestId = ''
)

$ErrorActionPreference = 'Stop'

$props = [xml](Get-Content -Raw -Path 'Directory.Build.props')
$prefix = ($props.Project.PropertyGroup | ForEach-Object { $_.VersionPrefix } | Where-Object { $_ } | Select-Object -First 1)
if ($prefix -notmatch '^\d+\.\d+\.\d+$') {
    throw "VersionPrefix de Directory.Build.props no es X.Y.Z: '$prefix'"
}

$isRelease = $false
$isFinal = $false

if ($SourceBranch -match '^refs/tags/v(?<core>\d+\.\d+\.\d+)(?<pre>-[0-9A-Za-z.]+)?$') {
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
elseif ($SourceBranch -like 'refs/tags/*') {
    throw "Tag con formato no válido: $SourceBranch. Usar vX.Y.Z o vX.Y.Z-rc.N."
}
elseif ($SourceBranch -eq 'refs/heads/main') {
    $version = "$prefix-main.$BuildId"
}
elseif ($SourceBranch -eq 'refs/heads/develop') {
    $version = "$prefix-dev.$BuildId"
}
elseif ($SourceBranch -like 'refs/pull/*') {
    $version = "$prefix-pr.$PullRequestId.$BuildId"
}
else {
    $branch = ($SourceBranch -replace '^refs/heads/', '') -replace '[^0-9A-Za-z]', '-'
    if ($branch.Length -gt 30) { $branch = $branch.Substring(0, 30) }
    $version = "$prefix-ci.$branch.$BuildId"
}

Write-Host "Versión: $version (release: $isRelease, final: $isFinal)"
Write-Host "##vso[build.updatebuildnumber]$version"
Write-Host "##vso[task.setvariable variable=appVersion]$version"
Write-Host "##vso[task.setvariable variable=appVersion;isOutput=true]$version"
Write-Host "##vso[task.setvariable variable=isFinalRelease;isOutput=true]$isFinal"
