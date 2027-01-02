# Usuarios, roles y bitácora · notas técnicas

## Ficha de acceso · frontend del 15 de diciembre de 2026

Desde el 25 de diciembre de 2026 `StaffCardView.razor` es una sola hoja con línea de tiempo (más abajo, «La ficha»).

El PIN distingue asignado, ausente y bloqueado. `OnUnlockPin` se ofrece solo para otra persona con cuenta editable y un callback; `StaffProfile.UnlockPinAsync` llama al servicio existente, que exige el permiso crítico de Usuarios. También se exige callback para agregar/quitar excepciones y cambiar fondos.

`ExceptionEditor.razor.css` presenta los radios nativos como opciones segmentadas, con foco visible y adaptación móvil. Comparten nombre, conservan la navegación nativa con flechas y actualizan la comparación anunciada mediante `aria-live`. No se cambian las reglas del nivel ni de su vencimiento.

### Pruebas del frontend

`CashFrontendTests` cubre los estados de bloqueo, el permiso para editar, la prohibición de desbloquearse uno mismo y la ausencia de botones cuando la ficha no recibe callbacks.

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/users-and-roles.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Admin/Roles/MemberEditor.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/MemberEditor.razor)

En `private bool _sendInvitation = true;`:

Desde el 14 de diciembre de 2026 hay correo: al dar de alta a alguien, la
casilla «Enviarle por correo un enlace para fijar su contraseña» viene
marcada. La contraseña temporal se sigue enseñando una vez, para quien
prefiera entregarla en mano o si el correo no llega.

### [`Features/Admin/Roles/Services/StaffAccessService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs)

#### `StaffAccessService.SaveMemberAsync()` · la invitación

La invitación sale con `PasswordLinkService.SendInvitationAsync()`, después de
crear la cuenta, y queda en la bitácora («Envió por correo la invitación…»).
Si falta `Email:PublicBaseUrl` no se manda y no se anota: la cuenta queda
creada igual, con su contraseña temporal.

### [`tests/Support/Fixtures/StaffRoleSeed.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/StaffRoleSeed.cs)

Datos de la base temporal de las pruebas: los escribe `DatabaseSeeder` y la aplicación no los usa.

Solo los seis perfiles. Personas no se siembran: serían cuentas con las que alguien podría entrar.

### [`Features/Admin/Roles/Services/StaffAccessRules.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessRules.cs)

#### `StaffAccessRules.IsProtected()`


El mock tenía un «propietario» fijo. Aquí la regla es la que de verdad importa: **nadie se quita el acceso a sí mismo**, y **la propiedad no se queda sin ningún administrador activo**. Lo segundo dejaría la pantalla de Usuarios cerrada para todos.

#### `StaffAccessRules.TemporaryPassword()`


Sin caracteres que se confundan al dictarla (0/O, 1/l/I). Se enseña una sola vez a quien la genera, que se la entrega a la persona: no hay emisor de correo para mandarla.

### [`Features/Admin/Roles/Services/StaffAccessService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs)

#### `StaffAccessService`


**Las cuentas se tocan con `UserManager{TUser}`**, no con EF a pelo: así pasan por los validadores (correo único, política de contraseña), el hash de 600.000 iteraciones y la rotación del sello. Al suspender, cambiar de perfil o restablecer la clave, el sello cambia y las sesiones abiertas de esa persona se cierran en cinco minutos como mucho.

**No hay correo que enviar.** Dar de alta, «reenviar invitación» y restablecer la clave generan una **contraseña temporal** que se enseña una sola vez a quien la genera, para que se la entregue a la persona.

**Los permisos se comprueban aquí, en el servidor**, y no solo escondiendo botones. Ver la pantalla pide `users:view`; dar de alta y editar, `users:edit`; suspender, borrar, restablecer claves y tocar la matriz, `users:critical`. Además, **solo un administrador asigna, quita o edita a otro administrador**: si no, quien tenga `users:edit` podría nombrarse administrador o cambiar el correo de uno y quedarse con su cuenta.

#### `StaffAccessService.GetMembersAsync()`

En `IsOwner = StaffAccessRules.IsProtected(false, u.Role == UserRole.Admin, u.IsActive, activeAdmins),`:

El «propietario» del mock es aquí el último administrador
activo: quitarle el acceso dejaría la propiedad sin nadie que
pueda gestionar usuarios.

En `HasActiveSession = u.LastLoginAtUtc?.ToLocalTime().Date == DateTime.Today,`:

Con cookies no hay registro de sesiones vivas: lo honesto es
«entró hoy».

#### `StaffAccessService.SaveMemberAsync()`

