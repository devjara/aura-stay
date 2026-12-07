# CI/CD y versionado en Azure DevOps

Piezas del repositorio:

| Archivo | Para qué |
|---|---|
| [`azure-pipelines.yml`](../azure-pipelines.yml) | El pipeline: disparadores, CI y qué etapas de despliegue entran |
| [`pipelines/templates/deploy-iis.yml`](../pipelines/templates/deploy-iis.yml) | El despliegue a IIS, igual para UAT y producción |
| [`pipelines/scripts/Resolve-Version.ps1`](../pipelines/scripts/Resolve-Version.ps1) | Calcula y valida la versión de cada build |
| [`Directory.Build.props`](../Directory.Build.props) | **Fuente única de la versión** (`VersionPrefix`) para todos los proyectos |
| [`global.json`](../global.json) | Fija el SDK de .NET 10 para que CI y las máquinas locales compilen igual |
| [`CHANGELOG.md`](../CHANGELOG.md) | Qué cambia en cada versión |

El orden de entrega sigue lo descrito en [la guía de ambientes](environments.md).

## Versionado

AuraStay usa [SemVer](https://semver.org/lang/es/) (`MAJOR.MINOR.PATCH`). Los criterios para subir cada número están al principio del [CHANGELOG](../CHANGELOG.md).

`VersionPrefix` en `Directory.Build.props` es la versión **que se está preparando**. El pipeline le añade un sufijo según de dónde venga el build:

| Origen | Versión resultante | Ejemplo |
|---|---|---|
| Pull request | `X.Y.Z-pr.<PR>.<build>` | `0.2.0-pr.42.1375` |
| `feature/*`, `hotfix/*`, `release/*` | `X.Y.Z-ci.<rama>.<build>` | `0.2.0-ci.feature-chat.1376` |
| `develop` | `X.Y.Z-dev.<build>` | `0.2.0-dev.1377` |
| `main` | `X.Y.Z-main.<build>` | `0.2.0-main.1378` |
| Tag `vX.Y.Z-rc.N` | `X.Y.Z-rc.N` | `0.2.0-rc.1` |
| Tag `vX.Y.Z` | `X.Y.Z` | `0.2.0` |

Esa versión:

- es el **nombre del run** en Azure DevOps;
- queda **dentro del `.dll`** (`ProductVersion`, por ejemplo `0.2.0-dev.1377+<commit>`, y `FileVersion` `0.2.0.0`);
- viaja en el artefacto como `version.txt`, con commit, rama, build y fecha, y se copia al sitio desplegado.

**El pipeline falla** si:

- un tag no tiene la forma `vX.Y.Z` o `vX.Y.Z-sufijo`;
- el tag no coincide con `VersionPrefix` (por ejemplo, el tag `v0.3.0` con `0.2.0` en el props);
- un tag final `vX.Y.Z` no tiene su sección `## [X.Y.Z]` en `CHANGELOG.md`.

Así no puede salir una versión sin número coherente ni sin nota de cambios.

## Ramas y flujo de trabajo

```
feature/xxx ──PR──► develop ──PR──► main ──tag vX.Y.Z──► UAT ──(aprobación)──► producción
                       ▲                     │
hotfix/xxx ────────────┴──────PR─────────────┘
```

- **`feature/<tema>`**: todo trabajo nuevo. CI en cada push.
- **`develop`**: integración. Solo entra por PR con CI en verde.
- **`main`**: lo que está o va a estar en producción. Solo entra por PR desde `develop` o `hotfix/*`.
- **`hotfix/<tema>`**: corrección urgente sobre `main`. Se fusiona a `main` y también a `develop`.
- **Tags**: solo sobre `main` (o sobre `develop` para un `-rc` de prueba en UAT).

### Sacar una versión

1. En `develop`, en una PR:
   - subir `VersionPrefix` en `Directory.Build.props` (por ejemplo `0.2.0` → `0.3.0`);
   - en `CHANGELOG.md`, mover lo de «Sin publicar» a `## [0.3.0] - AAAA-MM-DD`.
2. *(Opcional)* Probar en UAT antes de cerrar: `git tag v0.3.0-rc.1 && git push origin v0.3.0-rc.1`.
3. PR de `develop` a `main` y fusionar.
4. Sobre `main`: `git tag -a v0.3.0 -m "AuraStay 0.3.0" && git push origin v0.3.0`.
5. El pipeline compila, prueba, despliega a UAT con aprobación y, si está activada, a producción con otra aprobación.
6. Subir `VersionPrefix` en `develop` a la siguiente (`0.4.0`) para que los builds de desarrollo ya no se llamen igual que la versión publicada.

Si se ponen tags a mano en el repositorio sin pasar por estos pasos, el pipeline los rechaza.

### Políticas de rama (en GitHub)

El código vive en GitHub (`devjara/aura-stay`) y Azure Pipelines lo lee desde ahí. Las reglas de rama y de tags se configuran **en GitHub**, no en Azure DevOps.

*Settings → Branches → Add branch ruleset* (o *Add rule*) para `develop` y para `main`:

- **Require a pull request before merging**, con 1 aprobación.
- **Require status checks to pass**: añadir el check del pipeline (aparece como `devjara.aura-stay` o con el nombre del pipeline después del primer run).
- **Block force pushes**.
- Tipo de fusión: *Squash* para `feature/* → develop` y *Merge commit* para `develop → main`, en *Settings → General → Pull Requests*.

*Settings → Rules → Rulesets → New tag ruleset*, con el patrón `v*`: solo quien publica puede crear o borrar tags de versión.

## Qué hace el pipeline

### CI (siempre, en `windows-latest`)

1. **Calcula la versión** y renombra el run.
2. SDK de `global.json`.
3. Arranca **SQL Server LocalDB**, que viene en la imagen. Cada prueba crea su base `AuraStay_Tests_*` y la borra al terminar.
4. `restore`, `build` en Release con la versión sellada, y las 1543 pruebas. Los resultados aparecen en la pestaña *Tests*.
5. `dotnet publish`. No hace falta npm: los assets del tema están versionados.
6. **Bundle de migraciones** `efbundle.exe` (autocontenido, win-x64) y **script SQL idempotente** para revisar.
7. `version.txt` y `CHANGELOG.md` en el artefacto `aurastay`.

### UAT (solo con tag `v*`)

Las etapas de despliegue **solo existen en el run cuando es un tag**. En PR o en `develop` ni siquiera aparecen, así que no piden el agente propio ni el variable group.

Pasos de [`deploy-iis.yml`](../pipelines/templates/deploy-iis.yml), con el mismo artefacto que probó CI:

1. **Comprueba** que la conexión apunta a la base esperada (`AuraStay_UAT`) y, si no, cancela.
2. **Respalda** la base (`COPY_ONLY`), con la versión en el nombre del fichero.
3. Escribe `app_offline.htm`.
4. Aplica las migraciones con `efbundle.exe`, **una sola vez**. Si fallan, el sitio queda fuera de línea y el respaldo está hecho.
5. `robocopy /MIR`, sin tocar `App_Data`.
6. Quita `app_offline.htm` y recicla el app pool.
7. **Prueba de humo:** `/login`, `/_framework/blazor.web.js` y `/assets/css/aurastay.css` tienen que responder 200.

**Nunca usa `--seed`, `--setup` ni `EnsureDeleted`.** La primera instalación de un ambiente se hace a mano con `--setup`.

### Producción (desactivada por omisión)

Solo con tags finales (`vX.Y.Z`, sin `-rc`), después de UAT y con el parámetro `deployProduction`. Para activarla, cambiar su `default` a `true` en `azure-pipelines.yml` cuando exista el servidor. Si su base no se llama `AuraStay`, cambiar `databaseName` en esa misma etapa.

## Qué crear en Azure DevOps

### 1. El pipeline (basta con esto para el CI)

1. En `dev.azure.com`: organización y proyecto (por ejemplo `AuraStay`).
2. *Pipelines → New pipeline → GitHub*.
3. Autorizar la app **Azure Pipelines** en GitHub y elegir `devjara/aura-stay`. Esto crea la conexión con GitHub y el webhook para pushes y PR.
4. *Existing Azure Pipelines YAML file*, rama `develop`, ruta `/azure-pipelines.yml`.
5. *Run*.

Las etapas de despliegue solo entran con un tag `v*`: el Environment y el variable group hacen falta antes del primer tag, no antes. El CI sí necesita un agente (punto 2).

### ¿Dónde corre el CI? Parámetro `ciAgent`

Una organización nueva de Azure DevOps **no trae minutos gratis** en los agentes de Microsoft. El primer run falla con *«No hosted parallelism has been purchased or granted»*.

| `ciAgent` | Agente | Cuándo |
|---|---|---|
| `selfhosted` (por omisión) | Pool `AuraStay-SelfHosted`, en una máquina propia | Desde el primer día; gratis (un trabajo en paralelo) |
| `microsoft` | `windows-latest` de Microsoft | Cuando Microsoft conceda los minutos gratuitos o se compre un trabajo en paralelo |

- La concesión gratuita se pide en <https://aka.ms/azpipelines-parallelism-request> (1 800 minutos al mes en proyectos privados). Tarda de 2 a 3 días hábiles.
- Al lanzar un run a mano (*Run pipeline*), se puede elegir el agente. Para que los runs automáticos usen Microsoft, cambiar el `default` de `ciAgent` a `microsoft`.
- Los pasos usan Windows PowerShell 5.1, que viene en Windows: no hace falta instalar PowerShell 7 en el agente.

### 2. Agente propio

*Project settings → Agent pools → Add pool →* *Self-hosted*, nombre **`AuraStay-SelfHosted`**, con *Grant access permission to all pipelines* marcado.

**Instalar el agente en una máquina Windows** (la de desarrollo sirve para el CI):

1. Crear un *Personal Access Token*: icono de usuario *→ Personal access tokens → New token*, con el ámbito **Agent Pools (Read & manage)**.
2. En el pool: *New agent → Windows x64 → Download*. Descomprimir en una ruta corta, por ejemplo `C:\agents\aurastay`.
3. En PowerShell, dentro de esa carpeta: `.\config.cmd`. Responde a:
   - URL: `https://dev.azure.com/<organización>`;
   - autenticación: `PAT`, y pegar el token;
   - pool: `AuraStay-SelfHosted`;
   - nombre del agente: el de la máquina;
   - *run as service*: **sí**, y como cuenta **tu usuario de Windows**, no `NETWORK SERVICE`. **LocalDB es por usuario**: con una cuenta de servicio, las pruebas no encontrarían `MSSQLLocalDB`.
4. En el pool debe aparecer el agente **Online**.

Requisitos del agente del CI: .NET 10 SDK, SQL Server LocalDB (viene con Visual Studio o con SQL Server Express) y Git. Si no se quiere LocalDB, definir en el pipeline la variable `AURASTAY_TEST_SQL` con la cadena de un SQL Server de pruebas en el que la cuenta pueda crear y borrar bases.

**En cada servidor de despliegue** (UAT y, más adelante, producción), además:

- la cuenta del agente debe poder escribir en la carpeta del sitio y en la de respaldos, y reciclar el app pool;
- en SQL Server, `db_owner` sobre la base y permiso de `BACKUP DATABASE`;
- módulo de PowerShell `SqlServer` (`Install-Module SqlServer`).

Si UAT y producción están en servidores distintos, poner una *capability* a cada agente y una *demand* en el pool de la plantilla, o usar dos pools.

### 3. Environments

*Pipelines → Environments*:

- **`AuraStay-UAT`**: *Approvals* (quién aprueba) y *Exclusive lock*.
- **`AuraStay-PROD`**: lo mismo, con otros aprobadores. Solo cuando se active producción.

### 4. Variable groups

*Pipelines → Library*. **Los mismos nombres de variable en los dos grupos**: la plantilla es la misma.

| Variable | `AuraStay-UAT` (ejemplo) | Secreta |
|---|---|---|
| `TargetConnection` | `Server=...;Database=AuraStay_UAT;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true` | **Sí** |
| `AppPoolName` | `AuraStay-UAT` | No |
| `SitePath` | `D:\sites\aurastay-uat` | No |
| `BaseUrl` | `https://uat.ejemplo.local` | No |
| `BackupPath` | `D:\backups\aurastay-uat` | No |

`AuraStay-PROD` tiene las mismas cinco variables, con los valores de producción. Se pueden enlazar a Azure Key Vault. La conexión no va nunca en el YAML ni en un `appsettings` del servidor.

## IIS en el servidor (una sola vez por ambiente)

1. **ASP.NET Core Hosting Bundle** de .NET 10.
2. App pool con *.NET CLR version: No Managed Code*.
3. Sitio apuntando a `SitePath`, con su binding y certificado.
4. **Variables de entorno en el app pool**, no en `web.config`, porque `dotnet publish` lo regenera en cada despliegue:

```powershell
$pool = 'AuraStay-UAT'
$vars = @{
  'ASPNETCORE_ENVIRONMENT'      = 'UAT'
  'DOTNET_ENVIRONMENT'          = 'UAT'
  'ConnectionStrings__AuraStay' = '<cadena de UAT>'
  'DataProtection__KeysPath'    = 'D:\aurastay-data\keys-UAT'
}
foreach ($k in $vars.Keys) {
  & "$env:windir\system32\inetsrv\appcmd.exe" set config -section:system.applicationHost/applicationPools `
    "/+`"[name='$pool'].environmentVariables.[name='$k',value='$($vars[$k])']`"" /commit:apphost
}
```

5. **Claves de Data Protection fuera del sitio.** Se protegen con DPAPI de la máquina: si se pierden o se cambia de servidor, se cierran todas las sesiones y lo protegido deja de leerse. Hay que respaldarlas.
6. Permiso de escritura de la identidad del app pool sobre la carpeta de claves.

## Volver atrás

Volver a una versión anterior de los archivos **no revierte una migración**:

1. *Pipelines →* el run del tag anterior *→ Rerun* de la etapa de despliegue. Redespliega su artefacto, que se conserva con el run.
2. Si la migración nueva no es compatible con el código anterior, restaurar el `.bak` que hizo el paso 2 del despliegue fallido.

Conviene subir la retención de los runs con tag: *Project settings → Pipelines → Settings → Retention*, o *Retain* en cada run de versión.

## Decisiones abiertas

- **IIS o servicio de Windows.** La plantilla asume IIS. Con servicio de Windows, los pasos 3 y 6 pasan a `Stop-Service` y `Start-Service`, y hace falta `UseWindowsService()` en `Program.cs`.
- **Despliegue automático a dev.** No hay: dev es la máquina de desarrollo. Si se quiere, se añade otra llamada a la plantilla para `refs/heads/develop`.
- **Cobertura de código.** Se puede añadir `coverlet.collector` a las pruebas y `--collect "XPlat Code Coverage"` en el paso de pruebas.
- **Más de una instancia.** El chat distribuye eventos en memoria de un solo proceso. Escalar necesita Redis o Azure SignalR, y claves de Data Protection compartidas.
