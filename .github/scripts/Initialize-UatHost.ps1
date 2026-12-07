#Requires -RunAsAdministrator
param(
    [string] $InstallPath = 'C:\AuraStay\uat',
    [string] $BackupPath = 'C:\AuraStay\backups\uat',
    [string] $SqlServer = 'localhost',
    [string] $Database = 'AuraStay_UAT',
    [string] $ServiceAccount = 'NT AUTHORITY\SYSTEM',
    [string] $SqlServiceName = 'MSSQLSERVER',
    [string] $SourceKeys = (Join-Path $PSScriptRoot '..\..\src\AuraStay.Web\App_Data\keys-UAT')
)

$ErrorActionPreference = 'Stop'

Write-Host "1. Carpetas"
$keys = Join-Path $InstallPath 'keys'
foreach ($dir in $InstallPath, (Join-Path $InstallPath 'app'), $keys, $BackupPath) {
    New-Item -ItemType Directory -Force $dir | Out-Null
    Write-Host "   $dir"
}

Write-Host "2. Claves de Data Protection de UAT"
if (Get-ChildItem $keys -Filter '*.xml' -ErrorAction SilentlyContinue) {
    Write-Host "   Ya hay claves en $keys; no se tocan."
}
elseif (Test-Path $SourceKeys) {
    Copy-Item (Join-Path $SourceKeys '*.xml') $keys
    Write-Host "   Copiadas desde $SourceKeys. Las sesiones y lo protegido de UAT siguen siendo legibles."
}
else {
    Write-Host "   No se encontró $SourceKeys. El servicio creará claves nuevas: las sesiones abiertas de UAT se cerrarán."
}

Write-Host "3. Permiso de SQL Server para escribir respaldos en $BackupPath"
$sqlAccount = (Get-CimInstance Win32_Service -Filter "Name='$SqlServiceName'").StartName
if (-not $sqlAccount) { throw "No se encontró el servicio $SqlServiceName." }
icacls $BackupPath /grant "${sqlAccount}:(OI)(CI)M" | Out-Null
Write-Host "   $sqlAccount puede escribir."

Write-Host "4. Acceso de $ServiceAccount a $Database"
$sql = @"
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'$ServiceAccount')
    CREATE LOGIN [$ServiceAccount] FROM WINDOWS;
USE [$Database];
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
Write-Host "   $ServiceAccount es db_owner de $Database (migraciones, respaldo y la propia app)."

Write-Host ""
Write-Host "Listo. Antes del primer despliegue:"
Write-Host " - Detener el UAT que corre con 'dotnet run --launch-profile uat': el servicio usará el mismo puerto."
Write-Host " - Instalar el runner de GitHub con la etiqueta aurastay-uat (ver docs/cicd.md)."