#### `StaffAccessService.DeleteMemberAsync()`


Quien ha entrado puede haber firmado reservas, cobros o cambios de estado, que guardan su id con `Restrict`. Borrarla rompería ese historial o, con la FK, simplemente fallaría.

#### `StaffAccessService.ResetPasswordAsync()`

En `await users.SetLockoutEndDateAsync(user, null);`:

Si estaba bloqueada por intentos fallidos, la clave nueva tiene que
servir ya.

#### `StaffAccessService.SaveRoleAsync()`

En `foreach (var grant in ToCard(source ?? role).Permissions.Where(p => source is not null && p.View))`:

Copiar Administrador da sus permisos, no su protección.

#### `StaffAccessService.SavePermissionsAsync()`

En `foreach (var wanted in permissions)`:

Por diferencias y no «borrar todo y volver a insertar»: con la misma
clave compuesta, EF tendría dos entidades con la misma identidad.

#### `StaffAccessService.PropertyId`

#### `StaffAccessService.SetTemporaryPasswordAsync()`

En `Check(await users.ResetPasswordAsync(user, token, password));`:

ResetPasswordAsync rota el sello: sus sesiones abiertas se cierran.

### Sello fiscal y Contador · 1 de enero de 2027

`ModuleAccess.Seal` es un permiso sin pantalla propia: deja cargar, cambiar y quitar el sello en Datos de facturación, que se abre con «ver» Propiedad. El perfil «Contador» lo trae. El detalle está en [`invoicing.md`](invoicing.md), «`SealVault`».

### Excepciones por persona · 14 de diciembre de 2026

Una excepción da o quita un módulo a **una sola persona**, encima de lo que dice su perfil, sin tocar a los demás del mismo perfil. Vive en `auth.UserAccessExceptions`, una fila por persona y módulo.

- **Cómo se suma:** `AccessExceptions.Apply` (en `Common/Security/ModuleAccess.cs`) toma la matriz del perfil y pone encima cada excepción vigente. Con «ver» sustituye el nivel de ese módulo, también hacia abajo; sin «ver» lo quita. `AccessGrantCache` la aplica al leer, así que vale para las políticas de las páginas y para los servicios por igual.
- **Vencimiento:** opcional. Vence al terminar ese día en la hora del hotel (`StaffAccessRules.ExpiresAtUtc`) y desde ahí no cuenta; no hace falta borrarla. La caché tarda hasta 30 s en notarlo.
- **Quién la da:** permiso crítico de Usuarios. Nadie se da excepciones a sí mismo, el Administrador no las lleva (ya tiene todo) y nadie da en un módulo más de lo que su propio perfil tiene (`StaffAccessRules.CannotGrant`). Quitar un módulo no pide nada extra.
- **Huella:** motivo obligatorio, quién la dio (nombre copiado, sin clave foránea, para que sobreviva a su cuenta) y una línea en la bitácora de actividad al darla y al quitarla.
- **Servicio:** `StaffAccessService.GetExceptionsAsync`, `SaveExceptionAsync` (sustituye la que hubiera en ese módulo) y `RemoveExceptionAsync`. La pantalla va en la ficha de la persona (maqueta del apartado 96).

### [`Features/Admin/Roles/StaffAccess.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor)

En `[Inject] private StaffAccessService Store { get; set; } = default!;`:

Cuentas reales de auth.Users, gestionadas con UserManager. El servicio
comprueba los permisos en el servidor: esconder un botón no basta.

En `private async Task SaveMemberAsync(InviteMemberRequest request) { var name = request.Member.Name; var passw...`:

El editor muestra en su propio aviso los errores que se lanzan aquí.

### [`Features/Admin/Roles/StaffTable.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/StaffTable.razor)

En `private static string ProtectedReason(StaffMemberRow member) => member.IsCurrent ? "No puedes suspender ni ...`:

Una cuenta puede no tener perfil (creada antes de esta pantalla): se
pinta como «Sin perfil» en vez de romper la tabla.

El nombre de cada persona y la acción «Ver ficha» abren su ficha de acceso.

### Ficha de acceso · 14 de diciembre de 2026

La ficha no es un expediente: AuraStay guarda lo necesario para entrar al
sistema y cuidar el dinero, y nada de RH. No lleva sueldo, contrato, domicilio,
documentos, horarios, asistencia, vacaciones ni evaluaciones, y la pantalla lo
dice en la propia ficha. Por la misma razón, Cajas de hoy no enseña horarios de
turno ni quién «debía» abrir: solo las horas reales de apertura y cierre.

### [`Features/Admin/Roles/Services/StaffCardService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffCardService.cs)

En `GetAsync`:

