# Documentación de AuraStay

| Documento | Para qué |
|---|---|
| [Funcionalidad por módulo](modules/README.md) | Qué hace cada pantalla: rutas, reglas, casos de uso y aceptación en UAT |
| [Notas técnicas del código](technical/README.md) | Por qué el código está escrito así: lo que antes eran comentarios, por módulo y por `Common` |
| [Dev, UAT y preparación de CI/CD](environments.md) | Ambientes, configuración, migraciones, SQL de pruebas |
| [Flujo de trabajo: PR, dev, cherry-pick y UAT](dev-uat-workflow.md) | **El día a día, paso a paso**: de la `feature/*` a dev y de dev a UAT |
| [Un contenedor por cliente](docker.md) | Imagen Docker, alta de clientes, recursos, actualización y respaldo |
| [CI/CD y versionado](cicd.md) | GitHub Actions, versiones, ramas, releases y despliegue |

Fuera de esta carpeta:

- [`README.md`](../README.md): referencia técnica general.
- [`staydatabase.md`](../staydatabase.md): el modelo relacional.
- [`aurastayprogress.md`](../aurastayprogress.md): bitácora por sesiones.
- [`frontendhandoff.md`](../frontendhandoff.md): historial de integración del frontend.
