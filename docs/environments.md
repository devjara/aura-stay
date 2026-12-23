# Dev, UAT y preparación de CI/CD

Esta guía describe lo que implementa el repositorio al 6 de diciembre de 2026 y el orden de entrega que sigue el CI/CD de GitHub Actions ([`.github/workflows/ci-cd.yml`](../.github/workflows/ci-cd.yml)). Lo que hay que configurar en GitHub está en [CI/CD y versionado](cicd.md).

## Separación de ambientes

| Aspecto | Dev | UAT |
|---|---|---|
| Rama | `develop` (entra por PR) | `uat` (entra por cherry-pick de lo ya probado en dev) |
| Cómo corre | Servicio de Windows `AuraStay-DEV`, instalado por el CI/CD en `C:\AuraStay\dev\app` | Servicio de Windows `AuraStay-UAT`, instalado por el CI/CD en `C:\AuraStay\uat\app` |
| Ambiente | `Development` | `UAT` |
| URL del servicio | `http://localhost:5152` | `http://localhost:5162` |
| Perfil HTTP para depurar | `http`, en `http://localhost:5153` | `uat`, en el 5162 (parar antes el servicio) |
| Perfil HTTPS local | `https`, puerto 7201 | `uat-https`, puerto 7211 |
| Base local configurada | `AuraStay` | `AuraStay_UAT` |
| Archivo de configuración | `appsettings.Development.json` | `appsettings.UAT.json` |
| Datos iniciales | Semilla de desarrollo bajo ejecución explícita | Instalación con `--setup`; después, datos propios de aceptación |
| Cookie de acceso | `AuraStay.Auth` | `AuraStay.Auth-UAT` |
| Nombre de Data Protection | `AuraStay` | `AuraStay-UAT` |
| Carpeta de claves | `C:\AuraStay\dev\keys` en el servicio (`App_Data/keys` con el perfil `http`) | `C:\AuraStay\uat\keys` en el servicio (`App_Data/keys-UAT` con el perfil `uat`) |
| Errores detallados de circuitos | Habilitados | Deshabilitados |
| iCal automático | Desactivado por configuración de dev | Habilitado por omisión; cada cinco minutos busca feeds con quince minutos sin sincronizar |

La funcionalidad y las migraciones son las mismas. Los datos, cuentas, archivos de marca y permisos pertenecen a cada base. Una base inicialmente limpia de UAT puede contener datos de aceptación; no se debe volver a vaciar para actualizar código.

La conexión se lee de `ConnectionStrings:AuraStay`. En una instalación automatizada puede suministrarse con `ConnectionStrings__AuraStay` desde la configuración privada del ambiente. No incrustar secretos en el YAML ni copiarlos desde dev. Los archivos actuales contienen configuración de la instalación local; el pipeline deberá resolver la conexión del destino.

Las imágenes van a Cloudinary con `Cloudinary:Url` (`cloudinary://clave:secreto@nube`), que también es un secreto: en local, secretos de usuario; en dev y UAT, los secretos de GitHub `DEV_CLOUDINARY_URL` y `UAT_CLOUDINARY_URL`, que el despliegue pasa al servicio junto con la carpeta `aurastay/<ambiente>`. Ver [Common/Images](technical/common/images.md).

## Arranque local

Con .NET 10 SDK y SQL Server accesible:

```powershell
dotnet restore AuraStay.sln
dotnet build AuraStay.sln --no-restore
dotnet run --project src/AuraStay.Web --no-build --launch-profile http
```

En otra terminal, para UAT:

```powershell
dotnet run --project src/AuraStay.Web --no-build --launch-profile uat
```

Los dos perfiles usan la salida Debug del mismo proyecto. En Windows una instancia levantada bloquea su ejecutable y DLL: antes de reconstruir o ejecutar pruebas con compilación, detener ambas instancias. Para compilar cambios sin copiar al directorio de ejecución existe `dotnet build src/AuraStay.Web/AuraStay.Web.csproj -t:Compile`, pero eso no despliega el cambio en el proceso que ya está corriendo.

`UseStaticWebAssets()` permite servir Blazor y CSS aislado al arrancar UAT desde el proyecto. En una publicación, esos archivos tienen que viajar dentro del artefacto completo. Tener solo la página HTML disponible no demuestra que la interactividad esté funcionando.

## Migraciones y datos

El arranque web normal **no ejecuta migraciones automáticamente**. Publicar un commit no actualiza la base y subir un tag no despliega UAT.

Para una base ya instalada, ejecutar las migraciones pendientes contra el ambiente correcto antes de iniciar la nueva versión. Con la herramienta `dotnet-ef` de versión compatible con EF Core 10 instalada y la configuración privada de UAT disponible:

```powershell
dotnet ef database update --project src/AuraStay.Web -- --environment UAT
```

Para dev, usar `--environment Development`. En el CI/CD, las migraciones viajan como bundle (`efbundle.exe`) dentro del artefacto y se aplican con `--connection`; no hace falta el SDK en el servidor. El despliegue debe comprobar el nombre de ambiente y de base de destino antes de aplicar cambios. No usar `--setup`, `EnsureDeleted` ni borrar `AuraStay_UAT` como procedimiento de actualización.

`--setup` se reserva para la primera instalación: migra y crea propiedad, administrador, los perfiles de partida y el usuario de sistema. Si ya existe una propiedad, no instala datos nuevos. Desde el 9 de diciembre de 2026 no hay semilla ni datos de demostración: también la base local se prepara con `--setup` y se llena desde las pantallas. `--setup` no forma parte del arranque ordinario de ningún ambiente.