- La propia ficha se ve siempre («Mi actividad»). La de otra persona pide ver
  Usuarios y roles; sin ese permiso, `NotAllowedMessage`.
- Lee las excepciones directamente y no con `StaffAccessService.GetExceptionsAsync`,
  porque ese pide ver Usuarios y la propia ficha no.
- Cómo queda cada módulo se calcula con el perfil más las excepciones
  (`StaffCardRules.Modules`), no con `AccessGrantCache.ForUserAsync`: la caché
  devuelve «nada» para una cuenta suspendida, y la ficha de un suspendido debe
  seguir enseñando qué tendría.
- `CanGrant` exige el crítico de Usuarios y que no sea uno mismo ni un
  administrador. El servidor lo vuelve a comprobar al guardar.
- La actividad la lee `MyActivityService`, no la ficha (sección de «Mi actividad»).

### [`Features/Admin/Roles/Services/StaffAccessService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs) · `UnlockPinAsync` · 15 de diciembre de 2026

El PIN de mostrador se bloquea al quinto fallo seguido al autorizar (ver
`TwoPinVerifier` en `payments.md`). Lo desbloquea otra persona con el permiso
crítico de Usuarios, y a un administrador solo otro administrador. Queda en la
bitácora de Usuarios.

- **Nadie se desbloquea a sí mismo,** ni poniéndose un PIN nuevo desde su
  propia edición (`SaveMemberAsync` lo rechaza).
- **Un PIN nuevo** asignado por otra persona también desbloquea y pone la
  cuenta en cero.
- **La ficha** trae `StaffCardPerson.PinLocked` para enseñarlo junto a «Sin PIN».

### [`Features/Admin/Roles/Services/StaffAccessService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs) · `SaveCashFloatAsync`

El fondo propio es una regla de caja, así que pide el crítico de Pagos y no
el de Usuarios. Vacío devuelve a la persona al fondo del hotel. Nadie fija el
suyo. Queda en la bitácora de Usuarios.

### [`Features/Admin/Roles/StaffProfile.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/StaffProfile.razor), [`MyActivity.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/MyActivity.razor) y [`StaffCardView.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/StaffCardView.razor)

`/configuration/users-and-roles/{id}` es la ficha que ve gerencia;
`/my-activity` es la propia, abierta a cualquiera con sesión, y está en la
lista de páginas abiertas de `Every_panel_page_requires_a_module_policy`. Se
abre desde el menú del usuario en la cabecera. Un botón de `StaffCardView` solo
aparece si la ficha lo permite y la página le pasó su acción.

Desde el 25 de diciembre de 2026 «Mi actividad» ya no pinta `StaffCardView`:
tiene su propia vista (sección siguiente). `StaffCardView` es la ficha que ve quien administra.

La ficha no sabe de puestos: cada propiedad reparte el trabajo a su manera. Se
arma con lo que la persona fue registrando y con lo que su rol le permite:

- **La ficha es una sola hoja,** sin tarjetas ni indicadores aparte (maqueta
  «Ficha como línea de tiempo», aprobada el 25 de diciembre de 2026).
- **No supone cómo trabaja el negocio.** Ni hotel, ni cabañas, ni puestos: solo
  enseña lo registrado y los permisos dados. Por eso no lleva indicadores, totales,
  caja, fondo ni filtros por tipo (decisión del usuario, 25 de diciembre de 2026).
- **Línea de tiempo:** [`StaffTimeline.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/StaffTimeline.razor)
  pinta los registros de `MyActivityService.GetForAsync` en tercera persona
  (`InThirdPerson`), cada uno con el badge de su módulo (`EventModule`).
- **Calendario:** `AppDatePicker`, un día a la vez, desde que se creó la cuenta
  (`Since`) hasta hoy: antes no pudo registrar nada. El servicio aplica el mismo
  límite y lee solo el día pedido. `LatestLoad` evita que
  un día anterior pinte encima del último pedido.
- **Permisos:** un badge por módulo en tres grupos: con relleno, lo que registra y
  cambia; con borde, lo que solo consulta; punteado, a lo que no tiene acceso. Un
  módulo sin contratar (`LicensedModules`) o que el negocio no usa
  (`ModulesInUse`) no sale en ninguno. El motivo y quién dio una excepción van en su renglón, con «Quitar».
- **PIN:** solo si está bloqueado, porque desbloquearlo no tiene otra pantalla. Lo
  demás del PIN está en «Editar cuenta».
- **El fondo propio** ya no se cambia desde ninguna pantalla. El del hotel se
  sigue cambiando en Cajas de hoy, y `SaveCashFloatAsync` se conserva.
- **No trae metas ni propinas:** las metas piden permiso de Reportes y las
  propinas son de cada quien.

### «Mi actividad» · 25 de diciembre de 2026

[`MyActivityView.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/MyActivityView.razor),
[`MyActivityTimeline.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/MyActivityTimeline.razor),
[`MyActivityService.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/MyActivityService.cs) y
[`MyActivityRules.cs`](../../../src/AuraStay.Web/Features/Admin/Roles/Services/MyActivityRules.cs).
La ficha de gerencia le hablaba a otra persona y solo contaba dinero: a quien no
cobra le salía casi todo en cero.

