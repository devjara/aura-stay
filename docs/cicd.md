# CI/CD y versionado con GitHub Actions

El código vive en GitHub (`devjara/aura-stay`, privado) y el CI/CD corre en **GitHub Actions**. Azure DevOps queda para más adelante, cuando haya equipo: ver [Migrar a Azure DevOps](#migrar-a-azure-devops-más-adelante).

| Archivo | Para qué |
|---|---|
| [`.github/workflows/ci-cd.yml`](../.github/workflows/ci-cd.yml) | El workflow: disparadores, CI, release y qué despliegues entran |
| [`.github/workflows/deploy-iis.yml`](../.github/workflows/deploy-iis.yml) | El despliegue a IIS, reutilizable para UAT y producción |
| [`.github/scripts/Resolve-Version.ps1`](../.github/scripts/Resolve-Version.ps1) | Calcula y valida la versión de cada run |
| [`Directory.Build.props`](../Directory.Build.props) | **Fuente única de la versión** (`VersionPrefix`) para todos los proyectos |
| [`global.json`](../global.json) | Fija el SDK de .NET 10 para que CI y las máquinas locales compilen igual |
| [`CHANGELOG.md`](../CHANGELOG.md) | Qué cambia en cada versión; de aquí salen las notas de cada release |

El orden de entrega sigue lo descrito en [la guía de ambientes](environments.md).

## Qué pasa en cada caso

| Evento | Compilar y probar | Artefacto | Release en GitHub | Despliegue |
|---|---|---|---|---|
| Pull request a `develop` o `main` | Sí | No (ahorra minutos) | No | No |
| Push a `develop`, `main`, `feature/**`, `hotfix/**`, `release/**` | Sí | Sí, 7 días | No | No |
| Tag `vX.Y.Z-rc.N` | Sí | Sí, 90 días | Sí, como *pre-release* | UAT, si `DEPLOY_UAT` está activo |
| Tag `vX.Y.Z` | Sí | Sí, 90 días | Sí | UAT y, si `DEPLOY_PRODUCTION` está activo, producción |
| *Run workflow* a mano | Sí | Sí | Solo en un tag | Solo en un tag |

Si llegan varios pushes seguidos a la misma rama, se encolan. En una PR, un push nuevo cancela el run anterior.

## Minutos

El repositorio es privado y está en el plan gratuito: **2 000 minutos al mes**. **Los minutos de Windows cuentan el doble.** Para no gastarlos de más:

- las PR solo compilan y prueban, sin `publish` ni bundle;
- los paquetes NuGet se guardan en caché entre runs;
- la release corre en Linux, que cuenta uno a uno;
- los despliegues corren en un runner propio, que no consume minutos de GitHub.

El consumo se ve en *Settings → Billing and plans* de la cuenta. Revisar las condiciones actuales de GitHub para runners propios en repositorios privados.

## Versionado

AuraStay usa [SemVer](https://semver.org/lang/es/) (`MAJOR.MINOR.PATCH`). Los criterios para subir cada número están al principio del [CHANGELOG](../CHANGELOG.md).

`VersionPrefix` en `Directory.Build.props` es la versión **que se está preparando**. El workflow le añade un sufijo según de dónde venga el run:

| Origen | Versión resultante | Ejemplo |
|---|---|---|
| Pull request | `X.Y.Z-pr.<PR>.<run>` | `0.2.0-pr.12.48` |
| `feature/**`, `hotfix/**`, `release/**` | `X.Y.Z-ci.<rama>.<run>` | `0.2.0-ci.feature-chat.49` |
| `develop` | `X.Y.Z-dev.<run>` | `0.2.0-dev.50` |
| `main` | `X.Y.Z-main.<run>` | `0.2.0-main.51` |
| Tag `vX.Y.Z-rc.N` | `X.Y.Z-rc.N` | `0.2.0-rc.1` |
| Tag `vX.Y.Z` | `X.Y.Z` | `0.2.0` |

Esa versión:

- aparece en el **título del paso de compilación** y en el **resumen del run**;
- queda **dentro del `.dll`** (`ProductVersion`, por ejemplo `0.2.0-dev.50+<commit>`, y `FileVersion` `0.2.0.0`);
- da nombre al artefacto (`aurastay-0.2.0-dev.50`) y viaja en `version.txt`, con commit, rama, run y fecha, que se copia al sitio desplegado.

**El workflow falla** si:

- un tag no tiene la forma `vX.Y.Z` o `vX.Y.Z-sufijo`;
- el tag no coincide con `VersionPrefix` (por ejemplo, el tag `v0.3.0` con `0.2.0` en el props);
- un tag final `vX.Y.Z` no tiene su sección `## [X.Y.Z]` en `CHANGELOG.md`.

## Ramas y flujo de trabajo

```
feature/xxx ──PR──► develop ──PR──► main ──tag vX.Y.Z──► Release + UAT ──► producción
                       ▲                     │
hotfix/xxx ────────────┴──────PR─────────────┘
```

- **`feature/<tema>`**: todo trabajo nuevo. CI en cada push.
- **`develop`**: integración. Solo entra por PR con CI en verde.
- **`main`**: lo que está o va a estar en producción. Solo entra por PR desde `develop` o `hotfix/*`.
- **`hotfix/<tema>`**: corrección urgente sobre `main`. Se fusiona a `main` y también a `develop`.
- **Tags**: sobre `main`. Un `-rc` se puede poner sobre `develop` para probar en UAT.

### Sacar una versión

1. En `develop`, en una PR:
   - subir `VersionPrefix` en `Directory.Build.props` (por ejemplo `0.2.0` → `0.3.0`);
   - en `CHANGELOG.md`, mover lo de «Sin publicar» a `## [0.3.0] - AAAA-MM-DD`.
2. *(Opcional)* Probar en UAT antes de cerrar: `git tag v0.3.0-rc.1` y `git push origin v0.3.0-rc.1`.
3. PR de `develop` a `main` y fusionar.
4. Sobre `main`: `git tag -a v0.3.0 -m "AuraStay 0.3.0"` y `git push origin v0.3.0`.
5. El workflow compila, prueba, crea la **Release** con las notas del CHANGELOG y despliega donde esté activado.
6. Subir `VersionPrefix` en `develop` a la siguiente (`0.4.0`) para que los runs de desarrollo no se llamen igual que la versión publicada.

## Configurar en GitHub

### 1. Activar Actions

Basta con que `.github/workflows/ci-cd.yml` esté en el repositorio. El primer push a `develop` lanza el primer run, que se ve en la pestaña **Actions**. Si Actions estuviera desactivado: *Settings → Actions → General → Allow all actions*.

### 2. Proteger las ramas (después del primer run en verde)

*Settings → Rules → Rulesets → New branch ruleset*, uno para `develop` y otro para `main` (o uno con las dos):

- **Require a pull request before merging**.
- **Require status checks to pass**: añadir **`Versionar, compilar y probar`**. Solo aparece en la lista cuando ya ha corrido una vez.
- **Block force pushes** y **Restrict deletions**.

En *Settings → General → Pull Requests*: *Squash* para `feature/* → develop`; *Merge commit* para `develop → main`.

Con el plan gratuito en un repositorio privado, GitHub puede limitar los rulesets o hacer que no se apliquen. Si es así, la disciplina es manual: no hacer push directo a `develop` ni a `main`.

### 3. Proteger los tags de versión

*Settings → Rules → Rulesets → New tag ruleset*, patrón `v*`, con **Restrict creations**, **Restrict updates** y **Restrict deletions**. Solo quien publica crea versiones. **Esto sustituye a la aprobación manual antes de desplegar**: en un repositorio privado gratuito no hay Environments con revisores obligatorios.

### 4. Despliegue a UAT (antes del primer tag)

**Runner propio en el servidor de UAT.** *Settings → Actions → Runners → New self-hosted runner → Windows*. Seguir los comandos que muestra GitHub en el servidor, en una ruta corta (`C:\actions-runner`):

- al configurar, añadir la etiqueta **`aurastay-uat`** (además de `self-hosted` y `windows`, que se ponen solas);
- instalarlo **como servicio**;
- la cuenta del servicio necesita escribir en la carpeta del sitio y en la de respaldos, reciclar el app pool y, en SQL Server, `db_owner` sobre la base y permiso de `BACKUP DATABASE`;
- módulo de PowerShell `SqlServer` (`Install-Module SqlServer`).

Los pasos usan Windows PowerShell 5.1, que viene en Windows.

**Secretos y variables del repositorio.** *Settings → Secrets and variables → Actions*:

| Tipo | Nombre | Ejemplo |
|---|---|---|
| Secret | `UAT_CONNECTION` | `Server=...;Database=AuraStay_UAT;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true` |
| Variable | `DEPLOY_UAT` | `true` (sin ella, los tags crean la release pero no despliegan) |
| Variable | `UAT_SITE_PATH` | `D:\sites\aurastay-uat` |
| Variable | `UAT_APP_POOL` | `AuraStay-UAT` |
| Variable | `UAT_BASE_URL` | `https://uat.ejemplo.local` |
| Variable | `UAT_BACKUP_PATH` | `D:\backups\aurastay-uat` |

La conexión no va nunca en el YAML ni en un `appsettings` del servidor.

### 5. Producción (cuando exista el servidor)

Lo mismo con el prefijo `PROD_`: runner con etiqueta **`aurastay-prod`**, secret `PROD_CONNECTION`, variables `PROD_SITE_PATH`, `PROD_APP_POOL`, `PROD_BASE_URL`, `PROD_BACKUP_PATH` y **`PROD_DATABASE_NAME`**. Se activa con la variable **`DEPLOY_PRODUCTION`** = `true`. Solo despliega tags finales y después de que UAT haya ido bien.

## Qué hace el despliegue

[`deploy-iis.yml`](../.github/workflows/deploy-iis.yml), con el mismo artefacto que probó el CI, sin recompilar:

1. **Comprueba** que están todas las variables y que la conexión apunta a la base esperada. Si no, cancela.
2. **Respalda** la base (`COPY_ONLY`), con la versión en el nombre del fichero.
3. Escribe `app_offline.htm`.
4. Aplica las migraciones con `efbundle.exe`, **una sola vez**. Si fallan, el sitio queda fuera de línea y el respaldo está hecho.
5. `robocopy /MIR`, sin tocar `App_Data`.
6. Quita `app_offline.htm` y recicla el app pool.
7. **Prueba de humo:** `/login`, `/_framework/blazor.web.js` y `/assets/css/aurastay.css` tienen que responder 200.

Nunca se despliegan dos versiones a la vez sobre el mismo ambiente. **Nunca usa `--seed`, `--setup` ni `EnsureDeleted`.** La primera instalación de un ambiente se hace a mano con `--setup`.

## IIS en el servidor (una sola vez por ambiente)

1. **ASP.NET Core Hosting Bundle** de .NET 10.
2. App pool con *.NET CLR version: No Managed Code*.
3. Sitio apuntando a la carpeta del sitio, con su binding y certificado.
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

1. *Actions →* el run del tag anterior *→ Re-run jobs*, o volver a lanzar solo el despliegue. Su artefacto se conserva 90 días.
2. Si la migración nueva no es compatible con el código anterior, restaurar el `.bak` que hizo el paso 2 del despliegue fallido.

## Decisiones abiertas

- **IIS o servicio de Windows.** El despliegue asume IIS. Con servicio de Windows, los pasos 3 y 6 pasan a `Stop-Service` y `Start-Service`, y hace falta `UseWindowsService()` en `Program.cs`.
- **Despliegue automático a dev.** No hay: dev es la máquina de desarrollo.
- **Cobertura de código.** Se puede añadir `coverlet.collector` a las pruebas y `--collect "XPlat Code Coverage"`.
- **Más de una instancia.** El chat distribuye eventos en memoria de un solo proceso. Escalar necesita Redis o Azure SignalR, y claves de Data Protection compartidas.

## Migrar a Azure DevOps más adelante

Cuando haya equipo, lo que se reutiliza tal cual es `Directory.Build.props`, `global.json`, `CHANGELOG.md`, el flujo de ramas y los pasos del despliegue. `Resolve-Version.ps1` necesita otra salida (`##vso[...]` en lugar de `$GITHUB_OUTPUT`). Hay que tener en cuenta que una organización nueva de Azure DevOps no trae minutos gratis en los agentes de Microsoft: hay que pedirlos en <https://aka.ms/azpipelines-parallelism-request> o usar un agente propio. La primera versión del pipeline para Azure está en el historial de git, en el commit `60fee8a`.