El historial de migraciones vive en `core.__EFMigrationsHistory`. La revisión de esta sesión encontró en ambas bases la última migración del repositorio: `20261206160807_AddBrandStudio`. Los archivos y ajustes de Centro de Marca están en SQL; las claves de Data Protection están fuera de Git y deben conservarse entre despliegues.

## Validación automatizada y SQL de pruebas

```powershell
dotnet restore AuraStay.sln
dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore
```

La suite incluye pruebas de reglas, renderizado, generación y lectura de QR, autorización y persistencia/concurrencia en SQL Server real. No basta con disponer del SDK.

- `SqlTestDatabase` usa LocalDB en Windows por omisión. Un runner sin LocalDB debe proporcionar SQL Server accesible y `AURASTAY_TEST_SQL` con la cadena del servidor de pruebas.
- La fixture reemplaza el nombre de base por uno temporal `AuraStay_Tests_*`, aplica las migraciones, la llena con los datos de prueba de `tests/AuraStay.Tests/Support/Fixtures/` y elimina esa base al terminar. La cuenta de CI necesita permisos para crear y borrar esas bases temporales.
- Esa conexión debe pertenecer al servidor de pruebas; no usar el servidor de UAT como recurso de CI.
- El último resultado de código registrado para `v0.1.0` es **1543 aprobadas, 0 fallos, 0 omitidas**. Esta entrega posterior cambia documentación y no altera código ni pruebas.

Los recorridos por módulo están en [el índice funcional](modules/README.md). Son criterios de aceptación con preparación por ambiente, no pruebas end to end automatizadas en el pipeline.

## Orden de entrega del pipeline

1. Obtener el commit exacto, restaurar, compilar y ejecutar la suite con SQL de pruebas disponible. Conservar resultados de pruebas.
2. Publicar un artefacto identificado por commit y tag, con todos los archivos estáticos. Una base de comando es `dotnet publish src/AuraStay.Web/AuraStay.Web.csproj --configuration Release --no-restore --output artifacts/web`.
3. Promover el mismo artefacto a los destinos configurados; inyectar ambiente, conexión y ruta persistente de claves de cada destino. En una app publicada no se usan los perfiles de `launchSettings.json`.
4. Coordinar el despliegue para impedir actualizaciones simultáneas del mismo ambiente. Preparar respaldo de la base y verificar las migraciones que corresponden al artefacto.
5. Detener o apartar la instancia anterior, aplicar migraciones pendientes una sola vez e instalar el artefacto en un directorio de versión. Arrancar con `ASPNETCORE_ENVIRONMENT` y `DOTNET_ENVIRONMENT` coherentes (`UAT` para UAT).
6. Verificar login, recursos estáticos, conexión con la base y un recorrido autenticado de consulta. Registrar commit, tag, ambiente, migración, fecha y resultado. Solo entonces registrar el despliegue como correcto.

El workflow implementa estos pasos: CI en `windows-latest` con LocalDB, y despliegue a UAT solo con un tag `v*`, en un runner propio del servidor, con un candado que impide dos despliegues a la vez. Publicar en `develop` no actualiza UAT. Siguen abiertos el servidor definitivo, IIS o servicio de Windows, y si dev tendrá despliegue automático: ver [CI/CD y versionado](cicd.md#decisiones-abiertas).

Una reversión de archivos no revierte una migración ni garantiza compatibilidad con el esquema. Conservar el artefacto anterior y definir recuperación de base según la migración aplicada. El cambio de plataforma también debe considerar DPAPI de Windows, las claves de Data Protection y el broadcaster de chat en memoria de un solo proceso.

## Evidencia de esta sesión

| Comprobación | Resultado observado |
|---|---|
| Código local | `v0.1.0`, commit `a8bb9c3`, sin cambios posteriores de código al iniciar la documentación |
| Esquema dev | Última migración `20261206160807_AddBrandStudio` |
| Esquema UAT | Última migración `20261206160807_AddBrandStudio` |
| Procesos al iniciar la revisión | Dev y UAT estaban apagados |
| Arranque de UAT | Perfil `uat`, ambiente `UAT`, puerto 5162, binario Debug validado en la sesión anterior |
| `/login` de UAT | HTTP 200 |
| `/_framework/blazor.web.js` de UAT | HTTP 200 |
| `/assets/css/aurastay.css` de UAT | HTTP 200; SHA-256 idéntico al archivo local validado |
| Recorrido autenticado completo | No repetido en esta sesión documental; el cierre de integración de la bitácora conserva la evidencia anterior |

UAT quedó levantado para revisión local. Esto comprueba arranque, respuesta inicial y archivos estáticos; no acredita impresión física, escaneo con teléfonos ni aceptación de todos los módulos. Dev permaneció apagado.

## Referencias

- [Perfiles locales](../src/AuraStay.Web/Properties/launchSettings.json)
- [Registro de dependencias, separación de cookies y arranque](../src/AuraStay.Web/Program.cs)
- [Fixture SQL de pruebas](../tests/AuraStay.Tests/Support/Database/SqlTestDatabase.cs)
- [Migraciones del proyecto](../src/AuraStay.Web/Common/Persistence/Migrations)
- [Cierre y límites de integración](../frontendhandoff.md)