- **Solo lo propio:** `GetAsync` usa la sesión. Lo de otra persona se lee con
  `GetForAsync`, que pide ver Usuarios y roles (`StaffCardService.GetAsync`).
- **Metas:** cada persona ve las suyas aunque no tenga permiso de Reportes, sin
  poder cambiarlas (`StaffGoalStore.MemberGoalsAsync`). La nota privada de
  gerencia no se lee aquí.
- **Propinas:** lo que le tocó en cada reparto (`TipPayoutShares`), con el total
  del mes. La tarjeta sale solo si alguna vez le tocó algo.
- **Conteo a ciegas:** no se enseña el total cobrado del día ni el efectivo.
  Sumado al fondo delataría lo esperado en la caja. Cada cobro conserva su
  importe en la lista.
- **Indicadores** (`Kpis`): hasta cuatro, según lo que la persona puede editar;
  las metas van siempre al final. Quien no edita Pagos no ve caja, salvo que ya
  haya tenido una.
- **Lo que registraste:** se leen siete días de una vez, hasta 200 registros por
  tipo, y los filtros trabajan en memoria. La cuenta de una mesa sustituye a sus
  pagos para no repetirlos, y un conteo es un renglón aunque ajuste varios insumos.
  Los cambios de configuración salen de `AuditEntries`, con el texto guardado.
- **Equipaje** (26 de diciembre de 2026): recibir y entregar son dos registros, cada uno de quien lo hizo (`LuggageEventsAsync`). Una entrega autorizada con piezas pendientes se lee «Entregaste equipaje incompleto» y dice cuántas salieron. Se nombra el folio, no al huésped. Los pedidos dejan el tono de Equipaje y usan el de Eventos, para no confundirlos en la lista.
- **Gerencia no lleva caja:** no ve «Tu caja», cobros ni reservas creadas. En su
  lugar ve lo que autorizó a otras personas y los cortes que revisó en el mes
  (`ApprovedByUserId`, `ReviewedByUserId`). Es gerencia quien tiene en su perfil el
  crítico de Pagos, o el acceso total (`IsManagement`); no se mira el nombre del
  perfil, que se puede cambiar, ni una excepción prestada. Si abrió una caja, la
  sigue viendo en Pagos, y un corte suyo sin explicar sí se avisa aquí.
- **Lo que no aparece** porque la base no guarda quién lo hizo: la limpieza de una
  unidad. Los mensajes del chat sí tienen autor, pero no se listan.
- **Corte por explicar:** los que tienen bandera roja, sin motivo y sin revisar.
  El motivo se guarda con `CashShiftService.ExplainAsync`, que pide editar Pagos.
- **Aviso de PIN:** solo a quien edita Pagos, porque hoy el PIN solo autoriza
  operaciones de caja. Dice a quién acudir (`PinWarning`): a Gerencia, el
  Administrador; al Administrador, que se lo asigne en Usuarios y roles.

**Pruebas:** `MyActivityTests` (reglas y vista) y `MyActivitySqlTests` (metas,
propinas, insumos, equipaje y cortes: lo de otra persona no aparece).

### [`Features/Admin/Roles/ExceptionEditor.razor`](../../../src/AuraStay.Web/Features/Admin/Roles/ExceptionEditor.razor)

Cuatro niveles: sin acceso, ver, ver y editar, y además acciones críticas (que
lleva también editar). Enseña el nivel del perfil contra el nuevo y avisa si son
iguales. Quitar una excepción pide confirmar en la ficha.

## Pruebas

### [`tests/Admin/StaffCardRulesTests.cs`](../../../tests/AuraStay.Tests/Admin/StaffCardRulesTests.cs) y [`StaffCardSqlTests.cs`](../../../tests/AuraStay.Tests/Admin/StaffCardSqlTests.cs)

Las reglas puras: el antes y el después de cada módulo, una excepción vencida
que ya no cuenta, cómo se lee un cobro y los límites del fondo. Contra SQL:
quién abre qué ficha, la excepción encima del perfil, la ficha del
administrador, la caja abierta en la actividad de hoy y el fondo propio contra
el del hotel. Limpian excepciones, cajas abiertas y el fondo de Recepción
antes y después.

