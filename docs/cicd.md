# CI/CD y versionado con GitHub Actions

> El paso a paso del día a día (PR, probar en dev, cherry-pick a UAT) está en [Flujo de trabajo](dev-uat-workflow.md). Este documento explica las piezas.

El código vive en GitHub (`devjara/aura-stay`, privado) y el CI/CD corre en **GitHub Actions**. Azure DevOps queda para más adelante, cuando haya equipo: ver [Migrar a Azure DevOps](#migrar-a-azure-devops-más-adelante).

| Archivo | Para qué |
|---|---|
| [`.github/workflows/ci-cd.yml`](../.github/workflows/ci-cd.yml) | El workflow: disparadores, CI, release y qué despliegues entran |
| [`.github/workflows/deploy-service.yml`](../.github/workflows/deploy-service.yml) | Despliegue como **servicio de Windows** (dev y UAT, en el PC de desarrollo) |
| [`.github/workflows/deploy-iis.yml`](../.github/workflows/deploy-iis.yml) | Despliegue a **IIS** (producción, cuando exista el servidor) |
| [`.github/scripts/Resolve-Version.ps1`](../.github/scripts/Resolve-Version.ps1) | Calcula y valida la versión de cada run |
| [`.github/scripts/Initialize-ServiceHost.ps1`](../.github/scripts/Initialize-ServiceHost.ps1) | Prepara una sola vez la máquina para un ambiente (`-Target DEV` o `-Target UAT`) |
| [`Directory.Build.props`](../Directory.Build.props) | **Fuente única de la versión** (`VersionPrefix`) |
| [`global.json`](../global.json) | Fija el SDK de .NET 10 |
| [`CHANGELOG.md`](../CHANGELOG.md) | Qué cambia en cada versión; de aquí salen las notas de cada release |

## Ramas y ambientes

| Rama | Ambiente | Cómo entra el código | Qué hace el workflow |
|---|---|---|---|
| `feature/<tema>` | — | Commits del trabajo | CI |
| **`develop`** | **dev** (servicio `AuraStay-DEV` en el PC, `localhost:5152`, base `AuraStay`) | **PR desde `feature/*`** | CI, artefacto `X.Y.Z-dev.N` y **despliegue a dev** |
| **`uat`** | **UAT** (servicio `AuraStay-UAT` en el PC, `localhost:5162`, base `AuraStay_UAT`) | **Cherry-pick** desde `develop` de lo que **ya se probó en dev** | CI, artefacto `X.Y.Z-uat.N` y **despliegue a UAT** |
| `main` | producción (todavía no existe) | PR desde `uat` cuando UAT acepta | CI |
| Tag `vX.Y.Z` | — | Sobre `uat` o `main`, cuando la versión está aceptada | Release en GitHub y, si está activado, producción |

```
feature/a ─PR─┐
feature/b ─PR─┼─► develop ──► despliega DEV ──► se prueban TODOS los casos de uso
feature/c ─PR─┘                                         │
                                       funciona y probado ──cherry-pick──► uat ──► despliega UAT
                                                                             │
                                                         aceptada ───────────┴──► tag vX.Y.Z ─► Release
                                                                                 └──► PR a main (producción)
```

**El día a día es `develop`.** Cada PR fusionada se instala sola en dev, y ahí se prueba. **A `uat` no pasa todo**: solo lo que ya funciona en dev y está probado con todos sus casos de uso (los de [`docs/modules`](modules/README.md)). Lo que está a medias o sin probar se queda en `develop` el tiempo que haga falta.

**Por qué cherry-pick:** en `develop` conviven cosas terminadas y cosas a medias. A `uat` solo pasa lo elegido, y UAT siempre tiene exactamente lo que se va a aceptar.

**Para que el cherry-pick sea limpio, las PR a `develop` se fusionan con *Squash and merge***: cada PR queda como **un solo commit** en `develop`, y lo que se pasa a `uat` es ese commit.

## Día a día

### Trabajo nuevo

```bash
git switch develop && git pull
git switch -c feature/reservas-grupales
# ... commits ...
git push -u origin feature/reservas-grupales
```

En GitHub: PR de `feature/reservas-grupales` a **`develop`**. Con el check en verde, **Squash and merge**. Unos minutos después está instalado en **dev**, en `http://localhost:5152`, y su versión en `C:\AuraStay\dev\app\version.txt`.

Para depurar con el depurador, `dotnet run --launch-profile http` corre en **`http://localhost:5153`**, contra la misma base de dev. El 5152 es del servicio.

### Probar en dev

Antes de pensar en UAT, en `http://localhost:5152`:

- recorrer los casos de uso del módulo en su documento de [`docs/modules`](modules/README.md);
- probar también lo que podría haberse roto alrededor (permisos, otras pantallas que usan los mismos datos);
- si algo falla: arreglarlo en otra `feature/*` → PR a `develop` → se vuelve a instalar en dev → se vuelve a probar.

Solo cuando todo eso pasa, el cambio está listo para UAT.

### Pasar a UAT lo que ya está probado

1. En `develop`, localiza los commits probados (uno por PR) y **solo esos**:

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
| **Push a `develop`** (al fusionar una PR) | Sí | Sí, 7 días | No | **dev**, si `DEPLOY_DEV` = `true` |
| **Push a `uat`** (cherry-pick) | Sí | Sí, 7 días | No | **UAT**, si `DEPLOY_UAT` = `true` |
| Push a `main`, `feature/**`… | Sí | Sí, 7 días | No | No |
| Tag `vX.Y.Z-rc.N` | Sí | Sí, 90 días | *Pre-release* | No |
| Tag `vX.Y.Z` | Sí | Sí, 90 días | Sí | Producción, si `DEPLOY_PRODUCTION` = `true` |

El despliegue solo ocurre si el CI pasa: con una prueba en rojo, ni dev ni UAT se tocan.

## Minutos

Repositorio privado y plan gratuito: **2 000 minutos al mes**, y **los de Windows cuentan el doble**. Para no gastarlos de más: las PR no empaquetan; NuGet va en caché; la release corre en Linux; y los despliegues corren en tu runner, que no consume minutos de GitHub. El consumo se ve en *Settings → Billing and plans*.

## Configurar en GitHub

### Protección de ramas y tags (activa)

Rulesets creados el 7 de diciembre de 2026. GitHub los aplica aunque el repositorio sea privado y gratuito:

| Ruleset | Reglas |
|---|---|
| `develop y main: PR con CI en verde` | Solo por PR; check **`Versionar, compilar y probar`** obligatorio; 0 aprobaciones (una sola persona); no se pueden borrar ni reescribir |
| `uat: sin borrar ni reescribir historia` | Push directo permitido (cherry-picks); no se puede borrar ni reescribir |
| `tags v*: no se mueven ni se borran` | Un tag de versión no se puede mover, actualizar ni borrar |

Se gestionan en *Settings → Rules → Rulesets*. Las PR hacia `develop` se fusionan con **Squash and merge**.

## Los dos ambientes en el PC

| | dev | UAT |
|---|---|---|
| Servicio de Windows | `AuraStay-DEV` | `AuraStay-UAT` |
| URL | `http://localhost:5152` | `http://localhost:5162` |
| Base | `AuraStay` | `AuraStay_UAT` |
| Ambiente de ASP.NET Core | `Development` | `UAT` |
| Instalado en | `C:\AuraStay\dev\app` | `C:\AuraStay\uat\app` |
| Claves | `C:\AuraStay\dev\keys` | `C:\AuraStay\uat\keys` |
| Respaldos (se guardan los 10 últimos) | `C:\AuraStay\backups\dev` | `C:\AuraStay\backups\uat` |
| Lo despliega | Push a `develop` | Push a `uat` |

Los dos los despliega el mismo runner, `aurastay-pc`, que tiene las etiquetas `aurastay-dev` y `aurastay-uat`. Para depurar con `dotnet run`, el perfil `http` usa el **5153** y el perfil `uat` el 5162, que choca con el servicio de UAT, así que hay que pararlo antes.

## Preparar un ambiente en el PC (una sola vez)

Ya hecho para dev y para UAT. Esto sirve para rehacerlo o para otra máquina.

### 1. Preparar la máquina

En PowerShell **como administrador**, desde la carpeta del repositorio:

```powershell
powershell -ExecutionPolicy Bypass -File .github\scripts\Initialize-ServiceHost.ps1 -Target DEV
powershell -ExecutionPolicy Bypass -File .github\scripts\Initialize-ServiceHost.ps1 -Target UAT
```

Hace cuatro cosas por ambiente, y se puede repetir sin riesgo:

1. Crea `C:\AuraStay\<dev|uat>\app`, `…\keys` y `C:\AuraStay\backups\<dev|uat>`.
2. Copia las claves de Data Protection que ya existen (`App_Data/keys` o `App_Data/keys-UAT`), para que las sesiones y lo protegido sigan siendo legibles.
3. Da permiso a SQL Server para escribir los respaldos.
4. Hace a `NT AUTHORITY\SYSTEM` `db_owner` de la base. Es la cuenta del runner y de los servicios.

### 2. Runner de GitHub

*Settings → Actions → Runners → New self-hosted runner → Windows x64*. En PowerShell **como administrador**, en `C:\actions-runner`, los comandos de *Download* y después:

```powershell
.\config.cmd --url https://github.com/devjara/aura-stay --token <TOKEN> `
  --name aurastay-pc --labels "aurastay-dev,aurastay-uat" `
  --runasservice --windowslogonaccount "NT AUTHORITY\SYSTEM"
```

Corre como `SYSTEM` porque tiene que crear y reiniciar los servicios de Windows. Debe aparecer **Idle** en *Settings → Actions → Runners*.

### 3. Secrets y variables

*Settings → Secrets and variables → Actions*. Los secretos, con `gh secret set NOMBRE --body '…'` o desde la web, **nunca con tubería** (ver [Problemas conocidos](#problemas-conocidos)).

| Tipo | dev | UAT |
|---|---|---|
| Secret de conexión | `DEV_CONNECTION` = `Server=localhost;Database=AuraStay;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true` | `UAT_CONNECTION` = lo mismo con `Database=AuraStay_UAT` |
| Activar | `DEPLOY_DEV` = `true` | `DEPLOY_UAT` = `true` |
| Servicio | `DEV_SERVICE_NAME` = `AuraStay-DEV` | `UAT_SERVICE_NAME` = `AuraStay-UAT` |
| Carpeta | `DEV_INSTALL_PATH` = `C:\AuraStay\dev` | `UAT_INSTALL_PATH` = `C:\AuraStay\uat` |
| URL | `DEV_URLS` = `http://localhost:5152` | `UAT_URLS` = `http://localhost:5162` |
| Respaldos | `DEV_BACKUP_PATH` = `C:\AuraStay\backups\dev` | `UAT_BACKUP_PATH` = `C:\AuraStay\backups\uat` |

Poner `DEPLOY_DEV` o `DEPLOY_UAT` a `false` apaga ese despliegue sin tocar el YAML.

### 4. Primer despliegue

Si había un `dotnet run` ocupando el puerto, se detiene. El primer push a la rama crea el servicio, y desde ahí arranca solo con Windows y se reinicia si se cae.

## Qué hace un despliegue

[`deploy-service.yml`](../.github/workflows/deploy-service.yml), con el artefacto que probó el CI, sin recompilar. Igual para dev y para UAT:

1. **Comprueba** las variables y que la conexión apunta a la base de ese ambiente. Si no, cancela.
2. **Respalda** la base (`COPY_ONLY`), con la versión en el nombre del fichero, y borra los respaldos más antiguos que los 10 últimos.
3. **Detiene** el servicio.
4. Aplica las migraciones con `efbundle.exe`, **una sola vez**. Si fallan, el servicio queda detenido y el respaldo está hecho.
5. Copia la versión a `…\app` con `robocopy /MIR`. Las claves viven aparte, en `keys`.
6. Crea el servicio si no existe, le pone sus variables de entorno (ambiente, URL, conexión y carpeta de claves) y lo **arranca**.
7. **Prueba de humo:** `/login`, `/_framework/blazor.web.js` y `/assets/css/aurastay.css` tienen que responder 200.

Nunca hay dos despliegues a la vez sobre el mismo ambiente. **Nunca usa `--seed`, `--setup` ni `EnsureDeleted`.**

Comandos útiles:

```powershell
Get-Service AuraStay-DEV, AuraStay-UAT
Restart-Service AuraStay-DEV
Get-Content C:\AuraStay\dev\app\version.txt, C:\AuraStay\uat\app\version.txt -TotalCount 1
Get-ChildItem C:\AuraStay\backups\dev | Sort-Object LastWriteTime -Descending | Select-Object -First 5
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
| El servicio no arranca: puerto ocupado | Hay un `dotnet run` en el 5152 o el 5162 (por ejemplo, el perfil `uat`) | Detenerlo. Los ambientes de verdad son los servicios; para depurar, el perfil `http` usa el 5153 |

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
