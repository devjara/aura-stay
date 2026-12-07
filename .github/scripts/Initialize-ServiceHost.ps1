#Requires -RunAsAdministrator
param(
    [ValidateSet('DEV', 'UAT')]
    [string] $Target = 'UAT',
    [string] $SqlServer = 'localhost',
    [string] $ServiceAccount = 'NT AUTHORITY\SYSTEM',
    [string] $SqlServiceName = 'MSSQLSERVER'
)

$ErrorActionPreference = 'Stop'

$settings = @{
    DEV = @{ Folder = 'dev'; Database = 'AuraStay';     Keys = 'keys' }
    UAT = @{ Folder = 'uat'; Database = 'AuraStay_UAT'; Keys = 'keys-UAT' }
}[$Target]

$installPath = Join-Path 'C:\AuraStay' $settings.Folder
$backupPath = Join-Path 'C:\AuraStay\backups' $settings.Folder
$database = $settings.Database
$sourceKeys = Join-Path $PSScriptRoot "..\..\src\AuraStay.Web\App_Data\$($settings.Keys)"

Write-Host "Preparando $Target ($database)"

Write-Host "1. Carpetas"
$keys = Join-Path $installPath 'keys'
foreach ($dir in $installPath, (Join-Path $installPath 'app'), $keys, $backupPath) {
    New-Item -ItemType Directory -Force $dir | Out-Null
    Write-Host "   $dir"
}

Write-Host "2. Claves de Data Protection"
if (Get-ChildItem $keys -Filter '*.xml' -ErrorAction SilentlyContinue) {
    Write-Host "   Ya hay claves en $keys; no se tocan."
}
elseif (Test-Path $sourceKeys) {
    Copy-Item (Join-Path $sourceKeys '*.xml') $keys
    Write-Host "   Copiadas desde $sourceKeys. Las sesiones y lo protegido siguen siendo legibles."
}
else {
    Write-Host "   No se encontró $sourceKeys. El servicio creará claves nuevas."
}

Write-Host "3. Permiso de SQL Server para escribir respaldos en $backupPath"
$sqlAccount = (Get-CimInstance Win32_Service -Filter "Name='$SqlServiceName'").StartName
if (-not $sqlAccount) { throw "No se encontró el servicio $SqlServiceName." }
icacls $backupPath /grant "${sqlAccount}:(OI)(CI)M" | Out-Null
Write-Host "   $sqlAccount puede escribir."

Write-Host "4. Acceso de $ServiceAccount a $database"
$sql = @"
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'$ServiceAccount')
    CREATE LOGIN [$ServiceAccount] FROM WINDOWS;
USE [$database];
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$ServiceAccount')
    CREATE USER [$ServiceAccount] FOR LOGIN [$ServiceAccount];
IF IS_ROLEMEMBER('db_owner', N'$ServiceAccount') = 0
    ALTER ROLE db_owner ADD MEMBER [$ServiceAccount];
"@
$connection = New-Object System.Data.SqlClient.SqlConnection "Server=$SqlServer;Database=master;Trusted_Connection=True;TrustServerCertificate=True"
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = $sql
    [void]$command.ExecuteNonQuery()
} finally { $connection.Dispose() }
Write-Host "   $ServiceAccount es db_owner de $database."

Write-Host ""
Write-Host "Listo. Falta el runner con la etiqueta aurastay-$($Target.ToLower()) y el secret y las variables $Target`_* (ver docs/cicd.md)."
