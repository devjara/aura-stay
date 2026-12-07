# Changelog

Todos los cambios notables de AuraStay. El formato sigue
[Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y las versiones
siguen [SemVer](https://semver.org/lang/es/):

- **MAJOR** (`1.0.0`): cambio que rompe una instalación existente sin una
  migración o un paso manual.
- **MINOR** (`0.2.0`): funcionalidad nueva compatible, incluidas migraciones que
  solo añaden.
- **PATCH** (`0.1.1`): correcciones y documentación.

Al preparar una entrega: mover lo de «Sin publicar» a una sección
`## [X.Y.Z] - AAAA-MM-DD`, poner el mismo valor en `VersionPrefix` de
`Directory.Build.props` y crear el tag `vX.Y.Z`. El pipeline rechaza un tag
final sin su sección aquí.

## [Sin publicar]

## [0.2.0] - 2026-12-06

### Añadido
- CI/CD con GitHub Actions (`.github/workflows`): pruebas sobre SQL real,
  artefacto con bundle de migraciones, release con las notas de este
  changelog y despliegue a UAT por tag.
- Versionado: `Directory.Build.props` como fuente única, `global.json` y este
  changelog.
- Rama `uat`: recibe por cherry-pick lo que va en la versión y despliega UAT
  como servicio de Windows (`deploy-service.yml`). Las PR van a `develop`.
- Despliegue de dev: cada merge a `develop` instala el servicio
  `AuraStay-DEV` (`localhost:5152`, base `AuraStay`). El perfil `http` de
  `dotnet run` pasa al 5153.
- `Initialize-ServiceHost.ps1 -Target DEV|UAT` prepara una vez la máquina
  para cada ambiente: carpetas, claves, permiso de respaldo y acceso a la base.
- Los despliegues conservan los 10 últimos respaldos de cada base.
- La app puede correr como servicio de Windows (`UseWindowsService`).
- `docs/README.md`, `docs/cicd.md` y `docs/technical/`: notas técnicas por
  módulo, por carpeta de `Common` y de la aplicación.

### Cambiado
- En el código solo queda el `<summary>`. El resto de comentarios pasó a
  `docs/technical/`.
- `docs/environments.md` y `docs/modules/README.md` remiten al CI/CD real.

## [0.1.1] - 2026-12-06

### Añadido
- Documentación funcional de 27 módulos y guía de dev y UAT para preparar
  CI/CD. Mismo código validado de 0.1.0.

## [0.1.0] - 2026-12-06

### Añadido
- Primera entrega etiquetada: Centro de Marca, QR y comprobantes
  personalizados. 1543 pruebas aprobadas.

### Pendiente
- Validación física de cámaras Android/iPhone e impresoras térmicas de
  58/80 mm.
