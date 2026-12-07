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
- Pipeline de Azure DevOps (`azure-pipelines.yml`): CI con las pruebas sobre
  SQL real, artefacto con bundle de migraciones y despliegue a UAT por tag.
- Versionado: `Directory.Build.props` como fuente única, `global.json` y este
  changelog.
- `docs/README.md`, `docs/cicd-azure-devops.md` y `docs/technical/`: notas
  técnicas por módulo, por carpeta de `Common` y de la aplicación.

### Cambiado
- En el código solo queda el `<summary>`. El resto de comentarios pasó a
  `docs/technical/`.
- `docs/environments.md` y `docs/modules/README.md` remiten a Azure DevOps en
  lugar de GitHub.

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
