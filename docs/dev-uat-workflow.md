# Flujo de trabajo: PR, dev, cherry-pick y UAT

Guía práctica del día a día. El porqué de cada pieza (versiones, runner, servicios, rulesets) está en [CI/CD y versionado](cicd.md).

## La regla

> **El día a día es `develop`. A `uat` solo pasa lo que ya funciona en dev y está probado con todos sus casos de uso.**

```
feature/x ──PR (squash)──► develop ──► se instala en DEV  (http://localhost:5152)
                                            │
                              se prueban TODOS los casos de uso
                                            │
                        ¿funciona? ──no──► otra feature/* → PR → DEV otra vez
                                            │ sí
                                cherry-pick ─► uat ──► se instala en UAT (http://localhost:5162)
                                                          │
                                          UAT acepta ─────┴──► tag vX.Y.Z ─► Release
```

| Rama | Cómo entra el código | Qué pasa al entrar |
|---|---|---|
| `feature/<tema>` | Tus commits | CI (compilar y 1543 pruebas) |
| `develop` | **Solo por PR**, con el CI en verde, *Squash and merge* | CI + **despliegue a dev** |
| `uat` | **Cherry-pick** de commits de `develop` ya probados | CI + **despliegue a UAT** |
| `main` | PR desde `uat` (cuando exista producción) | CI |

`develop` y `main` están protegidas: un push directo lo rechaza GitHub. `uat` acepta push directo, porque los cherry-picks se suben así.

---

## 1. Empezar un trabajo

```bash
git switch develop
git pull
git switch -c feature/<tema-corto>
```

