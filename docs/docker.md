# Un contenedor por cliente

Una sola imagen de AuraStay para todos. Cada cliente tiene su contenedor, su base de datos, su dominio y su carpeta de imágenes. Lo que cambia entre clientes es configuración, nunca código.

## Piezas

| Archivo de `deploy/docker/` | Qué es |
|---|---|
| `Dockerfile` | La imagen: Alpine, sin privilegios y precompilada para arrancar antes |
| `platform.yml` | Lo compartido por todos: SQL Server y el proxy con HTTPS |
| `client.yml` | Un cliente. El mismo archivo sirve para todos |
| `clients/<cliente>.env` | Sus datos: dominio, versión, base, recursos y claves. **No va a git** |
| `sites/<cliente>.caddy` | Su dominio en el proxy. Lo escribe el script |
| `mailpit.yml` | El buzón de pruebas del equipo de desarrollo. No es para clientes: ver [email.md](technical/common/email.md) |
| `aurastay.sh` | Las operaciones de abajo. En Windows, con Git Bash |

## Operaciones

```bash
./aurastay.sh build 0.3.0
./aurastay.sh platform
./aurastay.sh new demo demo.localhost aurastay:0.3.0 "Cabañas Demo" dueno@ejemplo.com
./aurastay.sh update demo aurastay:0.3.1
./aurastay.sh backup demo
./aurastay.sh backup-all 14
./aurastay.sh stop demo
./aurastay.sh start demo
./aurastay.sh status
```

- **`new`** crea la base y su usuario, instala el negocio, levanta el contenedor y enseña una vez la contraseña inicial.
- **`update`** respalda antes, migra la base y cambia la versión solo de ese cliente. Volver a la imagen anterior no deshace una migración: para eso está el respaldo.
- **`backup`** deja el respaldo en el volumen `aurastay-sql-backups` y lo verifica. Está en la misma máquina: en producción hay que copiarlo también fuera.
- **`backup-all`** respalda a todos y, solo si todo salió bien, borra los de más de 14 días.

## La máquina de demos: 8 GB de memoria y 1 TB de disco

Pensada para **Ubuntu Server 24.04 sin escritorio**, en un equipo de 64 bits Intel o AMD con 4 núcleos o más. Windows con Docker Desktop también sirve, pero gasta entre 2 y 3 GB solo en él.

1. Instalar Ubuntu Server y, dentro, Docker Engine con el complemento Compose desde el repositorio oficial de Docker.
2. Darle una IP fija en el router.
3. Copiar la carpeta `deploy/docker` y pasar la imagen ya construida desde el equipo de desarrollo, para no compilar con 8 GB:

   ```bash
   docker save aurastay:0.3.0 | gzip | ssh usuario@192.168.1.50 'gunzip | docker load'
   ```

4. Levantar lo compartido y el primer negocio. Con `LOCAL_TLS=1` el certificado es propio y no hace falta un dominio comprado:

   ```bash
   LOCAL_TLS=1 bash aurastay.sh platform
   bash aurastay.sh new demo demo.192.168.1.50.sslip.io aurastay:0.3.0 "Cabañas Demo" dueno@ejemplo.com
   ```

   `sslip.io` es un servicio público que convierte ese nombre en la IP. El navegador avisará la primera vez de que no conoce el certificado.

5. Programar los respaldos con `crontab -e`:

   ```
   15 3 * * * cd /opt/aurastay/docker && bash aurastay.sh backup-all 14 >> backups.log 2>&1
   ```

Reparto de la memoria:

| Pieza | Tope |
|---|---|
| Sistema y Docker | 1 GB |
| SQL Server | 2 GB |
| Proxy | 0,1 GB |
| **6 clientes** de 512 MB | 3 GB |
| Margen para actualizar y respaldar | 1,9 GB |

Más de seis clientes, solo después de medir el consumo real con `status`. Para enseñar el demo fuera de la oficina hace falta un dominio y abrir los puertos 80 y 443, o un túnel. Entonces va con `LOCAL_TLS=0`.

## Recursos

| Pieza | Límite | Por qué |
|---|---|---|
| SQL Server, uno para todos | 2 GB y 2 CPU | Es lo mínimo que pide. Uno por cliente multiplicaría ese gasto |
| Aplicación, por cliente | 512 MB y 1 CPU | Se cambia con `APP_MEM_LIMIT` y `APP_CPUS` |
| Proxy | 96 MB y 0,5 CPU | |

SQL Server Express admite 50 GB por base y usa como mucho 1,4 GB de memoria para datos, compartidos entre todos los clientes. Si el conjunto crece, se pasa a otra edición o se reparten en dos servidores.

Los límites son topes, no reservas. Las conexiones por cliente se limitan a 30 y los registros a 30 MB por contenedor.

## Aislamiento

- Cada cliente entra a SQL con su propio usuario, que solo ve su base.
- SQL Server no publica ningún puerto y su red no sale a internet.
- La aplicación corre sin privilegios y con el disco de solo lectura. Solo escribe las claves de sesión, en su volumen `keys`.
- Los contenedores de los clientes comparten la red del proxy. Entre ellos solo se alcanza la web, que pide su propia sesión.

## Zona horaria

`TIME_ZONE` fija la del negocio. La aplicación usa la hora de su contenedor para saber qué día es hoy.

## Conectar n8n

`new` genera en `clients/<cliente>.env` una clave en `AUTOMATION_KEY`. Los clientes creados antes no la tienen: se añade a mano, con 32 caracteres o más, y se aplica con `start`. Vacía, la conexión queda apagada.

n8n consulta `https://<dominio>/api/automation/<propiedad>/today` y `/free-nights?days=14` con la cabecera `X-AuraStay-Key`. El id de la propiedad viaja en `propertyId` de cada webhook. Detalle en [automatización](technical/modules/automation.md).