### [`tests/Admin/AccessExceptionTests.cs`](../../../tests/AuraStay.Tests/Admin/AccessExceptionTests.cs)

La suma sobre el perfil (dar, quitar, sustituir hacia abajo, vencidas y futuras, sin tocar el perfil original) y las reglas del formulario: motivo, módulo conocido, vencimiento futuro, «ver» implícito y que nadie dé más de lo que tiene.

### [`tests/Admin/StaffAccessRulesTests.cs`](../../../tests/AuraStay.Tests/Admin/StaffAccessRulesTests.cs)

#### `StaffAccessRulesTests.Temporary_passwords_satisfy_the_password_policy_and_differ()`


── Contraseña temporal y PIN ──

#### `StaffAccessRulesTests.Members_are_normalized_and_an_empty_pin_means_keep()`


── Normalización ──

#### `StaffAccessRulesTests.Only_yourself_and_the_last_active_admin_are_protected()`


── Quién está protegido ──

#### `StaffAccessRulesTests.The_screen_catalog_and_the_policy_keys_are_the_same()`


── Catálogo y políticas ──

#### `StaffAccessRulesTests.Every_panel_page_requires_a_module_policy()`

En `string[] open = ["/", "/home", "/index", "/login", "/logout", "/Error", "/error/error401", "/access-denied",`:

El portal del huésped no es del panel: se entra con el PIN de la
estancia, sin sesión de personal. La carta pública tampoco: es lo
que abre el QR de la mesa, y solo lee.

## Nuevo rol e Invitar usuario: actualización visual · 17 de diciembre de 2026

### `RoleEditor.razor`

Hasta 960 px, con datos del rol, base de permisos y lateral de identificación visual. La vista previa refleja nombre/color y la base muestra los módulos con lectura del origen; no pretende representar niveles de edición/críticos. El guardado conserva BaseRoleId y el servicio sigue copiando los permisos persistidos. Empezar en blanco no concede acceso; el texto dirige a la matriz de permisos. Editar no muestra selector de base; duplicar conserva origen y valores iniciales.

### `MemberEditor.razor`

Hasta 1040 px: contacto, PIN opcional y entrega del acceso; lateral de rol/permisos y estado. El resumen muestra descripción, cantidad y módulos del rol seleccionado, incluido el caso sin módulos. Las protecciones de perfil propio y único administrador activo permanecen en los mismos controles; la ayuda es visible y no depende de title. El PIN conserva patrón de cuatro dígitos, generación, ocultación y aviso de PIN existente sin devolverlo. Botón de mostrar de 44 × 44 px mediante variables del sistema global de botones. Invitación muestra información según el checkbox, vencimiento de 24 h y contraseña temporal visible una vez, sin alterar el envío ni la creación de cuenta.

### `AccessDialog.razor` y `AccessDialog.razor.css`

Header y CssClass opcionales permiten aplicar el diseño solo a access-editor. Los demás consumidores mantienen encabezado y estilos originales. CSS aislado compartido para ambos editores: ayudas de 14 px, secciones, móvil apilado, cuerpo desplazable y pie visible. Los botones externos se asocian a sus EditForm mediante form; se conserva validación nativa y envío por teclado. Etiquetas de módulos con fondo del rol y texto del tema para legibilidad en oscuro. Cierre animado y Escape conservados.

Los bloques de lógica de RoleEditor y MemberEditor permanecen idénticos a la versión anterior. No cambian servicios, reglas, permisos efectivos ni credenciales.

### Validación

57/57 StaffAccessTests, StaffAccessRulesTests y AccessExceptionTests. Chromium en veinte combinaciones (cinco anchos, dos temas, dos modales), sin desbordamiento y con acciones visibles. Recorre base/resumen/color, duplicado, edición/permisos, reinicio/rechazo; contacto/validación de correo y teléfono, roles/módulos, PIN, invitación, estado y controles protegidos. Contraste final y disposición recapturados en 320 y 1440 oscuro. Capturas inspeccionadas; evidencia temporal aurastay-access-modals-qa y vista local en el puerto 5192. Sin SQL, cuentas reales ni correos: callbacks en memoria.

## Permiso de Cocina · 29 de diciembre de 2026

`kitchen` separa a quien cocina de quien sirve. Ver recibe las comandas; Editar marca lo listo. La migración `KitchenAlerts` lo da al perfil «Cocina», con el nivel que tenía en Restaurante. A cualquier otro se lo da el dueño en Usuarios y roles.