Nombres en inglés y en minúsculas, separados con guiones: `feature/group-bookings`, `feature/fix-cash-cut-rounding`. Para una corrección urgente de algo que ya está en UAT, ver [Hotfix](#7-hotfix-algo-roto-en-uat).

Trabaja y haz commits pequeños. Antes de subir:

```bash
dotnet build AuraStay.sln
dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj
```

`dotnet test` necesita que no haya un `dotnet run` levantado (bloquea el `.dll`). Los servicios de dev y UAT no molestan: corren desde `C:\AuraStay`.

Para verlo funcionando mientras trabajas: `dotnet run --project src/AuraStay.Web --launch-profile http`, en **`http://localhost:5153`**, contra la base de dev.

## 2. Abrir la PR a `develop`

```bash
git push -u origin feature/<tema-corto>
```

En GitHub, *Compare & pull request*:

- **base: `develop`** ← compare: `feature/<tema-corto>`.
- Título en castellano, que diga **qué cambia para el usuario**: «Reservas: alta de reservas de grupo».
- La descripción viene con una plantilla (`.github/pull_request_template.md`). Rellena sobre todo **«Qué probar en dev»**: es la lista que usarás en el paso 4.

Con la CLI:

```bash
gh pr create --base develop --title "Reservas: alta de reservas de grupo"
```

## 3. Fusionar la PR

1. Espera al check **«Versionar, compilar y probar»** en verde. Si sale en rojo, arregla en la misma rama y haz push: la PR se actualiza sola.
2. **Squash and merge.** Es importante: deja la PR como **un solo commit** en `develop`, que es lo que luego pasarás a `uat` con cherry-pick.
3. Borra la rama (*Delete branch*).

Con la CLI: `gh pr merge <número> --squash --delete-branch`.

Al fusionar, GitHub ejecuta el CI sobre `develop` y, si pasa, **instala la versión en dev**. Tarda entre 5 y 8 minutos. Se sigue en la pestaña *Actions*, en el run del commit fusionado.

## 4. Probar en dev

Comprueba primero que dev tiene tu versión:

```powershell
Get-Content C:\AuraStay\dev\app\version.txt -TotalCount 1     # 0.2.0-dev.<N>
Get-Service AuraStay-DEV                                       # Running
```

Después, en **`http://localhost:5152`**:

- [ ] Los casos de uso del módulo en su documento de [`docs/modules`](modules/README.md), uno por uno.
- [ ] Lo que pusiste en «Qué probar en dev» de la PR.
- [ ] Permisos: un usuario con solo consulta no puede editar; uno sin permiso no ve la pantalla.
- [ ] Lo de alrededor: otras pantallas que leen o escriben los mismos datos.
- [ ] Ancho móvil (390 px) si cambiaste una pantalla.
- [ ] Recargar la página y abrir una segunda sesión: lo guardado sigue ahí.

**Si algo falla:** no se toca `uat`. Nueva `feature/*` desde `develop` → PR → se instala en dev → vuelves a probar. Lo que esté a medias se queda en `develop` el tiempo que haga falta.

**Cuando todo pasa**, anota en la PR (un comentario basta) «Probado en dev `0.2.0-dev.<N>`». Así sabrás qué commits están listos para UAT.

## 5. Pasar a UAT con cherry-pick

### 5.1 Ver qué hay en `develop` que todavía no está en `uat`

```bash
git fetch origin
git cherry -v origin/uat origin/develop
```

- `+ a1b2c3d Reservas: alta de reservas de grupo (#12)` → **todavía no está** en `uat`.
- `- e4f5a6b ...` → ya está (se pasó con cherry-pick, aunque con otro hash).

Cada línea es una PR, por el squash. El número entre paréntesis es el de la PR.

### 5.2 Elegir solo lo probado

De la lista `+`, quédate **solo** con las PR que probaste en el paso 4. Las demás se quedan en `develop`.

**Ojo con las dependencias:** si la PR #14 se apoya en algo que añadió la #12 (una migración, un servicio, una columna), hay que pasar las dos, y la #12 primero.

**Las migraciones van en orden:** si dos PR traen migraciones, pásalas en el orden en que entraron en `develop`.

### 5.3 Hacer el cherry-pick

```bash
git switch uat
git pull
git cherry-pick -x <commit-más-antiguo> <commit-siguiente> ...
```

- **Del más antiguo al más nuevo**, en el orden de `develop`. `git cherry` ya los lista así.
- `-x` añade al mensaje *«(cherry picked from commit …)»*: queda trazado de dónde viene cada uno.

Antes de subir, compila y pasa las pruebas. Es la última red antes de UAT:

```bash
dotnet build AuraStay.sln
dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj
```

### 5.4 Subir

```bash
git push origin uat
git switch develop
```

El push lanza el CI sobre `uat` y, si pasa, **instala en UAT**. Si una prueba falla, **UAT no se toca**.

### 5.5 Si el cherry-pick da conflicto

```
CONFLICT (content): Merge conflict in src/...
```

1. Casi siempre significa que **falta en `uat` un commit anterior** del que depende este. Aborta y pasa primero el que falta:
   ```bash
   git cherry-pick --abort
   ```
2. Si de verdad hay que resolverlo a mano: edita los ficheros, `git add <ficheros>` y `git cherry-pick --continue`.
3. Si no lo ves claro: `git cherry-pick --abort` deja `uat` exactamente como estaba.

### 5.6 Variante con revisión

Si prefieres ver el CI antes de que se despliegue nada:

```bash
git switch -c release/<tema> origin/uat
git cherry-pick -x <commits>
git push -u origin release/<tema>
gh pr create --base uat --title "UAT: <qué pasa>"
```

El CI corre en la PR. El despliegue a UAT ocurre al fusionarla. Aquí usa **Merge** o **Rebase**, no Squash, para conservar un commit por PR original.

## 6. Comprobar UAT

```powershell
Get-Content C:\AuraStay\uat\app\version.txt -TotalCount 1     # 0.2.0-uat.<N>
Get-Service AuraStay-UAT                                       # Running
```

En **`http://localhost:5162`**, el recorrido de aceptación con los datos de UAT. Si UAT lo acepta, la versión queda lista para cerrarse (paso 8).

## 7. Hotfix: algo roto en UAT

1. Arréglalo **en `develop`, como siempre**: `feature/fix-<tema>` → PR → dev → probar.
2. Cherry-pick de ese arreglo a `uat`.

Así el arreglo nunca existe solo en `uat`, y la siguiente versión no lo pierde. Nunca se hacen commits directos en `uat` que no vengan de `develop`.

## 8. Cerrar una versión

Cuando UAT acepta todo lo que va en la versión:

1. **PR a `develop`** con:
   - `VersionPrefix` de `Directory.Build.props` subido (`0.2.0` → `0.3.0`);
   - en `CHANGELOG.md`, lo de «Sin publicar» movido a `## [0.3.0] - AAAA-MM-DD`.
2. Fusiona la PR y **pasa ese commit a `uat`** con cherry-pick, como cualquier otro.
3. Sobre `uat`, el tag:
   ```bash
   git switch uat && git pull
   git tag -a v0.3.0 -m "AuraStay 0.3.0"
   git push origin v0.3.0
   ```
   El workflow crea la **Release** en GitHub con las notas del CHANGELOG. Si el tag no coincide con `VersionPrefix` o falta la sección del CHANGELOG, falla a propósito.
4. Ya en `develop` (otra PR), sube `VersionPrefix` a la siguiente (`0.4.0`), para que dev no se llame igual que la versión publicada.

Los tags `v*` no se pueden mover ni borrar: si uno sale mal, se publica el siguiente (`v0.3.1`).

## 9. Volver atrás

| Qué | Cómo |
|---|---|
| Un cambio en UAT que no debía estar | `git switch uat && git revert <commit> && git push origin uat`. Se redepliega sin él |
| Un cambio en dev | PR a `develop` con `git revert <commit>` |
| La base después de una migración mala | Restaurar el `.bak` más reciente de `C:\AuraStay\backups\<dev\|uat>` (se guardan los 10 últimos) |
| Reinstalar una versión anterior | *Actions →* su run *→ Re-run jobs*, mientras exista su artefacto (7 días en ramas, 90 en tags) |

Revertir el código **no deshace una migración**. Si la migración nueva rompe el código anterior, hay que restaurar el respaldo.

## Chuleta

```bash
# empezar
git switch develop && git pull && git switch -c feature/<tema>

# PR a develop
git push -u origin feature/<tema>
gh pr create --base develop
gh pr merge <n> --squash --delete-branch          # con el check en verde

# ¿qué falta en uat?
git fetch origin && git cherry -v origin/uat origin/develop

# pasar lo probado
git switch uat && git pull
git cherry-pick -x <commit1> <commit2>
dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj
git push origin uat && git switch develop
```

```powershell
# ¿qué hay instalado?
Get-Content C:\AuraStay\dev\app\version.txt, C:\AuraStay\uat\app\version.txt -TotalCount 1
Get-Service AuraStay-DEV, AuraStay-UAT
Restart-Service AuraStay-DEV
```

| Ambiente | URL | Base | Versión instalada |
|---|---|---|---|
| dev | `http://localhost:5152` | `AuraStay` | `C:\AuraStay\dev\app\version.txt` |
| UAT | `http://localhost:5162` | `AuraStay_UAT` | `C:\AuraStay\uat\app\version.txt` |
| depurar | `http://localhost:5153` | `AuraStay` | `dotnet run --launch-profile http` |

## Si algo falla

| Síntoma | Qué hacer |
|---|---|
| El check de la PR sale en rojo | Abre el run y mira el paso en rojo. Arregla en la misma rama y haz push |
| GitHub rechaza el push a `develop` | Está protegida: hay que ir por PR |
| El despliegue falla en «Aplicar migraciones» | El servicio queda parado y el respaldo está hecho. Corrige la migración en `develop` y vuelve a pasar |
| El despliegue falla en «Prueba de humo» | El servicio arrancó pero no responde: revisa el Visor de eventos de Windows (*Application*, origen `AuraStay`) |
| El servicio no arranca: puerto ocupado | Hay un `dotnet run` en el 5152 o el 5162. Detenlo |
| Un run se queda esperando un runner | El runner `aurastay-pc` está apagado: `Get-Service actions.runner.*` y arrancarlo. El PC tiene que estar encendido |

Más casos en [CI/CD y versionado → Problemas conocidos](cicd.md#problemas-conocidos).
