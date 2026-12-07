# CI/CD y versionado con GitHub Actions

El código vive en GitHub (`devjara/aura-stay`, privado) y el CI/CD corre en **GitHub Actions**. Azure DevOps queda para más adelante, cuando haya equipo: ver [Migrar a Azure DevOps](#migrar-a-azure-devops-más-adelante).

| Archivo | Para qué |
|---|---|
| [`.github/workflows/ci-cd.yml`](../.github/workflows/ci-cd.yml) | El workflow: disparadores, CI, release y qué despliegues entran |
| [`.github/workflows/deploy-service.yml`](../.github/workflows/deploy-service.yml) | Despliegue como **servicio de Windows** (UAT, en el PC de desarrollo) |
| [`.github/workflows/deploy-iis.yml`](../.github/workflows/deploy-iis.yml) | Despliegue a **IIS** (producción, cuando exista el servidor) |
| [`.github/scripts/Resolve-Version.ps1`](../.github/scripts/Resolve-Version.ps1) | Calcula y valida la versión de cada run |
| [`.github/scripts/Initialize-UatHost.ps1`](../.github/scripts/Initialize-UatHost.ps1) | Prepara una sola vez la máquina de UAT |
| [`Directory.Build.props`](../Directory.Build.props) | **Fuente única de la versión** (`VersionPrefix`) |
| [`global.json`](../global.json) | Fija el SDK de .NET 10 |
| [`CHANGELOG.md`](../CHANGELOG.md) | Qué cambia en cada versión; de aquí salen las notas de cada release |

## Ramas y ambientes

| Rama | Ambiente | Cómo entra el código | Qué hace el workflow |
|---|---|---|---|
| `feature/<tema>` | — | Commits del trabajo | CI |
| **`develop`** | **dev** (tu entorno con `dotnet run`) | **PR desde `feature/*`** | CI y artefacto `X.Y.Z-dev.N` |
| **`uat`** | **UAT** (servicio de Windows en el PC, `localhost:5162`, base `AuraStay_UAT`) | **Cherry-pick** desde `develop` de lo que va en la versión | CI, artefacto `X.Y.Z-uat.N` y **despliegue a UAT** |
| `main` | producción (todavía no existe) | PR desde `uat` cuando UAT acepta | CI |
| Tag `vX.Y.Z` | — | Sobre `uat` o `main`, cuando la versión está aceptada | Release en GitHub y, si está activado, producción |

```
feature/a ─PR─┐
feature/b ─PR─┼─► develop ──cherry-pick (lo que va en la versión)──► uat ──► despliega UAT
feature/c ─PR─┘                                                     │
                                                       aceptada ────┴──► tag vX.Y.Z ─► Release
                                                                        └──► PR a main (producción)
```

**Por qué cherry-pick:** en `develop` se acumula trabajo que no siempre va en la siguiente versión. A `uat` solo pasa lo elegido, y UAT siempre tiene exactamente lo que se va a aceptar.

**Para que el cherry-pick sea limpio, las PR a `develop` se fusionan con *Squash and merge***: cada PR queda como **un solo commit** en `develop`, y lo que se pasa a `uat` es ese commit.

## Día a día

### Trabajo nuevo

```bash
git switch develop && git pull
git switch -c feature/reservas-grupales
# ... commits ...
git push -u origin feature/reservas-grupales
```

En GitHub: PR de `feature/reservas-grupales` a **`develop`**. Con el check en verde, **Squash and merge**.

### Pasar cambios a UAT

1. En `develop`, mira los commits que van en la versión, uno por PR:

   ```bash
   git switch develop && git pull
   git log --oneline -15
   ```

2. Pásalos a `uat`, **en el mismo orden en que entraron en `develop`** (del más antiguo al más nuevo):

   ```bash
   git switch uat && git pull
   git cherry-pick -x a1b2c3d e4f5a6b
   git push origin uat
   ```

   `-x` añade al mensaje *(cherry picked from commit …)*: así se sabe de qué commit de `develop` viene cada uno.

3. El push a `uat` lanza el CI y, si pasa, **despliega UAT**. El resultado se ve en *Actions*. La versión instalada está en `C:\AuraStay\uat\app\version.txt`.

Si un cherry-pick da conflicto: resolverlo, `git add` y `git cherry-pick --continue`. Para abandonarlo: `git cherry-pick --abort`. Un conflicto suele significar que falta en `uat` un commit anterior del que depende este: pásalo primero.

**Alternativa con revisión:** en vez de hacer push directo a `uat`, cherry-pick en una rama `release/0.3.0` sacada de `uat` y PR a `uat`. El CI corre en la PR y el despliegue ocurre al fusionarla.

### Cerrar una versión

Cuando UAT la acepta:

1. En `develop` (en una PR): subir `VersionPrefix` en `Directory.Build.props` y mover lo de «Sin publicar» del CHANGELOG a `## [0.3.0] - AAAA-MM-DD`. Pasar ese commit a `uat` con cherry-pick, como cualquier otro.
2. Sobre `uat`: `git tag -a v0.3.0 -m "AuraStay 0.3.0"` y `git push origin v0.3.0`. El workflow crea la **Release** con las notas del CHANGELOG.
3. En `develop`, subir `VersionPrefix` a la siguiente (`0.4.0`), para que los builds de desarrollo no se llamen como la versión publicada.
4. Cuando exista producción: PR de `uat` a `main`.

## Versionado

AuraStay usa [SemVer](https://semver.org/lang/es/) (`MAJOR.MINOR.PATCH`). Los criterios para subir cada número están al principio del [CHANGELOG](../CHANGELOG.md).

`VersionPrefix` en `Directory.Build.props` es la versión **que se está preparando**. El workflow le añade un sufijo:

| Origen | Versión | Ejemplo |
|---|---|---|
| Pull request | `X.Y.Z-pr.<PR>.<run>` | `0.2.0-pr.12.48` |
| `feature/**`, `hotfix/**`, `release/**` | `X.Y.Z-ci.<rama>.<run>` | `0.2.0-ci.feature-chat.49` |
| `develop` | `X.Y.Z-dev.<run>` | `0.2.0-dev.50` |
| `uat` | `X.Y.Z-uat.<run>` | `0.2.0-uat.51` |
| `main` | `X.Y.Z-main.<run>` | `0.2.0-main.52` |
| Tag `vX.Y.Z-rc.N` | `X.Y.Z-rc.N` | `0.2.0-rc.1` |
| Tag `vX.Y.Z` | `X.Y.Z` | `0.2.0` |

La versión aparece en el resumen del run, queda **dentro del `.dll`** (`ProductVersion`, por ejemplo `0.2.0-uat.51+<commit>`), da nombre al artefacto y se copia como `version.txt` junto a la app instalada.

**El workflow falla** si un tag no tiene la forma `vX.Y.Z[-sufijo]`, si no coincide con `VersionPrefix`, o si un tag final no tiene su sección en el CHANGELOG.

## Qué pasa en cada caso

| Evento | Compilar y probar | Artefacto | Release | Despliegue |
|---|---|---|---|---|
| PR a `develop`, `uat` o `main` | Sí | No (ahorra minutos) | No | No |
| Push a `develop`, `main`, `feature/**`… | Sí | Sí, 7 días | No | No |
| **Push a `uat`** | Sí | Sí, 7 días | No | **UAT**, si `DEPLOY_UAT` = `true` |
| Tag `vX.Y.Z-rc.N` | Sí | Sí, 90 días | *Pre-release* | No |
| Tag `vX.Y.Z` | Sí | Sí, 90 días | Sí | Producción, si `DEPLOY_PRODUCTION` = `true` |

El despliegue solo ocurre si el CI pasa: con una prueba en rojo, UAT no se toca.

## Minutos

Repositorio privado y plan gratuito: **2 000 minutos al mes**, y **los de Windows cuentan el doble**. Para no gastarlos de más: las PR no empaquetan; NuGet va en caché; la release corre en Linux; y los despliegues corren en tu runner, que no consume minutos de GitHub. El consumo se ve en *Settings → Billing and plans*.

## Configurar en GitHub

### 1. Proteger las ramas

*Settings → Rules → Rulesets → New branch ruleset* para `develop`, `uat` y `main`:

- **Require a pull request before merging** en `develop` y `main`. En `uat` no, si los cherry-picks se suben con push directo.
- **Require status checks to pass**: **`Versionar, compilar y probar`**.
- **Block force pushes** y **Restrict deletions** en las tres.

*Settings → General → Pull Requests*: dejar activado **Allow squash merging**, que es el que se usa hacia `develop`.

Con el plan gratuito en un repositorio privado, GitHub puede limitar los rulesets. Si no se aplican, la regla es manual: nada de push directo a `develop` ni a `main`.

### 2. Proteger los tags de versión

*Settings → Rules → Rulesets → New tag ruleset*, patrón `v*`, con *Restrict creations*, *updates* y *deletions*. Solo quien publica crea versiones.

## Preparar UAT en el PC (una sola vez)

UAT corre como **servicio de Windows** (`AuraStay-UAT`) en tu PC: `http://localhost:5162`, base `AuraStay_UAT`, instalado en `C:\AuraStay\uat\app` y con las claves en `C:\AuraStay\uat\keys`. Ya no hace falta `dotnet run --launch-profile uat` para UAT: ese perfil queda para depurar.

### 1. Preparar la máquina

En PowerShell **como administrador**, desde la carpeta del repositorio:

```powershell
powershell -ExecutionPolicy Bypass -File .github\scripts\Initialize-UatHost.ps1
```

Hace cuatro cosas, y se puede repetir sin riesgo:

1. Crea `C:\AuraStay\uat\app`, `C:\AuraStay\uat\keys` y `C:\AuraStay\backups\uat`.
2. Copia las claves de Data Protection de UAT que ya existen (`src/AuraStay.Web/App_Data/keys-UAT`). Así las sesiones y lo protegido siguen siendo legibles.
3. Da permiso a SQL Server para escribir los respaldos en `C:\AuraStay\backups\uat`.
4. Hace a `NT AUTHORITY\SYSTEM` `db_owner` de `AuraStay_UAT`. Es la cuenta con la que corren el runner y el servicio.

### 2. Instalar el runner de GitHub

*Settings → Actions → Runners → New self-hosted runner → Windows x64*. En PowerShell **como administrador**:

1. Crea `C:\actions-runner` y ejecuta ahí los comandos de *Download* que muestra GitHub.
2. Configura con el comando de *Configure* que muestra GitHub, añadiéndole estas opciones:

   ```powershell
   .\config.cmd --url https://github.com/devjara/aura-stay --token <TOKEN> `
     --name aurastay-pc --labels aurastay-uat `
     --runasservice --windowslogonaccount "NT AUTHORITY\SYSTEM"
   ```

   `aurastay-uat` es la etiqueta con la que el workflow encuentra este runner. Corre como `SYSTEM` porque tiene que crear y reiniciar el servicio de Windows.
3. En *Settings → Actions → Runners*, el runner debe aparecer **Idle**.

### 3. Secret y variables

*Settings → Secrets and variables → Actions*:

| Tipo | Nombre | Valor |
|---|---|---|
| Secret | `UAT_CONNECTION` | `Server=localhost;Database=AuraStay_UAT;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true` |
| Variable | `DEPLOY_UAT` | `true` |
| Variable | `UAT_SERVICE_NAME` | `AuraStay-UAT` |
| Variable | `UAT_INSTALL_PATH` | `C:\AuraStay\uat` |
| Variable | `UAT_URLS` | `http://localhost:5162` |
| Variable | `UAT_BACKUP_PATH` | `C:\AuraStay\backups\uat` |

### 4. Primer despliegue

1. **Detener el UAT que corre con `dotnet run --launch-profile uat`**: el servicio usa el mismo puerto.
2. Hacer push a `uat` (o *Actions → CI/CD → Run workflow → uat*).
3. El despliegue crea el servicio la primera vez. A partir de ahí, arranca solo con Windows y se reinicia si se cae.

## Qué hace el despliegue a UAT

[`deploy-service.yml`](../.github/workflows/deploy-service.yml), con el artefacto que probó el CI, sin recompilar:

1. **Comprueba** las variables y que la conexión apunta a `AuraStay_UAT`. Si no, cancela.
2. **Respalda** la base (`COPY_ONLY`) en `UAT_BACKUP_PATH`, con la versión en el nombre del fichero.
3. **Detiene** el servicio.
4. Aplica las migraciones con `efbundle.exe`, **una sola vez**. Si fallan, el servicio queda detenido y el respaldo está hecho.
5. Copia la versión a `C:\AuraStay\uat\app` con `robocopy /MIR`. Las claves viven aparte, en `keys`.
6. Crea el servicio si no existe, le pone sus variables de entorno (ambiente `UAT`, URL, conexión y carpeta de claves) y lo **arranca**.
7. **Prueba de humo:** `/login`, `/_framework/blazor.web.js` y `/assets/css/aurastay.css` tienen que responder 200.

Nunca hay dos despliegues a la vez sobre UAT. **Nunca usa `--seed`, `--setup` ni `EnsureDeleted`.**

Comandos útiles:

```powershell
Get-Service AuraStay-UAT
Restart-Service AuraStay-UAT
Get-Content C:\AuraStay\uat\app\version.txt
Get-ChildItem C:\AuraStay\backups\uat | Sort-Object LastWriteTime -Descending | Select-Object -First 5
```

## Producción (cuando exista el servidor)

Se despliega con un tag final `vX.Y.Z` y la variable `DEPLOY_PRODUCTION` = `true`, por IIS, con [`deploy-iis.yml`](../.github/workflows/deploy-iis.yml). Necesita un runner con la etiqueta `aurastay-prod` en el servidor, el secret `PROD_CONNECTION` y las variables `PROD_SITE_PATH`, `PROD_APP_POOL`, `PROD_BASE_URL`, `PROD_BACKUP_PATH` y `PROD_DATABASE_NAME`.

Montaje de IIS (una vez): Hosting Bundle de .NET 10; app pool con *No Managed Code*; y las variables de entorno **en el app pool**, no en `web.config`, porque `dotnet publish` lo regenera:

```powershell
$pool = 'AuraStay'
$vars = @{
  'ASPNETCORE_ENVIRONMENT'      = 'Production'
  'ConnectionStrings__AuraStay' = '<cadena de producción>'
  'DataProtection__KeysPath'    = 'D:\aurastay-data\keys'
}
foreach ($k in $vars.Keys) {
  & "$env:windir\system32\inetsrv\appcmd.exe" set config -section:system.applicationHost/applicationPools `
    "/+`"[name='$pool'].environmentVariables.[name='$k',value='$($vars[$k])']`"" /commit:apphost
}
```

Si producción también fuera un servicio de Windows, se reutiliza `deploy-service.yml` en lugar de `deploy-iis.yml`.

## Problemas conocidos

| Síntoma | Causa | Solución |
|---|---|---|
| *«No se puede cargar el archivo …\_temp\….ps1 porque la ejecución de scripts está deshabilitada»* | El PC tiene la política de ejecución *Restricted* | Los pasos del runner propio usan `powershell -ExecutionPolicy Bypass`. No hace falta cambiar la política de la máquina |
| *«Palabra clave no admitida: '﻿server'»* al respaldar | El secret de la conexión empieza por un BOM invisible: Windows PowerShell 5.1 lo añade al pasar texto por tubería (`… \| gh secret set`) | Crear los secretos con `gh secret set NOMBRE --body '…'`, nunca con tubería |
| `HTTP 403: Resource not accessible by personal access token` | Al token *fine-grained* le falta un permiso | Editar el token (no hace falta regenerarlo) y poner en *Read and write*: **Administration** (runner y rulesets), **Secrets**, **Variables**, **Actions** (lanzar y relanzar runs), **Contents** y **Pull requests** |
| El servicio no arranca: puerto ocupado | Sigue corriendo el UAT de `dotnet run --launch-profile uat` | Detenerlo; el UAT real es el servicio |

## Volver atrás

- **Código:** en `uat`, `git revert <commit>` y push. O *Actions →* el run de la versión anterior *→ Re-run jobs*: vuelve a desplegar su artefacto mientras exista (7 días en ramas, 90 en tags).
- **Base:** volver atrás los archivos **no revierte una migración**. Si la migración nueva no es compatible con el código anterior, restaurar el `.bak` del despliegue fallido.
- **Claves:** `C:\AuraStay\uat\keys` no lo toca ningún despliegue. Están protegidas con DPAPI de la máquina, así que hay que respaldarlas si se cambia de PC.

## Decisiones abiertas

- **Despliegue automático de dev.** No hay: dev es tu entorno de trabajo.
- **Cobertura de código.** Se puede añadir `coverlet.collector` y `--collect "XPlat Code Coverage"`.
- **Más de una instancia.** El chat distribuye eventos en memoria de un solo proceso. Escalar necesita Redis o Azure SignalR, y claves compartidas.

## Migrar a Azure DevOps más adelante

Cuando haya equipo, lo que se reutiliza tal cual es `Directory.Build.props`, `global.json`, `CHANGELOG.md`, el flujo de ramas y los pasos de despliegue. `Resolve-Version.ps1` necesita otra salida (`##vso[...]` en lugar de `$GITHUB_OUTPUT`). Una organización nueva de Azure DevOps no trae minutos gratis en los agentes de Microsoft: hay que pedirlos en <https://aka.ms/azpipelines-parallelism-request> o usar un agente propio. La primera versión del pipeline para Azure está en el historial, en el commit `60fee8a`.
