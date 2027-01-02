# Modelo Relacional de Base de Datos — AuraStay V1 (SQL Server + EF Core)

Este documento define el esquema relacional **normalizado en 3FN** para **SQL Server + Entity Framework Core**, alineado al alcance de la **V1 (El Cerebro)** y a la arquitectura **Vertical Slice** multi-esquema (`auth`, `core`, `cms`, `events`, `restaurant`, `notify`, `ops`).

### Decisiones Clave de Normalización
1. **`core.Guests` separado de `core.Bookings`:** Evita duplicar información de huéspedes recurrentes y habilita historial.
2. **`core.ManualBlocks` separado de `core.Bookings`:** Elimina columnas financieras nulas en bloqueos de mantenimiento/uso interno y simplifica reportes.
3. **`core.BookingNightlyRates` y `core.BookingAddons` como tablas hijas:** Persisten *snapshots* históricos de tarifas y extras en columnas relacionales, permitiendo reportes exactos en SQL puro sin depender de JSONs opacos.
4. **`events.ResortActivities` separado de `events.PrivateEventInquiries`:** Desacopla la agenda pública del resort de los leads de bodas y eventos privados.

---

## Convenciones Globales
* **PKs:** `Guid` (`UNIQUEIDENTIFIER`) generado en aplicación con `Guid.CreateVersion7()` (.NET 9) o `NEWSEQUENTIALID()` en SQL Server para evitar fragmentación de índices.
* **Fechas de estancia / calendario:** `DateOnly` (`DATE`) — nunca `DateTime` para noches o fechas operativas.
* **Auditoría / Timestamps:** `DateTime` en UTC (`DATETIME2(3)` con `SYSUTCDATETIME()`).
* **Dinero:** `decimal(12, 2)`.
* **Soft Delete:** `IsDeleted` (`BIT`) con *Global Query Filter*, **solo en las tablas listadas**: `core.Units`, `core.Amenities`, `core.Addons`, `core.PromoCodes`, `restaurant.Restaurants` y `ops.StorageRacks`. Nunca en `Bookings`, `Payments`, `BookingNightlyRates`, `BookingAddons`, `BookingStatusHistory` ni `notify.Notifications`: son historial contable o bitácora. La lista es cerrada a propósito — «catálogos y entidades operativas» se interpreta distinto cada vez que alguien añade una tabla.
* **Extremos de rango (hay dos convenios y conviven; esto es explícito):**
  * **Exclusivo** cuando el extremo marca una salida: `Bookings.CheckOut`, `BookingLocks.CheckOut`, `ManualBlocks.EndDate`. Quien se va el 12 no durmió el 12, y `EndDate = hoy` deja la unidad vendible **esa misma noche**.
  * **Inclusivo** cuando el extremo es la última noche cubierta: `RateRules.ThroughDate`, `PromoCodes.ValidTo`. «Del 18 de diciembre al 5 de enero» incluye la noche del 5.
  * Por eso la columna inclusiva **no se llama `EndDate`**: el nombre distinto obliga a pensar en el punto de uso. Reutilizar el nombre con los dos significados es la forma más rápida de cobrar una noche de más sin que nadie lo note.
* **Semana y bitmask:** `RateRules.DaysOfWeekMask` es `Monday = 1`, `Tuesday = 2`, `Wednesday = 4`, `Thursday = 8`, `Friday = 16`, `Saturday = 32`, `Sunday = 64` — lunes en el bit 0. **Nunca convertir desde `System.DayOfWeek` con un desplazamiento directo:** en .NET `Sunday = 0`, así que `1 << (int)dow` rota la máscara un día entero y cobra la tarifa del día equivocado sin fallar nada. `restaurant.RestaurantSchedules.DayOfWeek` sí usa el convenio de .NET (`0` = domingo) porque guarda un día suelto y no una máscara; son dos convenios deliberados y por eso se escriben aquí.
* **Enums:** se persisten como **cadena** (`HasConversion<string>()`), no como entero: el valor se lee en SQL sin diccionario y renumerar el enum en C# no reinterpreta datos ya guardados. El mapa canónico está en la **sección 9** y es la única fuente de verdad; las cadenas van en `snake_case` (`checked_in`, no `CheckedIn`).
* **Columnas derivadas (denormalización deliberada, no 3FN):** `Bookings.SubtotalAmount`, `AddonsAmount`, `DiscountAmount`, `TaxAmount`, `ServicesAmount`, `TotalAmount`, `PaidAmount` y `PromoCodes.CurrentUses` son agregados que mantiene la aplicación, para que el folio y los reportes no recalculen en cada lectura. **Se escriben en la misma transacción que la fila que los mueve** —el `Payment` que suma a `PaidAmount`, el `BookingAddon` que suma a `AddonsAmount`— con el `RowVersion` del agregado como testigo. Si se dejan a dos caminos distintos, el primer bug es un `PaidAmount` que no cuadra con la suma de sus pagos.
* **`PropertyId` denormalizado en tablas hijas:** `RateRules`, `IcalFeeds` y `BookingLocks` lo llevan aunque sea alcanzable por `Unit`. El motivo está en la sección 8.3.

---

## 1. Esquema `auth` (Seguridad y JWT)

### `auth.Users`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador del usuario |
| `PropertyId` | `Guid?` | **FK** → `core.Properties` | `NULL` solo para `SuperAdmin` |
| `FullName` | `string(150)` | NOT NULL | Nombre completo |
| `Email` | `string(150)` | **UNIQUE**, NOT NULL | Correo de acceso |
| `PasswordHash` | `string(255)` | NOT NULL | Hash PBKDF2 / Argon2 |
| `Role` | `string(20)` | NOT NULL | `SuperAdmin`, `Admin`, `Staff` |
| `IsActive` | `bool` | NOT NULL | Permite desactivar acceso |
| `LastLoginAtUtc` | `DateTime?` | NULL | Último inicio de sesión. `NULL` = invitación pendiente |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de alta |
| `AccessRoleId` | `Guid?` | **FK** → `auth.AccessRoles` (`Restrict`) | Perfil de permisos por módulo. `NULL` en un Staff = ningún módulo |
| `PinHash` | `string(255)` | NULL | PIN de mostrador cifrado con el hasher de Identity. Nunca en claro |
| `FailedPinAttempts` | `int` | NOT NULL, 0 | Fallos seguidos del PIN al autorizar. Vuelve a 0 con un acierto, un desbloqueo o un PIN nuevo. Añadida el 15 de diciembre de 2026 (migración `PinLockoutAndOutflowApproval`) |
| `PinLockedAtUtc` | `datetime2(3)` | NULL | Desde cuándo está bloqueado el PIN: al quinto fallo seguido. Solo lo desbloquea otra persona con el permiso crítico de Usuarios (`StaffAccessService.UnlockPinAsync`). Añadida el 15 de diciembre de 2026 |
| `InvitedAtUtc` | `DateTime?` | NULL | Alta con contraseña temporal |
| `TeamArea` | `string(20)` | NULL | Área del puesto para Metas del personal: `management`, `reception`, `operations`. Decide la plantilla y los indicadores que le tocan. `NULL` = Admin/SuperAdmin cuentan como Gerencia, los demás como Recepción. Añadida el 3 de diciembre de 2026 |
| `CashFloat` | `decimal(12,2)?` | NULL | El fondo que recibe al abrir su cajita. `NULL` = el `DefaultFloat` del hotel (`ops.PropertyCashSettings`). Añadida el 14 de diciembre de 2026 |

`AccessRoleId` va **junto** a `Role`: `Role` viaja en la cookie y decide el
alcance; el perfil decide los módulos. Asignar el perfil de sistema pone
`Role = Admin`, cualquier otro `Staff`. Cambiarlo rota el sello de seguridad.

### `auth.RefreshTokens`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador del token |
| `UserId` | `Guid` | **FK** → `auth.Users` | Usuario dueño del token |
| `TokenHash` | `string(255)` | **UNIQUE**, NOT NULL | Hash del refresh token |
| `ExpiresAtUtc` | `DateTime` | NOT NULL | Expiración (7–14 días) |
| `RevokedAtUtc` | `DateTime?` | NULL | Fecha de revocación/logout |
| `ReplacedByTokenId` | `Guid?` | **FK** → `auth.RefreshTokens` | Trazabilidad de rotación |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de emisión |

### `auth.UserClaims`, `auth.UserLogins` y `auth.UserTokens` *(de ASP.NET Identity)*
| Tabla | Clave | Relación | Para qué |
|---|---|---|---|
| `UserClaims` | `Id` | `UserId` **FK** → `auth.Users` (`Cascade`) | Datos sueltos de la cuenta |
| `UserLogins` | `LoginProvider` + `ProviderKey` | `UserId` **FK** → `auth.Users` (`Cascade`) | Entrada con otro proveedor |
| `UserTokens` | `UserId` + `LoginProvider` + `Name` | `UserId` **FK** → `auth.Users` (`Cascade`) | Claves del segundo factor |

Las crea y las maneja Identity.

### `auth.AccessRoles`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Name` | `string(70)` | NOT NULL | `Recepción`, `Bell Desk / Equipaje` |
| `Description` | `string(180)` | NOT NULL | |
| `Color` | `string(20)` | NOT NULL | Clave del tema: `primary`, `info`, `purple`… |
| `IsSystem` | `bool` | NOT NULL | «Administrador»: acceso total, no se edita ni se borra |
| `CreatedAtUtc` | `DateTime` → `datetime2(3)` | DEFAULT `SYSUTCDATETIME()` | Orden de la pantalla |

**UNIQUE** (`PropertyId`, `Name`). **UNIQUE** (`PropertyId`) `WHERE IsSystem = 1`:
un solo perfil de sistema por propiedad. Filtro global por `PropertyId`.

### `auth.AccessRoleGrants`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `RoleId` | `Guid` | **PK**, **FK** → `auth.AccessRoles` (`Cascade`) | |
| `Module` | `string(40)` | **PK** | Clave de `ModuleAccess.Keys`: `bookings`, `payments`, `users`… |
| `CanView` | `bool` | NOT NULL | |
| `CanEdit` | `bool` | NOT NULL | |
| `CanCritical` | `bool` | NOT NULL | |

**CHECK** `CK_AccessRoleGrants_ViewFirst`: `CanView = 1 OR (CanEdit = 0 AND CanCritical = 0)`.
Un módulo sin fila es un módulo sin acceso. `Module` no es FK: los módulos son
código. Es la **sexta excepción** a la regla de no navegar en un filtro global.

**Cómo se usa.** Cada pantalla lleva `[Authorize(Policy = "module:{clave}:view")]`.
Un manejador lee la matriz del usuario de esta tabla (no de la cookie), con 30 s
de caché que la pantalla de Usuarios invalida al guardar. Hoy se aplica Ver en
todo el panel; Editar y Críticas, solo en Usuarios y roles.

### `auth.UserAccessExceptions` *(Excepciones por persona)* — 14 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `UserId` | `Guid` | **PK**, **FK** → `auth.Users` (`Cascade`) | La persona |
| `Module` | `string(40)` | **PK** | Clave de `ModuleAccess.Keys` |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`), índice | Filtro global |
| `CanView` / `CanEdit` / `CanCritical` | `bool` | CHECK `CK_UserAccessExceptions_ViewFirst` | Lo que puede en ese módulo **en lugar** de lo del perfil. Los tres en falso quitan el módulo |
| `Reason` | `string(200)` | NOT NULL | Motivo obligatorio |
| `GrantedByUserId` / `GrantedByName` | `Guid?` / `string(150)` | sin FK | Quién la dio, con el nombre copiado |
| `CreatedAtUtc` | `datetime2(3)` | DEFAULT `SYSUTCDATETIME()` | |
| `ExpiresAtUtc` | `datetime2(3)?` | NULL | Fin del día de vencimiento; `NULL` = no vence. Vencida deja de contar sin borrarse |

La lee `AccessGrantCache` junto con la matriz del perfil. Detalle en `docs/technical/modules/users-and-roles.md`.

### `auth.AuditEntries`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `ActorUserId` | `Guid?` | **FK** → `auth.Users` (`SetNull`) | `NULL` si la cuenta se borró |
| `ActorName` | `string(150)` | NOT NULL | Copia al escribir |
| `ActorRole` | `string(70)` | NOT NULL | Copia al escribir |
| `Module` | `string(40)` | NOT NULL | `Usuarios` |
| `Action` | `string(500)` | NOT NULL | |
| `AtUtc` | `DateTime` → `datetime2(3)` | DEFAULT `SYSUTCDATETIME()` | |

Índice (`PropertyId`, `AtUtc`). Filtro global por `PropertyId`. Hoy solo
escribe Usuarios y roles.

---

## 2. Esquema `core` (Hospitality, Inventario, Tarifas, Reservas y Pagos)

### `core.Properties`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador de la propiedad |
| `Name` | `string(150)` | NOT NULL | Nombre comercial del hotel/resort |
| `Slug` | `string(100)` | **UNIQUE**, NOT NULL | Identificador URL/API |
| `ThemeKey` | `string(50)` | NOT NULL | `aura-cabanas`, `auralps-beach`, `aurea`, `coastal-almanac` |
| `DefaultCurrency` | `char(3)` | NOT NULL | `MXN`, `USD`, `EUR` |
| `DefaultLanguage` | `char(2)` | NOT NULL | `es`, `en` |
| `TaxRatePercent` | `decimal(5,2)` | NOT NULL | Impuesto por defecto (ej. `16.00`) |
| `DepositPercent` | `decimal(5,2)` | NOT NULL | Anticipo requerido (ej. `30.00`) |
| `WhatsAppEnabled` | `bool` | NOT NULL | Switch MX / Europa |
| `WhatsAppNumber` | `string(30)?` | NULL | Número de concierge |
| `CheckInTime` | `TimeOnly` | NOT NULL | Ej. `15:00` |
| `CheckOutTime` | `TimeOnly` | NOT NULL | Ej. `12:00` |
| `IsActive` | `bool` | NOT NULL | Estado de la propiedad |
| `LongStayMinNights` | `int` | NOT NULL, default `7`, 2–365 | Noches desde las que aplica el descuento por estancia larga |
| `LongStayPercent` | `decimal(5,2)` | NOT NULL, default `8.00`, 0–50 | Descuento por estancia larga sobre el hospedaje; `0` lo apaga |
| `BookingCodeLetters` | `string(5)` | NOT NULL, 2–5 de `A-Z0-9` | Letras de los códigos de reserva. Las propiedades anteriores al 26 dic 2026 conservan `AUR` |
| `MarketArea` | `string(80)?` | | Dónde se buscan los competidores, ej. «Zacatlán, Puebla» |
| `WebsiteUrl` | `string(300)?` | | La web propia del negocio. Que la use lo dice `use:cms` en `core.PropertyModules` |
| `BookingCodeWithYear` | `bool` | NOT NULL | Si el código lleva el año (`CAB-2026-0001`) o no (`CAB-0001`) |
| `BrandColor` | `char(7)?` | NULL, `#RRGGBB` en mayúsculas | Color del negocio que sustituye al primario de la plantilla; `NULL` = el de AuraStay (`#0F766E`) |

`CK_Properties_LongStay` acota las dos columnas. Las escribe la pantalla
Propiedad: los ajustes piden *Propiedad · editar* y el descuento además
*Tarifas · editar*. El alta de reservas lo vuelve a leer al guardar y rechaza
una cotización hecha con otro porcentaje.

`CK_Properties_BookingCodeLetters` acota las letras. Las escribe la pantalla
Propiedad, que además rechaza las que ya usa el sistema (`EQ`, `OP`, `SRV`…).

`CK_Properties_BrandColor` solo deja pasar `#` y seis dígitos hexadecimales en
mayúsculas (con intercalación binaria, porque la de la base no distingue
mayúsculas). Lo escribe Configuración › Apariencia con el mismo permiso que la
ficha de Propiedad (*Propiedad · editar*); `BrandRules` lo normaliza antes.

### `core.PropertyModules` *(Feature flags normalizados por cliente)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK, FK** → `core.Properties` | Propiedad |
| `ModuleKey` | `string(40)` | **PK** | `hospitality`, `cms`, `events`, `restaurant`, `notifications` |
| `IsEnabled` | `bool` | NOT NULL | Activa/oculta módulo en Vyzor y API |

**Qué lee el código (8 de diciembre de 2026):** solo la fila `cms`. Sin ella
activa, el CMS no aparece y sus rutas quedan denegadas incluso para Admin. La
escribe SuperAdmin en *Módulos contratados* (`/admin/modules`), que crea la
fila si falta y deja el cambio en `auth.AuditEntries`. Las demás claves siguen
sin leerse: sus módulos ya tienen pantallas en uso y conectarlas los ocultaría
a todos. Ver [Common/Modules](docs/technical/common/modules.md).

### `core.PropertyLogos` *(Las imágenes de la marca; migraciones `AddPropertyBranding`, `AddBrandStudio` e `ImagesToCloudinary`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK, FK** → `core.Properties` (`Cascade`) | Propiedad |
| `Variant` | `string(10)` | **PK** | `wide` (horizontal: menú abierto y cabecera), `square` (menú contraído, favicon, tickets y centro de los QR) o `cover` (foto del login y del portal) |
| `ContentType` | `string(20)` | NOT NULL, `image/png` · `image/jpeg` · `image/webp` | Tipo detectado por la firma del archivo, no por la extensión |
| `Content` | `varbinary(max)?` | | Solo logos de antes de Cloudinary, hasta que el arranque los sube; lo nuevo no lo escribe |
| `PublicId` | `string(255)?` | `CK_PropertyLogos_Stored`: hay `Content` o `PublicId` | `public_id` de la imagen en Cloudinary |
| `Version` | `long` | NOT NULL | Versión de Cloudinary, que va en la URL |
| `SizeBytes` | `int` | 1 B – 1 MB; `cover` hasta 4 MB | Tamaño |
| `UploadedAtUtc` | `datetime2(3)` | NOT NULL | Hora de subida; va en `?v=` para invalidar la caché del navegador |
| `UploadedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién lo subió |

En Cloudinary, como todas las imágenes, desde el 8 de diciembre de 2026; en la
base queda la referencia. **SVG no** (es texto y puede llevar código). La ruta
sin sesión `/branding/{propiedad}/logo/{wide|square|cover}` redirige a
Cloudinary (o sirve los bytes si el logo aún no se subió), con
caché pública de un día, solo si la propiedad está activa. El nombre de la tabla
se quedó de cuando solo había logos.

### `core.PropertyBrandSettings` *(El resto de la marca; migraciones `AddBrandStudio` y `AppearanceEssentials`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK, FK** → `core.Properties` (`Cascade`) | Una fila por propiedad; sin fila, la marca de AuraStay |
| `LoginCover` | `string(12)` | `resort` · `forest` · `boutique` · `custom` | `custom` = la imagen `cover` de `PropertyLogos` |
| `LoginTitle` / `LoginSubtitle` | `string(120)` / `string(180)` | NOT NULL | Textos del login; vacío = sin texto |
| `PortalWelcome` | `string(220)` | NOT NULL | Bienvenida del portal del huésped |
| `WifiName` / `WifiPassword` | `string(32)` / `string(63)` | NOT NULL | Red de los huéspedes; el portal la enseña solo después del PIN. Vacía = no aparece |
| `PortalQuickMessages` | `List<string>` / `nvarchar(max)` | NOT NULL, JSON | Botones de mensaje rápido, hasta 8 |
| `PortalPhones` | `List<PortalPhoneLine>` / `nvarchar(max)` | JSON `[{Area, Number}]` | Teléfonos útiles, hasta 5 |
| `TicketBusinessName` | `string(80)` | NOT NULL | Vacío = el nombre de la propiedad |
| `TicketContact` / `TicketFooter` | `string(140)` / `string(240)` | NOT NULL | Dirección y teléfono · pie del ticket (admite saltos de línea) |
| `TicketWidthMm` | `byte` | `58`, `80` | Ancho del papel. Es del negocio; una impresora distinta se resolvería en Dispositivos |
| `QrFrameText` | `string(40)` | NOT NULL | Texto del marco, fuera del patrón |
| `MenuPhrase` | `string(120)` | NOT NULL | Frase de la carta pública; vacía = sin frase |
| `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | Último guardado |
| `UpdatedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién guardó |

La escribe Configuración › Apariencia con *Apariencia · editar* (`BrandingService.SaveAsync`),
junto con `Properties.BrandColor`: si un valor no pasa `BrandDefaults.Validate`, no se guarda
ninguno. Subir la portada pone `LoginCover = 'custom'`; quitarla la devuelve.

### `core.Categories` *(Categorías de los cinco catálogos; migración `CatalogCategories`, antes `core.UnitCategories`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Catalog` | `CategoryCatalog` → `string(20)` | NOT NULL, **UNIQUE** (`PropertyId`, `Catalog`, `Name`) | `units`, `dishes`, `services`, `supplies`, `lost_items`, `meal_services` |
| `Name` | `string(80)` | NOT NULL | Ej. `Suite`, `Entradas`, `Blancos` |
| `Tone` | `CategoryTone` → `string(10)` | NOT NULL | `blue`, `peach`, `green`, `lilac`, `sand`, `pink` |
| `SortOrder` | `int` | NOT NULL | Orden en formularios, filtros, carta y portal |
| `DoorStyle` | `string(10)` | NULL | La puerta del panel de inicio elegida a mano: `standard`, `premium` o `suite`. `NULL` = se deduce del precio de sus unidades (`DoorRules.Styles`). Añadida el 15 de diciembre de 2026 (migración `CategoryDoorStyle`). Solo en `units` |

Se borra de verdad, sin `IsDeleted`: antes hay que pasar sus artículos a otra.

### `core.Subcategories` *(Un solo nivel, opcional)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `CategoryId` | `Guid` | **FK** → `core.Categories` | Su categoría |
| `Name` | `string(80)` | NOT NULL | Ej. `Frías`, `Toallas` |
| `SortOrder` | `int` | NOT NULL | Orden dentro de la categoría |

### `core.Units` *(Habitaciones / Suites / Cabañas)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador de la unidad |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `UnitCategoryId` | `Guid` | **FK** → `core.Categories` | Categoría |
| `SubcategoryId` | `Guid?` | **FK** → `core.Subcategories` (`SET NULL`) | Subcategoría, opcional |
| `Name` | `string(150)` | NOT NULL | Ej. `Suite Aura`, `Cabaña Coral` |
| `Slug` | `string(150)` | **UNIQUE (PropertyId, Slug)** | URL pública |
| `Description` | `string(1500)?` | NULL | Descripción corta |
| `BasePrice` | `decimal(12,2)` | NOT NULL | Tarifa base por noche |
| `MinPrice` | `decimal(12,2)?` | NULL, **CHECK** > 0 y ≤ `MaxPrice` | Lo menos que se acepta en una oferta |
| `MaxPrice` | `decimal(12,2)?` | NULL, **CHECK** > 0 | Lo más que se cobra en fechas fuertes |
| `MaxAdults` | `int` | NOT NULL | Capacidad máxima adultos |
| `MaxChildren` | `int` | NOT NULL | Capacidad máxima niños |
| `AreaSqm` | `int?` | NULL | Superficie en $m^2$ |
| `Status` | `string(20)` | NOT NULL | `active`, `maintenance`, `inactive` |
| `IsDeleted` | `bool` | NOT NULL | Soft delete |
| `RowVersion` | `byte[]` | **ConcurrencyToken** | Control optimista EF Core |

### `core.UnitImages` *(Galería ordenada)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad |
| `ImageUrl` | `string(500)` | NOT NULL | URL en Storage/CDN |
| `AltText` | `string(150)?` | NULL | Texto SEO/accesibilidad |
| `IsCover` | `bool` | NOT NULL | Foto principal |
| `SortOrder` | `int` | NOT NULL | Posición en galería |

### `core.Amenities`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Name` | `string(80)` | NOT NULL | Nombre de la amenidad |
| `IconKey` | `string(50)?` | NULL | Clave de ícono en UI |

### `core.UnitAmenities` *(Relación N:M)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `UnitId` | `Guid` | **PK, FK** → `core.Units` | Unidad |
| `AmenityId` | `Guid` | **PK, FK** → `core.Amenities` | Amenidad |

### `core.LocalEvents` *(Ferias de la Zona)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **INDEX** con `StartDate` | Propiedad |
| `Name` | `string(80)` | NOT NULL | Ej. `Feria del pueblo` |
| `StartDate` / `ThroughDate` | `DateOnly` | **CHECK** `ThroughDate >= StartDate` | Primer y último día |
| `Demand` | `string(10)` | NOT NULL | `medium`, `high` |
| `Place` | `string(120)?` | NULL | Dónde es |
| `Details` | `string(200)?` | NULL | Lo que anuncian |
| `SourceUrl` | `string(400)?` | NULL | Enlace del anuncio |

### `core.PostPlanMarks` *(Publicaciones del Plan ya Hechas)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Propiedad |
| `LocalEventId` | `Guid?` | **FK** → `core.LocalEvents` (`Cascade`) | La feria; `NULL` si es un festivo |
| `SeasonName` / `SeasonStart` | `string(80)` / `DateOnly` | NOT NULL | La fecha fuerte. Los festivos se calculan y no tienen registro al que apuntar |
| `Step` | `string(10)` | NOT NULL | `announce`, `show`, `price`, `last_call`, `arrive` |
| `DoneByUserId` | `Guid` | **FK** → `auth.Users` (`Restrict`) | Quién la publicó |
| `DoneAtUtc` | `datetime2(3)` | NOT NULL | Cuándo |

**UNIQUE** (`PropertyId`, `SeasonStart`, `SeasonName`, `Step`).

### `core.Competitors` *(Alojamientos con los que se Compara)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **INDEX** | Propiedad |
| `Name` | `string(80)` | NOT NULL | Nombre |
| `WeekendPrice` | `decimal(12,2)` | **CHECK** > 0 | Una noche de fin de semana |
| `PriceSeenAtUtc` | `datetime2(3)` | NOT NULL | Cuándo se vio ese precio |
| `SourceToken` | `varchar(300)` | NULL | Cómo lo identifica el proveedor de precios. NULL: a mano |
| `CheckedAtUtc` | `datetime2(3)` | NULL | Última consulta, con o sin precio |

### `core.ZonePosts` *(Publicaciones Guardadas de la Zona)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **UNIQUE** con `Url`, **INDEX** con `PostedOn` | Propiedad |
| `Network` | `string(10)` | NOT NULL | `instagram`, `facebook`, `tiktok` |
| `Url` | `varchar(400)` | NOT NULL | Dirección limpia. El video no se guarda |
| `Topic` / `Note` | `string(40)?` / `string(200)?` | | De qué trata y qué llamó la atención |
| `IsOwn` | `bool` | **CHECK** sin `CompetitorId` | La publicó el alojamiento |
| `CompetitorId` | `Guid?` | **FK** → `core.Competitors`, `SET NULL` | De qué competidor es |
| `PostedOn` | `DateOnly` | NOT NULL | Cuándo se publicó |
| `CreatedAtUtc` | `datetime2(3)` | NOT NULL | Cuándo se guardó |

### `core.FollowedSources` *(Cuentas y Hashtags que se Siguen)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Network` / `Handle` / `IsHashtag` | `string(10)` / `string(80)` / `bool` | **UNIQUE** con `PropertyId` | Red y nombre, sin `@` ni `#` |

### `core.PriceDecisions` *(Ideas de Precio Decididas)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **INDEX** con `EndDate` | Propiedad |
| `UnitId` | `Guid` | **FK** → `core.Units`, **Cascade** | Unidad |
| `Kind` | `string(10)` | NOT NULL | `gap`, `market`, `fair` |
| `StartDate` / `EndDate` | `DateOnly` | **CHECK** `EndDate > StartDate` | Primera noche y día de salida |
| `PreviousAmount` | `decimal(12,2)` | **CHECK** ≥ 0 | Lo que costaban esas noches |
| `PricePerNight` | `decimal(12,2)` | **CHECK** > 0 | El precio decidido |
| `IsApproved` | `bool` | NOT NULL | Aprobada o descartada |
| `RateRuleId` | `Guid?` | sin **FK** | La regla creada. Se puede borrar desde Reglas de tarifa |
| `DecidedByUserId` | `Guid` | **FK** → `auth.Users` | Quién decidió |
| `DecidedAtUtc` | `datetime2(3)` | NOT NULL | Cuándo |

### `core.RateRules` *(Reglas de Tarifa)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad (denormalizado: sección 8.3) |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad a la que aplica |
| `Name` | `string(120)` | NOT NULL | Ej. `Temporada Alta Invierno` |
| `StartDate` | `DateOnly` | NOT NULL | Primera noche cubierta |
| `ThroughDate` | `DateOnly` | NOT NULL | **Última noche cubierta, incluida** (`>= StartDate`) |
| `PriceOverride` | `decimal(12,2)` | NOT NULL | Tarifa por noche que sustituye a `Units.BasePrice` |
| `MinNights` | `int` | NOT NULL | Estancia mínima |
| `DaysOfWeekMask` | `byte` | NOT NULL | Bitmask `1..127`, lunes en el bit 0 (ver Convenciones) |
| `Priority` | `int` | NOT NULL | Mayor prioridad gana en traslapes |
| `IsActive` | `bool` | NOT NULL | Switch activo/inactivo |
| `CreatedByUserId` | `Guid` | **FK** → `auth.Users` | Quién la dio de alta; la tabla de la vista lo muestra |
| `CreatedAtUtc` | `DateTime` | NOT NULL | **Desempata traslapes a igual prioridad** |

**`ThroughDate` es inclusiva y por eso no se llama `EndDate`.** En `Bookings` y `ManualBlocks` el extremo final es exclusivo porque marca una salida; una temporada no es una estancia. Tres columnas de aspecto gemelo con dos convenios es justo el escenario en el que se cobra una noche de más, así que el nombre distinto es deliberado.

**`CreatedAtUtc` es regla de negocio, no auditoría.** El traslape se resuelve por **mayor `Priority`** y, a igual prioridad, **por la más reciente**. Sin esa columna el precio queda a merced del orden que devuelva el servidor, y ese orden cambia al editar cualquiera de las dos reglas: el mismo hotel cobraría distinto antes y después de corregir una errata. Dos consecuencias obligatorias al mapear:

* **`CreatedAtUtc` no se refresca al editar.** Hacerlo daría ventaja a una regla solo por haberla retocado.
* El orden de resolución es `Priority DESC, CreatedAtUtc DESC`, y tiene que ser **el mismo** que redacta el aviso de traslape del formulario. Si el aviso lo calcula otro camino, aviso y cobro pueden discrepar — y el aviso es exactamente lo que la gente usa para decidir qué prioridad poner.

**Una temporada que cubre N unidades son N filas** y nada las ata: no hay `RateRuleGroupId`. Es coherente con la pantalla, que ya trata cada fila como independiente, pero gerencia pedirá «cambia la temporada alta» y serán N ediciones. Si eso estorba, el grupo se añade después sin tocar la resolución de precio.

### `core.Addons` *(Servicios Premium)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Name` | `string(150)` | NOT NULL | Ej. `Traslado Privado`, `Cena en Playa` |
| `Description` | `string(500)?` | NULL | Detalle del servicio |
| `Price` | `decimal(12,2)` | NOT NULL | Precio vigente |
| `PricingType` | `string(20)` | NOT NULL | `per_stay`, `per_night`, `per_guest` |
| `IsActive` | `bool` | NOT NULL | Disponible para venta |

### `core.PromoCodes` *(Cupones)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Code` | `string(50)` | **UNIQUE (PropertyId, Code)** | Código en mayúsculas |
| `DiscountType` | `string(20)` | NOT NULL | `percentage`, `fixed` |
| `DiscountValue` | `decimal(12,2)` | NOT NULL | Valor del descuento |
| `MinNights` | `int` | NOT NULL | Mínimo de noches |
| `ValidFrom` | `DateOnly` | NOT NULL | Inicio de vigencia |
| `ValidTo` | `DateOnly` | NOT NULL | Fin de vigencia |
| `MaxUses` | `int?` | NULL | Límite de usos (`NULL` = ilimitado) |
| `CurrentUses` | `int` | NOT NULL | Contador actual |
| `IsActive` | `bool` | NOT NULL | Activo/inactivo |
| `RowVersion` | `byte[]` | **ConcurrencyToken** | Evita exceder `MaxUses` |

### `core.Guests` *(Huéspedes)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `FirstName` | `string(100)` | NOT NULL | Nombre |
| `LastName` | `string(100)` | NOT NULL | Apellidos |
| `Email` | `string(150)` | **INDEX (PropertyId, Email)** | Correo de contacto |
| `PhoneNational` | `string(20)?` | NULL | **Número nacional pelado**, sin lada ni separadores (`5512345678`) |
| `PhoneCountryCode` | `char(2)?` | NULL | ISO-2 del **país del teléfono** (`MX`, `ES`, `US`): fija la lada, cuántos dígitos son válidos y cómo se agrupa al mostrarlo |
| `NationalityCode` | `char(2)?` | NULL | ISO-2 de la **nacionalidad del huésped**. Dato distinto del anterior: un mexicano puede traer número de EE. UU. |
| `Notes` | `string(500)?` | NULL | Preferencias / VIP / alergias |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de registro |

### `core.Bookings` *(Reservaciones)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad reservada |
| `GuestId` | `Guid?` | **FK** → `core.Guests` | `NULL` solo si vino por iCal sin datos |
| `PromoCodeId` | `Guid?` | **FK** → `core.PromoCodes` | Cupón aplicado (opcional) |
| `BookingCode` | `string(20)` | **UNIQUE (PropertyId, BookingCode)**, NOT NULL | Ej. `AUR-2026-0042`; las letras y el año salen de `core.Properties`. Único **por propiedad**, como el resto del esquema: dos resorts generando la misma serie chocarían con un único global |
| `Source` | `string(30)` | NOT NULL | `web`, `booking_ical`, `airbnb_ical`, `manual` |
| `ExternalUid` | `string(255)?` | **UNIQUE (UnitId, ExternalUid)** | UID de evento iCal (índice filtrado) |
| `IcalLastSeenAtUtc` | `DateTime?` | NULL | Última pasada de sincronización que **vio** este evento en el feed. `NULL` si no vino por iCal |
| `CheckIn` | `DateOnly` | NOT NULL | Fecha de llegada |
| `CheckOut` | `DateOnly` | NOT NULL | Fecha de salida (`> CheckIn`) |
| `Adults` | `int` | NOT NULL | Número de adultos |
| `Children` | `int` | NOT NULL | Número de niños |
| `Status` | `string(20)` | NOT NULL | `pending`, `confirmed`, `checked_in`, `checked_out`, `cancelled` |
| `Currency` | `char(3)` | NOT NULL | Moneda de la operación |
| `SubtotalAmount` | `decimal(12,2)` | NOT NULL | Suma de hospedaje |
| `AddonsAmount` | `decimal(12,2)` | NOT NULL | Suma de extras |
| `DiscountAmount` | `decimal(12,2)` | NOT NULL | Descuento aplicado |
| `TaxAmount` | `decimal(12,2)` | NOT NULL | Impuestos |
| `TaxRatePercent` | `decimal(5,2)` | NULL | Tasa de `TaxAmount` al reservar. `NULL` = reserva vieja de la que no se pudo saber |
| `LodgingTaxPercent` | `decimal(5,2)` | NULL | Tasa del impuesto de hospedaje sumado al reservar |
| `ServicesAmount` | `decimal(12,2)` | NOT NULL | Pedidos de `ops.ServiceOrders` entregados con cargo a la estancia. Columna propia y no sumada a extras: un extra se contrató al reservar, un desayuno se pidió el martes |
| `TotalAmount` | `decimal(12,2)` | NOT NULL | Total final. **Incluye `ServicesAmount`**: el saldo que cobra recepción es `TotalAmount - PaidAmount`, y si los servicios no entraran se cobrarían de menos |
| `PaidAmount` | `decimal(12,2)` | NOT NULL | Total cobrado (actualizado con `Payments`) |
| `LanguageCode` | `char(2)?` | NULL | Idioma de los correos al huésped: `es`, `en`, `fr`, `de`. `NULL` = el del alojamiento |
| `SpecialRequests` | `string(1000)?` | NULL | Notas de la estancia |
| `CreatedByUserId` | `Guid?` | **FK** → `auth.Users` | `NULL` si fue web/iCal |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de creación |
| `UpdatedAtUtc` | `DateTime` | NOT NULL | Última modificación |
| `RowVersion` | `byte[]` | **ConcurrencyToken** | Protege transiciones de estado |

**CHECK** `CK_Bookings_Amounts`: ningún importe de la reserva, incluido `PaidAmount`, puede ser negativo.

### `core.BookingGuests` *(Acompañantes con nombre)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `BookingId` | `Guid` | **FK** → `core.Bookings` | Reserva |
| `Name` | `string(150)` | NOT NULL | Nombre de la persona alojada |
| `IsChild` | `bool` | NOT NULL | Menor de edad |
| `SortOrder` | `int` | NOT NULL | Orden de captura |

El titular **nunca** aparece aquí: vive en `core.Guests` a través de `Bookings.GuestId`, y esta tabla es solo quién más entra a la unidad, que es lo que recepción necesita en el check-in.

La lista puede estar **incompleta** a propósito: los nombres se capturan cuando se tienen, y la ocupación que manda para tarifa y capacidad sigue siendo `Bookings.Adults + Children`. De ahí sale el aviso de «faltan N nombres» de la vista, que es `Adults + Children - (1 + COUNT(*))`. Por eso **no** hay `CHECK` que ate el número de filas a la ocupación: rompería el caso normal.

### `core.BookingNightlyRates` *(Snapshot noche por noche)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `BookingId` | `Guid` | **FK** → `core.Bookings` | Reserva |
| `StayDate` | `DateOnly` | **UNIQUE (BookingId, StayDate)** | Fecha de esa noche |
| `RateAmount` | `decimal(12,2)` | NOT NULL | Tarifa cobrada esa noche |
| `AppliedRuleName` | `string(120)` | NOT NULL | `Tarifa Base` o nombre de la `RateRule` |

**Desde el 3 de diciembre de 2026 dice la verdad para las altas nuevas.** Antes
el alta escribía la tarifa promedio en todas las noches con «Tarifa Base».
Ahora cada noche guarda lo que cotizó `BookingQuoteEngine` con
`core.RateRules` —la regla ganadora y su importe— y `BookingService` se niega
a guardar si las reglas cambiaron entre cotizar y dar de alta. Las reservas
sembradas y las anteriores conservan sus filas planas.

### `core.BookingAddons` *(Extras contratados en la reserva — N:M con snapshot)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `BookingId` | `Guid` | **FK** → `core.Bookings` | Reserva |
| `AddonId` | `Guid` | **FK** → `core.Addons` | Servicio del catálogo |
| `AddonNameSnapshot` | `string(150)` | NOT NULL | Nombre al momento de compra |
| `UnitPriceSnapshot` | `decimal(12,2)` | NOT NULL | Precio unitario histórico |
| `Quantity` | `int` | NOT NULL | Cantidad (noches, personas o 1) |
| `LineTotal` | `decimal(12,2)` | NOT NULL | Total de la línea |

### `core.BookingStatusHistory` *(Bitácora de transiciones)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `BookingId` | `Guid` | **FK** → `core.Bookings` | Reserva |
| `FromStatus` | `string(20)?` | NULL | Estado anterior. `NULL` en el alta |
| `ToStatus` | `string(20)` | NOT NULL | Estado nuevo |
| `ChangedByUserId` | `Guid?` | **FK** → `auth.Users` | `NULL` si fue web, webhook o iCal |
| `Reason` | `string(300)?` | NULL | Motivo de cancelación o nota de la transición |
| `ChangedAtUtc` | `DateTime` | **INDEX (BookingId, ChangedAtUtc)** | Cuándo ocurrió |

`Bookings.RowVersion` protege la **carrera** entre dos transiciones simultáneas, pero no deja rastro de ninguna: sin esta tabla nadie sabe quién hizo el check-in, cuándo, ni por qué se canceló. En recepción esa pregunta se hace a diario, y el SPEC pide tests de estados sobre `BookingLifecycleService`. Es append-only: una fila no se actualiza ni se borra nunca.

### `core.BookingLocks` *(Concurrencia en Checkout)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad (denormalizado: sección 8.3) |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad bloqueada |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` | Reserva `pending` asociada |
| `SessionId` | `string(120)` | NOT NULL | Sesión de checkout |
| `CheckIn` | `DateOnly` | NOT NULL | Inicio |
| `CheckOut` | `DateOnly` | NOT NULL | Fin (`> CheckIn`) |
| `ExpiresAtUtc` | `DateTime` | **INDEX**, NOT NULL | Expira en 10–15 min |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Creación |

### `core.ManualBlocks` *(Bloqueos Manuales)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad bloqueada |
| `StartDate` | `DateOnly` | NOT NULL | Inicio del bloqueo |
| `EndDate` | `DateOnly` | NOT NULL | Fin del bloqueo (`> StartDate`) |
| `Reason` | `string(30)` | NOT NULL | `maintenance`, `deep_clean`, `owner_use`, `internal`, `private_event`, `seasonal_close` — **seis**, ver abajo |
| `Notes` | `string(500)?` | NULL | Detalle operativo |
| `ExportToIcal` | `bool` | NOT NULL | Si el bloqueo sale también en el `.ics` que exportamos a las OTAs |
| `CreatedByUserId` | `Guid` | **FK** → `auth.Users` | Staff que creó el bloqueo |
| `ReleasedAtUtc` | `DateTime?` | NULL | **Solo auditoría**: se liberó antes de lo previsto. Ninguna consulta de disponibilidad lo lee |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de creación |
| `IcalFeedId` | `Guid?` | **FK** → `core.IcalFeeds` (sin cascada), **INDEX**, `CHECK (IcalFeedId IS NULL OR Reason = 'external_ical')` | El feed que lo trajo. Cada sincronización reemplaza los suyos; borrar el feed borra los futuros y deja los pasados sin feed |
| `ExternalUid` | `string(255)?` | NULL | `UID` del evento en el `.ics` remoto: lo que evita duplicarlo entre vueltas |

**`external_ical`** (migración `IcalImportedBlocks`) lo escribe solo la sincronización iCal (`IcalFeedSync`): no se elige en el modal, no se edita y no se libera a mano. Sale también en el `.ics` exportado, para que lo vendido en una OTA bloquee las demás. Sin cascada desde `IcalFeeds` porque SQL Server rechaza dos caminos de borrado desde `Units`.

**`internal` es el sexto motivo, y es el que da sentido a `ExportToIcal`.** Casi siempre el bloqueo sí se publica —una unidad en obra tampoco se vende por Booking o Airbnb—, pero las cortesías, el staff y el inventario que se guarda para recepción son bloqueos solo contables: publicarlos regalaría disponibilidad que sí existe. Sin `internal` en la lista, `ExportToIcal = false` se queda sin caso de uso.

**Liberar reescribe `EndDate`; `ReleasedAtUtc` solo cuenta que pasó.** Son dos operaciones distintas y la que toca depende de la fase:

| Fase del bloqueo | Qué se escribe | Por qué |
|---|---|---|
| No ha empezado (`StartDate > hoy`) | Se **borra la fila** | Nunca quitó nada de venta; un bloqueo de cero noches es basura en la tabla |
| En curso | `EndDate = hoy` **y** `ReleasedAtUtc` | Esas noches estuvieron fuera de venta de verdad y el KPI de inventario perdido tiene que seguir contándolas. Borrarlas falsearía la cifra que usa gerencia |
| Finalizado | Se **borra la fila** | No hay nada que devolver a la venta; lo que se pide es quitar el registro |

Con `EndDate` exclusivo, `EndDate = hoy` deja la unidad vendible **esa misma noche**, que es lo que pide recepción cuando la obra acaba antes. La alternativa —dejar `EndDate` intacto y restar `ReleasedAtUtc` al consultar— obligaría a que disponibilidad, el tape chart, el exportador de iCal y los KPIs repitieran la misma resta, y el día que uno se olvide venderá una noche bloqueada. De ahí que `ReleasedAtUtc` **no entre en ninguna cláusula `WHERE` de disponibilidad**.

### `core.Payments` *(Pagos e Idempotencia de Webhooks)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad (acelera cortes) |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` | Reserva pagada. Opcional desde la migración `RestaurantTableOrders` (11 de diciembre de 2026): un cobro del restaurante no la lleva |
| `TableCheckId` | `Guid?` | **FK** → `restaurant.TableChecks`, `Restrict` | La cuenta de mesa que paga. Índice filtrado `IS NOT NULL`. Añadida el 11 de diciembre de 2026 |
| `InquiryId` | `Guid?` | **FK** → `events.PrivateEventInquiries`, `Restrict` | El evento privado que paga. Índice filtrado `IS NOT NULL` |
| `Provider` | `string(30)` | NOT NULL | `stripe`, `mercadopago`, `transfer`, `cash`, `pos_terminal` |
| `ProviderEventId` | `string(150)?` | **UNIQUE (Provider, ProviderEventId)** | Idempotencia webhook (filtrado) |
| `ProviderPaymentRef` | `string(150)?` | NULL | ID de cargo/transacción |
| `PaymentType` | `string(20)` | NOT NULL | `deposit`, `full`, `balance`, `refund`, `tip` |
| `Amount` | `decimal(12,2)` | NOT NULL | Monto del movimiento |
| `Currency` | `char(3)` | NOT NULL | Moneda |
| `Status` | `string(20)` | NOT NULL | `pending`, `succeeded`, `failed`, `refunded` |
| `RecordedByUserId` | `Guid?` | **FK** → `auth.Users` | `NULL` si fue webhook; staff si fue en recepción |
| `ApprovedByUserId` | `Guid?` | **FK** → `auth.Users`, `Restrict` | Quien autorizó con su PIN, distinto de quien lo pidió (`RecordedByUserId`): un reembolso hecho desde Pagos o, desde el 15 de diciembre de 2026, un cobro fechado en otro día por alguien sin el permiso crítico de Pagos. Índice filtrado `IS NOT NULL`. Añadida el 14 de diciembre de 2026 (migración `RefundApproval`) |
| `PaidAtUtc` | `DateTime` | NOT NULL | Fecha efectiva del pago |
| `CashShiftId` | `Guid?` | **FK** → `ops.CashShifts`, `Restrict` | El turno de caja abierto cuando recepción lo registró (efectivo, transferencia, terminal). **Se sella al escribir, no se deduce de `PaidAtUtc`**, que quien cobra puede fechar en el pasado. `null` en pasarelas, semilla y lo cobrado sin caja abierta. Índice filtrado `IS NOT NULL`. Añadida el 3 de diciembre de 2026 |

**CHECK** `CK_Payments_Amount`: `Amount > 0`. Un reembolso también se guarda en positivo y lo distingue `PaymentType`.

**CHECK** `CK_Payments_Owner`: un cobro es de una estancia (`BookingId`), de una cuenta de mesa (`TableCheckId`) **o** de un evento privado (`InquiryId`): exactamente uno. Si un cobro del restaurante llevara también la reserva, `Booking.PaidAmount` lo sumaría como pago de la estancia.

**`tip`** es la propina de una cuenta de mesa: entra al corte de su turno de caja (efectivo o terminal) pero no es ingreso. El panel de inicio y Reportes la dejan fuera.

### `core.PropertyBilling`, `core.Invoices` y `core.InvoiceLines` *(Facturación)*

Migración `Invoicing`. `PropertyBilling` guarda los datos fiscales del negocio, una fila por propiedad, sin certificados ni contraseñas. `Invoices` es una foto de la factura: cuenta (`BookingId` **o** `TableCheckId`, `CK_Invoices_Owner`), emisor, cliente e importes, que deben sumar (`CK_Invoices_Amounts`). Índices únicos: una sola factura sin descartar por cuenta. `Status`: `prepared` o `discarded`. `InvoiceLines` son sus renglones (`Cascade`).

Migración `InvoiceCorrections`. `PropertyBilling` añade `Events` (`at_end`, `per_payment`, `never`), `GlobalPeriod` (`day`, `week`, `month`) y lo público del sello: `SealTaxId`, `SealSerial`, `SealExpiresAtUtc`, quién lo comprobó y cuándo. `Invoices` añade `Type` (`invoice`, `global`, `credit_note`), el estado `cancelled` con su motivo, quién y cuándo, `OriginalInvoiceId` (la que corrige), `InquiryId` y `PaymentId` (eventos y reembolsos) y el periodo de la global. En la global, la cuenta de cada venta está en su renglón. Los índices únicos solo miran las preparadas, así que una cancelada libera la cuenta.

Migración `InvoiceParts`: `Invoices.Part` (`int`, 1 por defecto) numera los documentos de una cuenta y entra en los índices únicos.

Migración `InvoiceAddendas`: `core.InvoiceAddendas` guarda las empresas que piden datos extra, una por identificador fiscal y propiedad, con sus datos en JSON (`Fields`). `Invoices.Extras` (JSON) conserva los que llevó cada factura.

Migración `InvoiceStamps`: `core.InvoiceStamps` guarda el envío a timbrar, una fila por factura (`InvoiceId`, `Cascade`). `State`: `sending`, `waiting`, `stamped` o `rejected`. `SendKey` evita timbrar dos veces; `SignedFile` es lo que se manda y `StampedFile`, lo que volvió. `FiscalId` es único. `CK_InvoiceStamps_Stamped`: solo la timbrada lleva archivo, folio y fecha. `NextAttemptAtUtc` vacío significa que ya hay respuesta. No guarda el sello ni su contraseña.

Migración `InvoiceCancellations`: `core.InvoiceCancellations` guarda cada vez que se pide cancelar una factura timbrada, con motivo, quién la pidió, la solicitud firmada (`SignedFile`), el acuse (`Receipt`) y la respuesta. `State`: `held`, `sending`, `asking`, `refused`, `failed`, `kept` o `cancelled`. `ReplacementInvoiceId` es la que ocupa su lugar. `UX_InvoiceCancellations_Moving`: una sola solicitud en marcha por factura. `Invoices.IsSuperseded` marca la que tiene otra en camino, y los índices únicos por cuenta la dejan fuera.

Migración `PropertySeals`: `core.PropertySeals` guarda el sello con que firma el negocio, una fila por propiedad: `TaxId`, `Content` (certificado, llave y contraseña, cifrados) y quién lo cargó y cuándo. La clave que lo abre no está en la base.

Migración `SealPermission`: solo datos. Crea el perfil «Contador», con el permiso `seal`, en cada negocio que no tenga uno con ese nombre.

Migración `SalesPlatforms`: `core.PropertyPlatforms` guarda las plataformas que usa el negocio, con clave propiedad y `Source` (el mismo de la reserva): `Collection` (`hotel`, `platform`, `resale`) y `PaysLodgingTax`. El origen de la reserva añade `expedia`.

Migración `TaxSettings`: `PropertyBilling` añade `Sells` (`both`, `lodging`, `restaurant`), `BorderNotice` y `LodgingTaxLaw`; `Properties` añade `MealsPerGuestNight`; `Bookings` añade `MealsAmount`, `0` en las que ya existían.

Migración `InvoicePdfRequest`: `PropertyBilling` añade el PDF propio que pide el negocio: `PdfRequestNotes`, cuándo y quién.

Migración `InvoiceLineTaxes`: `core.InvoiceLineTaxes` guarda los impuestos de cada renglón (`Kind`: `vat` o `lodging_tax`; `Rate`, `BaseAmount`, `Amount`), con clave renglón, tipo y tasa, y se borra con él. Sustituye a `InvoiceLines.VatAmount` y `LodgingTaxAmount`, cuyos importes traslada. También añade las tasas de `Bookings`: toma la del negocio si reproduce el importe, si no un porcentaje entero, y si ninguna cuadra queda `NULL`.

Migración `InvoicePayment`: `Invoices.PaymentForm` y `PaymentMethod` guardan las claves oficiales de cómo se pagó, vacías en las anteriores, y `PaymentCard` (`credit` o `debit`) lo que se contestó sobre la tarjeta.

Migración `InvoiceCustomerData`: `core.InvoiceCustomerData` guarda los datos fiscales que mandó un cliente y el enlace con que se le pidieron, una fila por cuenta (`BookingId`, `TableCheckId`, `InquiryId` o `PaymentId`, `CK_InvoiceCustomerData_Owner`). `LinkToken` es único y distingue mayúsculas; `LinkChannel`: `whatsapp`, `email` o `copied`; `Origin`: `portal` o `link`. `ReceivedAtUtc` vacío significa que se siguen esperando.

La migración `LodgingTax` añade `Properties.LodgingTaxMode` (`none`, `included`, `added`), `Properties.LodgingTaxPercent` y `Bookings.LodgingTaxAmount`.

### `core.IcalFeeds` *(Sincronización OTAs)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `UnitId` | `Guid` | **FK** → `core.Units` | Unidad sincronizada |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad (denormalizado: sección 8.3) |
| `Platform` | `string(30)` | NOT NULL | `booking`, `airbnb`, `expedia`, `other` |
| `ImportUrl` | `string(1000)?` | NULL | URL `.ics` de la OTA |
| `ExportToken` | `string(64)` | **UNIQUE**, NOT NULL | Token para `/api/ical/{unitId}/{token}.ics` |
| `LastSyncedAtUtc` | `DateTime?` | NULL | Última ejecución exitosa |
| `LastSyncStatus` | `string(20)?` | NULL | `ok`, `error` |
| `LastSyncError` | `string(500)?` | NULL | Último error si falló |
| `IsActive` | `bool` | NOT NULL | Activo/pausado |

**Cómo se detecta una baja en la OTA.** Cada pasada escribe `Bookings.IcalLastSeenAtUtc` en las reservas que encontró en el feed. Una reserva de ese feed cuyo `IcalLastSeenAtUtc` quedó por detrás de `LastSyncedAtUtc` **desapareció del feed**, que es como las OTAs comunican una cancelación. Sin esa marca no hay forma de distinguir «se canceló» de «nunca estuvo», y la unidad se queda bloqueada para siempre por una reserva que ya no existe.

La baja **no se aplica si la última pasada falló** (`LastSyncStatus = 'error'`): un feed caído cancelaría de golpe todas las reservas de esa OTA.

---

## 3. Esquema `cms` (Contenido Web y Medios)

> **Modelo decidido el 8 de diciembre de 2026; migración `CmsContentModel`.**
> Sustituyó a `cms.CmsSections`, que nunca se escribió. Lo escribe
> `CmsSectionService` desde el 8 de diciembre de 2026. El
> porqué está en
> [notas técnicas del CMS](docs/technical/modules/cms.md#modelo-de-datos-del-sitio).

**Tres piezas, cada una en su sitio:**

- **El diseño vive en el código, no en la base.** Cada piel (`aura-cabanas`,
  `auralps-beach`, `aurea`, `coastal-almanac` y las que vengan) es un paquete
  de componentes con un manifiesto: qué páginas tiene y qué tipos de bloque
  sabe pintar. Cuál usa cada cliente ya lo dice `core.Properties.ThemeKey`.
- **Los tipos de bloque se comparten entre diseños.** `hero`, `gallery`, `faq`,
  `offers`, `units`… son records de C# con versión. N diseños no multiplican
  esquemas: un diseño solo añade un tipo cuando trae algo realmente nuevo.
- **El contenido va en filas.** Lo que se filtra, ordena o relaciona es
  columna; solo los campos propios de cada tipo de bloque van en JSON,
  validado por su record de C#.

Cambiar de diseño no toca datos: los bloques cuyo tipo entiende el diseño
nuevo se siguen viendo y los demás quedan como «no se muestran en este diseño»,
sin borrarse.

Sin `core.PropertyModules('cms')` activo, el editor no aparece. La API pública
de precios, disponibilidad e imágenes no depende de esa bandera.

### `cms.Pages`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Propiedad |
| `PageKey` | `string(80)` | **UNIQUE (PropertyId, PageKey)** | `home`, `suites`, `dining`, `romance`, `events` |
| `SortOrder` | `int` | NOT NULL | Orden en la navegación |
| `IsVisible` | `bool` | NOT NULL | Oculta la página entera sin borrar su contenido |
| `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | Última edición de la estructura |

### `cms.Blocks` *(La estructura: compartida por todos los idiomas)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PageId` | `Guid` | **FK** → `cms.Pages` (`Cascade`) | Página |
| `BlockKey` | `string(80)` | **UNIQUE (PageId, BlockKey)** | Clave estable: `hero`, `faq`, `offers-2` |
| `BlockType` | `string(60)` | NOT NULL | Tipo del catálogo de C# (`BlockTypes.All`): `hero`, `cta`, `manifesto`, `trust_bar`, `highlights`, `offers`, `faq`, `announcement_bar` |
| `Name` | `string(80)` | NOT NULL | Nombre con que el equipo reconoce el bloque en el editor; el público no lo ve |
| `SortOrder` | `int` | NOT NULL | Orden en la página, el mismo en todos los idiomas |
| `IsVisible` | `bool` | NOT NULL | Oculto en el sitio, conservado en el editor |
| `IsRequired` | `bool` | NOT NULL | No se puede eliminar (`home · hero`) |
| `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | Última edición de la estructura |

### `cms.BlockContents` *(El contenido por idioma, con borrador y publicado)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `BlockId` | `Guid` | **PK, FK** → `cms.Blocks` (`Cascade`) | Bloque |
| `LanguageCode` | `char(2)` | **PK** | `es`, `en` |
| `SchemaVersion` | `int` | NOT NULL, ≥ 1 | Versión del record del tipo con que se escribió; permite migrar el JSON al leer |
| `DraftJson` | `nvarchar(max)` | NOT NULL, `CHECK (ISJSON = 1)` | Lo que se edita. Guardar no cambia el sitio |
| `PublishedJson` | `nvarchar(max)?` | NULL, `CHECK (ISJSON = 1)` | Lo que ve el público. `NULL` = nunca publicado en ese idioma |
| `PublishedAtUtc` | `datetime2(3)?` | NULL | Última publicación |
| `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | Última edición del borrador |
| `UpdatedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién lo editó |
| `RowVersion` | `rowversion` | Concurrencia | Dos editores no se pisan en silencio |

Publicar copia `DraftJson` a `PublishedJson` en el idioma activo. El sitio
solo lee `PublishedJson` de páginas y bloques visibles cuyo tipo entiende el
diseño de la propiedad.

**Límite conocido:** orden y visibilidad están en `cms.Blocks`, compartidos
entre idiomas, y se aplican al guardar, sin pasar por publicar. Es como
funciona hoy la pantalla y basta para V1.

### `cms.BlockReferences` *(Lo que un bloque usa de fuera: la parte relacional del JSON)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `BlockId` | `Guid` | **PK, FK** → `cms.BlockContents` (`Cascade`, junto con `LanguageCode`) | Bloque |
| `LanguageCode` | `char(2)` | **PK** | Idioma |
| `RefKind` | `string(20)` | **PK**, `media` · `unit` · `addon` | Qué se referencia |
| `RefId` | `Guid` | **PK** | El id referenciado |

El servicio la reescribe al guardar el borrador y al publicar, con la unión de
los ids de `DraftJson` y `PublishedJson`. Sirve para dos cosas que un JSON
suelto no da:

- **Integridad:** no se borra una imagen, unidad o servicio que usa un bloque,
  ni siquiera solo la versión publicada.
- **«Dónde se usa»:** la biblioteca puede decir qué páginas muestran una imagen.

**Los precios nunca se copian al JSON.** Un bloque guarda qué unidad o servicio
mostrar, y el sitio pide el precio al motor de tarifas en el momento.

### `cms.MediaAssets` *(Biblioteca de imágenes: en Cloudinary)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Propiedad |
| `FileName` | `string(200)` | NOT NULL | Nombre original, solo para reconocerla |
| `ContentType` | `string(20)` | NOT NULL, `image/png` · `image/jpeg` · `image/webp` | Detectado por la firma del archivo, no por la extensión |
| `PublicId` | `string(255)` | NOT NULL | `public_id` de la imagen en Cloudinary |
| `Version` | `long` | NOT NULL | Versión de Cloudinary, que va en la URL |
| `SizeBytes` | `int` | NOT NULL, 1 B – 4 MB | Tamaño |
| `Width` | `int` | NOT NULL | Ancho en píxeles |
| `Height` | `int` | NOT NULL | Alto en píxeles |
| `UploadedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién la subió |
| `CreatedAtUtc` | `datetime2(3)` | NOT NULL | Hora de subida; va en `?v=` para la caché |

Sustituye a la versión anterior, que guardaba una `Url`. Las imágenes están en
Cloudinary y aquí su referencia: el despliegue (`robocopy /MIR`) borraría
cualquier archivo escrito en la carpeta de la aplicación. **SVG no**, por la
misma razón que en los logos. El texto alternativo es por idioma y va en el bloque, no aquí.

---

## 4. Esquema `events` (Agenda del Resort y Bodas/Privados)

### `events.ResortActivities` *(Agenda pública del hotel)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Title` | `string(150)` | NOT NULL | Ej. `Yoga frente al mar`, `Sunset DJ` |
| `Description` | `string(1000)?` | NULL | Descripción corta |
| `ActivityDate` | `DateOnly` | **INDEX**, NOT NULL | Fecha |
| `StartTime` | `TimeOnly` | NOT NULL | Hora inicio |
| `EndTime` | `TimeOnly?` | NULL | Hora fin |
| `Location` | `string(120)?` | NULL | Ej. `Terraza Océano` |
| `Capacity` | `int?` | NULL | Cupo máximo (opcional) |
| `IsPublished` | `bool` | NOT NULL | Visible en web |

### `events.ActivitySignups` *(Quién va a cada actividad; migración `GuestRequestsAndActivitySignups`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `ActivityId` | `Guid` | **FK** → `events.ResortActivities`, en cascada | Actividad |
| `BookingId` | `Guid` | **FK** → `core.Bookings`, en cascada | Reserva. Una fila por actividad y reserva |
| `People` | `int` | CHECK ≥ 1 | Cuántas personas de la reserva van |
| `CreatedByUserId` | `Guid?` | **FK** → `auth.Users` | Quién la apuntó |
| `CreatedAtUtc` | `datetime2(3)` | NOT NULL | Cuándo |

### `events.PrivateEventInquiries` *(Solicitudes de Bodas y Eventos Privados)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `EventType` | `string(30)` | NOT NULL | `wedding`, `honeymoon`, `private_dinner`, `corporate`, `quinceanera`, `birthday`, `gathering`, `other` |
| `CustomTypeName` | `string(60)?` | NULL | Qué evento es, si `EventType` es `other` |
| `Title` | `string(180)` | NOT NULL | Ej. `Boda Sofía & Marc` |
| `DesiredDate` | `DateOnly` | **INDEX**, NOT NULL | Fecha solicitada |
| `EstimatedGuests` | `int` | NOT NULL | Número de invitados |
| `ClientName` | `string(150)` | NOT NULL | Nombre del solicitante |
| `ClientEmail` | `string(150)` | NOT NULL | Correo |
| `ClientPhone` | `string(40)?` | NULL | Teléfono / WhatsApp |
| `Notes` | `string(1500)?` | NULL | Comentarios del cliente |
| `BlocksWeddingDate` | `bool` | NOT NULL | Regla de 1 boda confirmada por día |
| `Status` | `string(20)` | NOT NULL | `new`, `in_review`, `confirmed`, `discarded` |
| `AssignedToUserId` | `Guid?` | **FK** → `auth.Users` | Coordinador asignado |
| `AssignedAtUtc` | `DateTime?` | NULL | Cuándo se asignó. Vacío si nació asignada |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de solicitud |
| `Nights` | `int` | NOT NULL, **CHECK** 0 a 30 | Noches de hospedaje del grupo. `0` = nadie se queda |
| `VenueFee` | `decimal(12,2)` | NOT NULL, **CHECK** ≥ 0 | Renta del lugar, aparte del hospedaje |
| `TaxRatePercent` | `decimal(5,2)` | NOT NULL, **CHECK** 0 a 100 | Impuestos que se suman; 0 si ya van incluidos |
| `ConfirmedAtUtc` | `DateTime?` | NULL | Última confirmación. La lee el emisor de eventos |

### `events.InquiryUnits` *(Unidades de un Evento Privado)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `InquiryId` | `Guid` | **FK** → `events.PrivateEventInquiries`, **Cascade** | Evento. Único con `UnitId` |
| `UnitId` | `Guid` | **FK** → `core.Units`, `Restrict` | Unidad elegida |
| `StayAmount` | `decimal(12,2)` | NOT NULL, **CHECK** ≥ 0 | Hospedaje de todas las noches |
| `ManualBlockId` | `Guid?` | **FK** → `core.ManualBlocks`, `SetNull` | El bloqueo que la aparta. `NULL` = solo elegida |

### `events.InquiryTasks` *(Pendientes de un Evento Privado)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `InquiryId` | `Guid` | **FK** → `events.PrivateEventInquiries`, **Cascade** | Evento |
| `Name` | `string(120)` | NOT NULL | Qué falta |
| `IsDone` | `bool` | NOT NULL | Listo |
| `SortOrder` | `int` | **INDEX** `(InquiryId, SortOrder)` | Orden |

### `events.EventTypeRules` *(Reglas por Tipo de Evento)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK**, **FK** → `core.Properties` | Propiedad |
| `EventType` | `string(30)` | **PK** | Tipo de evento |
| `MaxGuests` | `int?` | NULL | Máximo de personas |
| `MusicUntil` | `TimeOnly?` | NULL | Hasta qué hora hay música |
| `DamageDeposit` | `decimal(12,2)?` | NULL | Depósito por daños |

### `events.InquiryGuests` *(Lista de Invitados de un Evento Privado)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `InquiryId` | `Guid` | **FK** → `events.PrivateEventInquiries`, **Cascade** | Solicitud a la que pertenece |
| `Name` | `string(150)` | NOT NULL | Nombre del invitado |
| `Kind` | `string(20)` | NOT NULL | `unspecified`, `girl`, `boy`, `woman`, `man`, `senior_woman`, `senior_man` |
| `ExtraAdults` | `int` | NOT NULL, **CHECK** 0 a 20 | Adultos que lo acompañan. Cero si es menor |
| `ExtraMinors` | `int` | NOT NULL, **CHECK** 0 a 20 | Menores que lo acompañan. Cero si es menor |
| `Notes` | `string(200)?` | NULL | Alergias, movilidad, con quién se sienta |
| `SortOrder` | `int` | **INDEX** `(InquiryId, SortOrder)` | Orden de captura, que es el que se enseña |

> **La lista puede estar incompleta a propósito, y lo normal es que lo esté.**
> `EstimatedGuests` es lo que el cliente dijo al pedir presupuesto y sigue
> mandando para el aforo; esta tabla son los nombres que han ido llegando, que
> en una boda aparecen con semanas de diferencia. Por eso **no** hay `CHECK`
> que ate el número de filas a la estimación, y por eso tener más filas que
> estimados tampoco es un error.
>
> **`Kind` no es un campo de sexo ni de edad y no decide nada**: ni cobra, ni
> restringe, ni calcula. Es lo que el coordinador anota para organizar el
> evento —menús infantiles, tronas, accesos sin escalones— y `unspecified` es
> el valor por defecto y una respuesta legítima, no un hueco por rellenar.
>
> Sin `PropertyId`, como las demás hijas, pero **sí con filtro global**
> navegando a su solicitud. Es la segunda excepción a la regla de no navegar en
> un filtro, después de `UnitAmenity`, y no es opcional: sin él un
> `db.InquiryGuests` suelto devolvería invitados de otra propiedad, y EF Core lo
> avisa por su nombre con `EF10622`.

---

## 5. Esquema `restaurant` (Centros de Consumo y Mesas)

### `restaurant.Restaurants`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `Name` | `string(120)` | NOT NULL | Ej. `Brasa & Mar`, `Olivo` |
| `CuisineType` | `string(80)` | NOT NULL | Ej. `Parrilla y Mar`, `Mediterránea` |
| `DressCode` | `string(80)?` | NULL | Ej. `Resort Elegante` |
| `MaxCapacityPerSlot` | `int` | NOT NULL | Comensales máximos por turno |
| `MenuPdfUrl` | `string(500)?` | NULL | Enlace al menú en PDF |
| `IsActive` | `bool` | NOT NULL | Activo/inactivo |

### `restaurant.RestaurantSchedules` *(Horarios normalizados)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `RestaurantId` | `Guid` | **FK** → `restaurant.Restaurants` | Restaurante |
| `DayOfWeek` | `byte` | NOT NULL | `0` (Dom) a `6` (Sáb) |
| `CategoryId` | `Guid` | **FK** → `core.Categories` · único con restaurante y día | Servicio del turno, del catálogo `meal_services` |
| `OpenTime` | `TimeOnly` | NOT NULL | Hora apertura |
| `CloseTime` | `TimeOnly` | NOT NULL | Hora cierre |

### `restaurant.Dishes` *(La carta; migración `RestaurantMenu`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **INDEX** | Propiedad (filtro global) |
| `RestaurantId` | `Guid` | **FK** → `restaurant.Restaurants` | Restaurante |
| `Name` | `string(120)` | NOT NULL, **UNIQUE** con `RestaurantId` | Nombre en la carta |
| `Description` | `string(500)` | NOT NULL | Descripción |
| `CategoryId` | `Guid` | **FK** → `core.Categories` (`Restrict`) | Categoría |
| `SubcategoryId` | `Guid?` | **FK** → `core.Subcategories` (`SET NULL`) | Subcategoría, opcional |
| `Price` | `decimal(10,2)` | NOT NULL, `CHECK >= 0` | Precio |
| `PhotoUrl` | `string(500)?` | NULL | Dirección pública de la foto en Cloudinary |
| `PhotoPublicId` | `string(255)?` | NULL | Su `public_id`, para borrarla cuando ningún platillo la use |
| `IsAvailableToday` | `bool` | NOT NULL | `false` = agotado hoy |
| `CreatedAtUtc` | `DateTime` | NOT NULL, `SYSUTCDATETIME()` | Alta |

### `restaurant.DishDietTags`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `DishId` | `Guid` | **PK** compuesta, **FK** → `restaurant.Dishes` | Platillo |
| `Tag` | `string(20)` | **PK** compuesta | `gluten_free`, `vegan`, `vegetarian`, `lactose_free`, `contains_nuts`, `shellfish` |

### `restaurant.DishCustomTags` *(migración `DishPhotosAndCustomTags`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `DishId` | `Guid` | **PK** compuesta, **FK** → `restaurant.Dishes` (cascada) | Platillo |
| `Label` | `string(30)` | **PK** compuesta | Etiqueta escrita por el restaurante. No cruza con alergias |

### `restaurant.RestaurantMenuDocuments` *(El PDF de la carta; migración `ServiceCatalogAndMenuPdf`)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `RestaurantId` | `Guid` | **PK**, **FK** → `restaurant.Restaurants` (cascada) | Uno por restaurante: subir otro lo sustituye |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, **INDEX** | Propiedad (filtro global) |
| `FileName` | `string(200)` | NOT NULL | Nombre con que se descarga, ya limpio |
| `Content` | `varbinary(max)` | NOT NULL | El PDF; se comprueba la firma `%PDF-` |
| `SizeBytes` | `int` | NOT NULL, `CHECK > 0 AND <= 10485760` | Hasta 10 MB |
| `UploadedAtUtc` | `DateTime` | NOT NULL | Va en `?v=` de `MenuPdfUrl` para saltar la caché |
| `UploadedByUserId` | `Guid?` | **FK** → `auth.Users` | Quién lo subió |

En la base y no en disco: la aplicación no tiene almacén de archivos, y un
PDF en `wwwroot` no sobrevive a un despliegue ni se respalda con la base. Se
sirve en `/menu/{id}/pdf`: sin sesión, solo si el restaurante está activo;
con sesión del personal, también apagado. `Restaurants.MenuPdfUrl` la
escriben solo la subida y la baja del PDF, nunca la ficha del restaurante.

### `restaurant.RestaurantReservations`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `RestaurantId` | `Guid` | **FK** → `restaurant.Restaurants` | Restaurante |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` | Opcional: si es huésped hospedado |
| `ReservationDate` | `DateOnly` | **INDEX**, NOT NULL | Fecha de la cena/comida |
| `TimeSlot` | `TimeOnly` | **INDEX**, NOT NULL | Horario reservado |
| `PartySize` | `int` | NOT NULL | Número de comensales |
| `GuestName` | `string(150)` | NOT NULL | Nombre |
| `GuestEmail` | `string(150)?` | NULL | Correo |
| `GuestPhone` | `string(40)?` | NULL | Teléfono |
| `DietaryNotes` | `string(500)?` | NULL | Alergias / sin gluten / vegano |
| `Status` | `string(20)` | NOT NULL | `pending`, `confirmed`, `seated`, `cancelled`, `no_show`, `waiting`, `released` |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de registro |
| `TableSizes` | `string(60)?` | NULL | Personas en cada mesa física: `4,4,4`. Migración `JoinedTables`, 30 dic 2026 |
| `JoinedIntoId` | `Guid?` | **FK** → `restaurant.RestaurantReservations` (`Restrict`), **INDEX** filtrado | La mesa con la que se juntó y que lleva su comanda |
| `JoinedFirstSeat` | `int?` | **CHECK**: solo con `JoinedIntoId`, desde 1 | En qué silla de esa mesa empieza el grupo |

### `restaurant.TableOrderLines` *(La comanda por silla; migración `RestaurantTableOrders`)* — 11 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Filtro global |
| `RestaurantReservationId` | `Guid` | **FK** → `restaurant.RestaurantReservations` (`Restrict`) | La mesa. Un comensal sin reserva también tiene la suya, ya sentada |
| `Seat` | `int` | CHECK `>= 1` | Silla. Que no pase de `PartySize` lo valida el servicio |
| `DishId` | `Guid?` | **FK** → `restaurant.Dishes` (`SetNull`) | Referencia viva, para cruzar las etiquetas de dieta |
| `Name` | `string(120)` | NOT NULL | **Copia** del nombre al pedir |
| `UnitPrice` | `decimal(10,2)` | CHECK `>= 0` | **Copia** del precio al pedir |
| `Quantity` | `int` | CHECK entre 1 y 20 | |
| `State` | `string(20)` | NOT NULL | `pending`, `in_kitchen`, `served`, `cancelled` |
| `Notes` | `string(200)?` | NULL | «Sin cebolla», «término medio» |
| `TableCheckId` | `Guid?` | **FK** → `restaurant.TableChecks` (`Restrict`) | La cuenta que la paga. `NULL` mientras la mesa no se parte. Índice filtrado |
| `CreatedAtUtc` | `DateTime` | `DATETIME2(3)`, `SYSUTCDATETIME()` | |
| `SentAtUtc` / `ReadyAtUtc` / `ServedAtUtc` / `CancelledAtUtc` | `DateTime?` | `DATETIME2(3)` | Los tiempos del servicio. `ReadyAtUtc` es cuándo cocina dijo que ya está; **CHECK:** solo si se mandó |
| `CreatedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | El mesero |

**Índice** (`RestaurantReservationId`, `Seat`).

### `restaurant.TableChecks` *(Las cuentas de una mesa)* — 11 de diciembre de 2026
Una mesa tiene una o varias: uno paga todo, cada quien lo suyo, por grupos o en parte.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `RestaurantReservationId` | `Guid` | **FK** (`Restrict`), índice | Varias cuentas por mesa |
| `Code` | `string(20)` | **UNIQUE** (`PropertyId`, `Code`) | `CHK-0412` |
| `Label` | `string(40)` | NOT NULL | «Mesa completa», «Silla 2», «Grupo A» |
| `Total` | `decimal(12,2)` | CHECK `>= 0` | Lo servido de esta cuenta, congelado al cerrar |
| `TipCard` / `TipCash` | `decimal(12,2)` | CHECK `>= 0` | Propina por terminal y en efectivo |
| `Billing` | `string(20)` | NOT NULL | `room`, `pos`, `cash` |
| `ChargeReference` | `string(40)?` | NULL | El folio del cargo a la estancia |
| `PaymentId` / `TipPaymentId` | `Guid?` | **FK** → `core.Payments` (`Restrict`) | El cobro del consumo y el de la propina |
| `CreatedAtUtc` / `ClosedAtUtc` | `DateTime` / `DateTime?` | `DATETIME2(3)` | |
| `ClosedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | |
| `RowVersion` | `rowversion` | | Dos cierres a la vez no cobran dos veces |

**CHECK** `CK_TableChecks_RoomTip` y `CK_TableChecks_CashTip`: una cuenta al folio o en efectivo no lleva propina de terminal. Al folio va solo el consumo; la propina de un hospedado se deja en efectivo.
**Índice** (`PropertyId`, `ClosedAtUtc`): las cuentas del día, que lee el apartado de Propinas.

### `restaurant.ReservationDietFlags` *(Alergias por silla)* — 11 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `RestaurantReservationId` | `Guid` | **PK** compuesta, **FK** (`Cascade`) | |
| `Seat` | `int` | **PK** compuesta, CHECK `>= 0` | `0` = toda la mesa |
| `Flag` | `string(20)` | **PK** compuesta | `nuts`, `shellfish`, `gluten`, `lactose`, `vegetarian`, `vegan` |

El choque con la carta **no se guarda**: se calcula al pintar contra `DishDietTags`, para que corregir una etiqueta corrija los avisos al momento. El texto libre `DietaryNotes` se queda.

### `restaurant.TipPayouts` *(Repartos de propina del encargado)* — 11 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** (`Restrict`) | |
| `CommandId` | `Guid` | **UNIQUE** (`PropertyId`, `CommandId`) | Un doble clic no reparte dos veces |
| `ServiceDate` | `DateOnly` | índice con `PropertyId` | El día cuyas propinas se reparten |
| `Method` | `string(20)` | NOT NULL | `equal`, `by_checks`, `manual` |
| `Total` | `decimal(12,2)` | CHECK `> 0` | |
| `CashOutflowId` | `Guid` | **FK** → `ops.CashOutflows` (`Restrict`), **UNIQUE** | La salida de caja con que se entregó |
| `RegisteredByUserId` | `Guid` | **FK** → `auth.Users` (`Restrict`) | El encargado |
| `CreatedAtUtc` | `DateTime` | `DATETIME2(3)`, `SYSUTCDATETIME()` | |

### `restaurant.TipPayoutShares` — 11 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `TipPayoutId` | `Guid` | **PK** compuesta, **FK** (`Cascade`) | |
| `UserId` | `Guid` | **PK** compuesta, **FK** → `auth.Users` (`Restrict`) | Quien recibe |
| `Name` | `string(120)` | NOT NULL | **Copia** del nombre |
| `Amount` | `decimal(12,2)` | CHECK `>= 0` | |

Que las partes sumen `Total`, y que `Total` no pase de lo que queda por repartir ese día, lo valida el servicio.

---

## 6. Esquema `notify` (Alertas, Plantillas y Bitácora)

### `notify.NotificationTemplates`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `EventType` | `string(60)` | **UNIQUE (PropertyId, EventType, Channel, LanguageCode)** | `guest.confirmed`, `guest.payment`, `guest.arrival`, `guest.cancelled`, `guest.thanks` |
| `Channel` | `string(20)` | *(parte del UNIQUE)* | `email`, `whatsapp`, `in_app` |
| `LanguageCode` | `char(2)` | *(parte del UNIQUE)* | `es`, `en`, `fr`, `de` |
| `Subject` | `string(200)?` | NULL | Asunto (para email) |
| `BodyTemplate` | `string(max)` | NOT NULL | El mensaje propio del alojamiento que se añade a ese correo |
| `IsActive` | `bool` | NOT NULL | Activo/inactivo |

### `notify.NotificationReads` *(Quién leyó cada aviso)* — 23 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `NotificationId` | `Guid` | **PK**, **FK** → `notify.Notifications` (`Cascade`) | |
| `UserId` | `Guid` | **PK**, **FK** → `auth.Users` (`Cascade`) | |
| `ReadAtUtc` | `DateTime` → `datetime2(3)` | NOT NULL | Cuándo lo leyó esa persona |

Sin fila, esa persona no lo ha leído.

### `notify.Notifications`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Propiedad |
| `TargetUserId` | `Guid?` | **FK** → `auth.Users` | Usuario destino si es `in_app` |
| `Channel` | `string(20)` | NOT NULL | `in_app`, `email`, `whatsapp` |
| `EventType` | `string(60)` | NOT NULL | Tipo de evento disparador |
| `Recipient` | `string(200)` | NOT NULL | En `email`, la dirección de la persona (una fila por persona, desde el 15 de diciembre de 2026), o `perfil: <módulo>` si nadie con ese perfil tiene correo. En `in_app`, `panel` |
| `Title` | `string(200)` | NOT NULL | Título de alerta o asunto |
| `MessageBody` | `string(2000)` | NOT NULL | Contenido renderizado |
| `RelatedEntityId` | `Guid?` | NULL | ID de Booking / Event / Reservation para navegar al clic |
| `Status` | `string(20)` | NOT NULL | `pending`, `sent`, `failed` |
| `ErrorMessage` | `string(500)?` | NULL | Detalle si falló el envío |
| `ReadAtUtc` | `DateTime?` | NULL | La primera vez que alguien del equipo lo leyó. Por persona, en `notify.NotificationReads` |
| `CreatedAtUtc` | `DateTime` | NOT NULL | Fecha de creación |
| `ReferenceCode` | `string(40)` | NULL | Folio legible (`AUR-2026-0087`, `OP-0112`). Añadida el 1 dic 2026 |

`ReferenceCode` existe porque `RelatedEntityId` sirve para navegar pero no se
puede enseñar, y deducir el folio a partir de él obligaría a saber en qué tabla
buscar según el evento. Es un *snapshot*. El panel lee las filas `in_app`. Las
`email` se crean en estado `pending` y **no hay emisor de correo todavía**.

Las cuatro tablas siguientes llegaron con la novena migración,
`NotificationCenterTables`, para la pantalla `/configuracion/notificaciones`.

### `notify.EventRules`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `EventType` | `string(60)` | **UNIQUE (PropertyId, EventType)** | `booking.confirmed` |
| `PanelEnabled` / `EmailEnabled` / `WebhookEnabled` | `bool` | NOT NULL | Canales encendidos |

**Los eventos no están en la base.** Son código (`NotificationCatalog`), porque
un evento solo existe si algo del programa lo dispara. Esta tabla guarda lo que
es de cada propiedad: qué canales tiene encendidos. Si un evento no tiene fila,
valen los canales por defecto del catálogo.

### `notify.WebhookEndpoints`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Name` | `string(120)` | NOT NULL | |
| `Url` | `string(500)` | `CHECK LIKE 'https://%'` | |
| `ProtectedSecret` | `string(1000)` | NOT NULL | Secreto de firma **cifrado con Data Protection** |
| `IsActive` | `bool` | NOT NULL | |
| `LastHttpStatus` | `int?` | NULL | `0` = no respondió; `null` = nunca se probó |
| `LastTriggeredAtUtc` | `DateTime?` | `DATETIME2(3)` | |
| `CreatedAtUtc` | `DateTime` | `SYSUTCDATETIME()` | |

El secreto va **cifrado y no con hash** porque hay que recuperarlo para firmar
cada envío. Si se pierden las claves de Data Protection, deja de poder leerse y
hay que generar otro. **En producción hay que persistir esas claves** (hoy usan
el almacén por defecto de la máquina).

### `notify.WebhookSubscriptions`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `WebhookEndpointId` | `Guid` | **PK** compuesta, **FK** (**`Cascade`**) | |
| `EventType` | `string(60)` | **PK** compuesta, índice propio | |

Es la **quinta excepción** a la regla de no navegar en un filtro global: no
tiene `PropertyId` y filtra por el de su endpoint.

### `notify.WebhookDeliveries`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Viaja en la cabecera `X-AuraStay-Delivery` |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `WebhookEndpointId` | `Guid?` | **FK** (`SetNull`) | |
| `EndpointName` | `string(120)` | NOT NULL | Copia: el historial sobrevive al endpoint |
| `EventType` | `string(60)` | NOT NULL | |
| `Payload` | `nvarchar(max)` | NOT NULL | El cuerpo exacto que se firmó; un reintento manda este mismo |
| `HttpStatus` | `int` | NOT NULL | `0` = sin respuesta (caído, sin DNS, bloqueado o fuera de plazo) |
| `LatencyMs` | `int` | NOT NULL | |
| `Attempts` | `int` | `CHECK >= 1` | |
| `PreviousHttpStatus` | `int?` | NULL | Lo que respondió antes del último reintento |
| `ErrorMessage` | `string(500)` | NULL | |
| `CreatedAtUtc` / `RetriedAtUtc` | `DateTime` / `DateTime?` | `DATETIME2(3)` | |

**Índice** (`PropertyId`, `CreatedAtUtc`): el historial se lee de lo más reciente
hacia atrás, y los indicadores cuentan las últimas 24 horas.

### `notify.PublishedEvents` *(Eventos ya emitidos)* — 27 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `EventType` | `string(60)` | **PK** compuesta | `booking.confirmed`…, o `start`: desde cuándo emite la propiedad |
| `SourceId` | `Guid` | **PK** compuesta | El cambio de estado o el cobro que lo originó. En `start`, la propiedad |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `PublishedAtUtc` | `DateTime` | `DATETIME2(3)` | |

La llave impide que dos pasadas emitan lo mismo. Las filas se borran a los 7 días, salvo `start`. Detalle en [automatización](docs/technical/modules/automation.md).

### `notify.EmailMessages`
La bandeja de salida del correo (migración `EmailDelivery`, 14 de diciembre de 2026). Cada correo se guarda ya redactado y con su remitente; un worker lo entrega por Resend. Detalle en [`docs/technical/common/email.md`](docs/technical/common/email.md).

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | También la clave de idempotencia en Resend |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Kind` | `string(60)` | NOT NULL | `staff.invitation`, `auth.password_reset`, `guest.confirmed`, etc. |
| `ToAddress` / `ToName` | `string(254)` / `string(150)?` | | La dirección, en minúsculas |
| `FromAddress` | `string(320)` | NOT NULL | El remitente con el que salió, tal cual |
| `ReplyTo` | `string(254)?` | NULL | |
| `Subject` | `string(200)` | NOT NULL | |
| `HtmlBody` / `TextBody` | `nvarchar(max)` | NOT NULL | |
| `Status` | `string(20)` | NOT NULL | `queued`, `sent`, `delivered`, `bounced`, `complained`, `failed`, `suppressed` |
| `ProviderMessageId` | `string(100)?` | único filtrado (`IS NOT NULL`) | El id de Resend; con él casan sus avisos |
| `Attempts` | `int` | `CHECK >= 0` | |
| `NextAttemptAtUtc` | `DateTime` | `DATETIME2(3)` | Cuándo le toca al worker |
| `LastError` | `string(500)?` | NULL | |
| `RelatedEntityId` | `Guid?` | NULL | Usuario, reserva o notificación que lo originó |
| `DedupKey` | `string(100)?` | único filtrado (`IS NOT NULL`) | Impide encolar dos veces el mismo correo al huésped |
| `CreatedAtUtc` / `SentAtUtc` / `DeliveredAtUtc` | `DateTime` / `DateTime?` | `DATETIME2(3)` | |

**Índices:** `IX_EmailMessages_Due` sobre `NextAttemptAtUtc`, filtrado a `Status = 'queued'` (lo que lee el worker cada 15 s), y (`PropertyId`, `CreatedAtUtc`) para el historial.

### `notify.GuestEmailRules`
Qué correos al huésped envía cada propiedad (migración `GuestEmails`, 26 de diciembre de 2026). Las filas se crean solas en la primera pasada.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK**, **FK** → `core.Properties` (`Cascade`) | |
| `Kind` | `string(60)` | **PK** | `guest.confirmed`, `guest.payment`, `guest.arrival`, `guest.cancelled`, `guest.thanks` |
| `IsEnabled` | `bool` | NOT NULL | Todos encendidos menos el agradecimiento |
| `EnabledSinceUtc` | `DateTime` | `DATETIME2(3)` | Desde cuándo cuenta; lo anterior no se avisa |
| `DaysBefore` | `int?` | `CHECK` 1–30 | Solo en la llegada; 3 por omisión |
| `ShowSteps` | `bool` | NOT NULL | Solo en la llegada: explicar el portal |
| `UpdatedAtUtc` | `DateTime` | `DATETIME2(3)` | Último cambio |
| `UpdatedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién guardó |

### `notify.EmailSuppressions`
Direcciones a las que ya no se escribe: rebotaron de forma definitiva o marcaron un correo como spam. **Sin `PropertyId`**: un buzón que no existe no existe para ninguna propiedad, y seguir escribiéndole le resta reputación a todas.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `Address` | `string(254)` | **único** | En minúsculas |
| `Reason` | `string(20)` | NOT NULL | `bounced` o `complained` |
| `ProviderMessageId` | `string(100)?` | NULL | El correo que lo provocó |
| `CreatedAtUtc` | `DateTime` | `DATETIME2(3)` | |

### `notify.PropertyEmailSettings`
Cómo firma sus correos una propiedad. Sin fila, o sin dominio verificado, firma con el de AuraStay.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `PropertyId` | `Guid` | **PK**, **FK** → `core.Properties` (`Cascade`) | Una fila por propiedad |
| `SenderName` | `string(100)?` | NULL | El nombre visible; `NULL` = el de la propiedad |
| `ReplyTo` | `string(254)?` | NULL | A dónde llegan las respuestas |
| `CustomDomain` | `string(253)?` | único filtrado (`IS NOT NULL`) | En minúsculas y ASCII; un dominio no lo comparten dos propiedades |
| `CustomLocalPart` | `string(64)` | NOT NULL, `reservas` | Lo de antes de la arroba con el dominio propio |
| `ProviderDomainId` | `string(100)?` | NULL | El id del dominio en Resend |
| `DomainStatus` | `string(20)?` | NULL | `pending`, `verified` o `failed`. Solo `verified` firma con él |
| `DnsRecordsJson` | `nvarchar(max)?` | NULL | Los registros que pide Resend, para enseñarlos tal cual |
| `DomainCheckedAtUtc` / `DomainVerifiedAtUtc` / `UpdatedAtUtc` | `DateTime?` / `DateTime?` / `DateTime` | `DATETIME2(3)` | |

`Cascade` y no `Restrict` porque son ajustes de la propiedad y no historial: no hay nada que conservar sin ella.

---

## 7. Mapa de Relaciones y Reglas de Eliminación (`DeleteBehavior`)

| Relación | Cardinalidad | `DeleteBehavior` en EF Core | Motivo |
|---|---|---|---|
| `Properties` → `Users`, `Categories`, `Units`, `Addons`, `PromoCodes`, `Guests`, `Bookings`, `Payments`, `ManualBlocks`, `Pages` (cms), `MediaAssets`, `ResortActivities`, `PrivateEventInquiries`, `Restaurants`, `NotificationTemplates`, `Notifications` | `1 : N` | **`Restrict`** | Evita múltiples rutas de cascada en SQL Server (*multiple cascade paths*) y protege datos históricos. |
| `Properties` → `PropertyModules` | `1 : N` | `Cascade` | Configuración hija directa. |
| `Users` → `RefreshTokens` | `1 : N` | `Cascade` | Al borrar usuario, mueren sus tokens. |
| `Categories` → `Units`, `Dishes`, `ServiceCatalogItems`, `SupplyItems`, `LostItems` | `1 : N` | `Restrict` | No borrar una categoría en uso. |
| `Units` → `UnitImages`, `UnitAmenities`, `RateRules`, `IcalFeeds`, `BookingLocks` | `1 : N` / `N : M` | `Cascade` | Hijos directos de la unidad. |
| `Units` → `Bookings`, `ManualBlocks` | `1 : N` | `Restrict` | Una unidad con historial usa Soft Delete (`IsDeleted = true`). |
| `Guests` → `Bookings` | `1 : N` *(opcional)* | `Restrict` | Preserva el historial contable de la reserva. |
| `PromoCodes` → `Bookings` | `1 : N` *(opcional)* | `Restrict` | No borrar cupones ya redimidos. |
| `Bookings` → `BookingNightlyRates`, `BookingAddons`, `BookingGuests` | `1 : N` | `Cascade` | Detalle dependiente de la reserva: sin la reserva no significan nada. |
| `Bookings` → `BookingStatusHistory` | `1 : N` | `Restrict` | Bitácora: no se borra en cascada, igual que los pagos. Una reserva con historial no se elimina, se cancela. |
| `Bookings` → `Payments` | `1 : N` | `Restrict` | Los registros de pago jamás se eliminan en cascada. |
| `Bookings` → `BookingLocks` | `1 : 0..1` | **`Cascade`** | El lock es efímero y solo existe mientras el checkout está en curso: al confirmar o cancelar la reserva desaparece. `SetNull` dejaría locks huérfanos reteniendo inventario hasta que expiren. |
| `Bookings` → `RestaurantReservations` | `1 : N` *(opcional)* | `SetNull` | Si se desvincula la habitación, la reserva de mesa puede mantenerse. |
| `Addons` → `BookingAddons` | `1 : N` | `Restrict` | Mantiene integridad referencial histórica. |
| `Restaurants` → `RestaurantSchedules` | `1 : N` | `Cascade` | Horarios hijos del restaurante. |
| `Restaurants` → `RestaurantReservations` | `1 : N` | `Restrict` | Preserva historial de mesas. |
| `Restaurants` → `Dishes` → `DishDietTags` | `1 : N` | `Cascade` | La carta es hija del restaurante. El borrado de un restaurante es lógico (`IsDeleted`), así que la cascada solo actúa en un borrado físico. |
| `Properties` → `StorageRacks`, `LuggageTags`, `LuggageTickets` | `1 : N` | `Restrict` | Igual que el resto del esquema `core`. |
| `StorageRacks` → `LuggageTickets` | `1 : N` | `Restrict` | Una bodega con folios no se borra: se cierra con `IsDeleted`. |
| `Bookings` → `LuggageTickets` | `1 : N` *(opcional)* | `SetNull` | Por lo mismo que las reservas de mesa: borrar la reserva no puede borrar el registro de unas maletas que están en la bodega. |
| `LuggageTickets` → `LuggagePieces` | `1 : N` | **`Cascade`** | Un bulto no significa nada sin su folio. |
| `Units` → `UnitCleanings` | `1 : N` | `Cascade` | Una limpieza no significa nada sin su unidad. |
| `Bookings` → `UnitCleanings` | `1 : N` *(opcional)* | `SetNull` | Borrar la reserva no borra quién limpió. |
| `Bookings`, `LuggageTags` → `WristbandAssignments` | `1 : N` | `Restrict` | La asignación es el historial de quién llevó qué pulsera; no se borra con la reserva ni con el tag. |
| `BookingGuests` → `WristbandAssignments` | `1 : N` *(opcional)* | `SetNull` | Borrar un acompañante deja la pulsera a nombre del titular, no la borra. |
| `RestaurantReservations` → `TableOrderLines`, `TableChecks` | `1 : N` | `Restrict` | La comanda y las cuentas son historial de cobro: no se borran con la mesa. |
| `TableChecks` → `TableOrderLines` | `1 : N` *(opcional)* | `Restrict` | Una cuenta con líneas no se borra. |
| `TableChecks` → `Payments` | `1 : N` *(opcional)* | `Restrict` | Igual que `Bookings` → `Payments`: los cobros no se borran en cascada. |
| `RestaurantReservations` → `ReservationDietFlags` | `1 : N` | **`Cascade`** | Una bandera no significa nada sin su mesa. |
| `CashOutflows` → `TipPayouts` | `1 : 0..1` | `Restrict` | El reparto queda ligado al efectivo que salió de la caja. |
| `TipPayouts` → `TipPayoutShares` | `1 : N` | **`Cascade`** | Una parte no significa nada sin su reparto. |

---

## 8. Reglas Clave al Mapear en EF Core (`IEntityTypeConfiguration<T>`)

1. **Índices filtrados obligatorios en SQL Server:**
   * `Bookings(UnitId, CheckIn, CheckOut)` con `.HasFilter("[Status] IN ('pending', 'confirmed', 'checked_in')")` para que `AvailabilityService` sea instantáneo.
   * **`ManualBlocks(UnitId, StartDate, EndDate)`** — sin él el índice anterior sirve de poco: toda consulta de disponibilidad lee **las dos** tablas por unidad y ventana, y el tape chart las lee para 7, 14 o 30 días de golpe.
   * `Bookings(UnitId, ExternalUid)` único con `.HasFilter("[ExternalUid] IS NOT NULL")`.
   * **`Bookings(PropertyId, BookingCode)`** único, en lugar de un único global sobre `BookingCode`.
   * `Payments(Provider, ProviderEventId)` único con `.HasFilter("[ProviderEventId] IS NOT NULL")` para idempotencia estricta de webhooks.
   * `Notifications(PropertyId, Channel, CreatedAtUtc)` con `.HasFilter("[ReadAtUtc] IS NULL")` para la campana de Vyzor.
   * **`PrivateEventInquiries(PropertyId, DesiredDate)`** único con `.HasFilter("[BlocksWeddingDate] = 1 AND [Status] = 'confirmed'")`. La regla de «una boda confirmada por día» estaba escrita como columna (`BlocksWeddingDate`) y nada la hacía cumplir: dos coordinadores confirmando la misma fecha a la vez pasaban los dos.
   * `RateRules(UnitId, StartDate, ThroughDate)` incluyendo `Priority` y `CreatedAtUtc`, que es por donde entra la resolución de precio.
2. **Constraints de integridad a nivel BD (`HasCheckConstraint`):**
   * `Bookings`: `[CheckOut] > [CheckIn]`
   * `BookingLocks`: `[CheckOut] > [CheckIn]`
   * `ManualBlocks`: `[EndDate] > [StartDate]`
   * `RateRules`: `[ThroughDate] >= [StartDate]` — el `>=` es correcto y no un descuido: la vigencia es inclusiva, así que una regla de un solo día tiene los dos extremos iguales.
   * `RateRules`: `[DaysOfWeekMask] BETWEEN 1 AND 127` — una máscara en cero es una regla que no cobra ninguna noche.
   * `Bookings`: `[Adults] >= 1` y `[Children] >= 0`.
3. **Aislamiento multi-propiedad (`PropertyId` denormalizado donde hace falta):**
   * Aplicar *Global Query Filters* en `AppDbContext` por `PropertyId` (excepto `SuperAdmin`) y por `IsDeleted == false` en las entidades con soft delete.
   * **Un filtro global solo se pone en entidades que tienen columna `PropertyId` propia.** Un filtro que navega (`r => r.Unit.PropertyId == _tenant`) mete un JOIN en **cada** consulta de esa tabla, no se puede indexar, y se enreda cuando el principal ya está filtrado. Por eso `RateRules`, `IcalFeeds` y `BookingLocks` llevan `PropertyId` propio: son las hijas que se consultan directo, sin pasar por su padre.
   * Las demás hijas (`UnitImages`, `UnitAmenities`, `BookingNightlyRates`, `BookingAddons`, `BookingGuests`, `BookingStatusHistory`, `RefreshTokens`, `RestaurantSchedules`) **no** llevan filtro global: solo se leen a través de su padre, que ya está filtrado. Darles la columna sería mantener un dato redundante para nada.
   * `restaurant.RestaurantReservations` llevará `PropertyId` el día que alguna vista la consulte sin pasar por el restaurante; mientras la única entrada sea `Restaurants`, no.
4. **Conversiones de enum:** todas las columnas de la sección 9 con `.HasConversion<string>()`. El `string(20)`/`string(30)` de cada una tiene que caber su cadena más larga (`seasonal_close` son 14, `pos_terminal` 12).
5. **`Guid` secuenciales:** `Guid.CreateVersion7()` en la aplicación, no `Guid.NewGuid()`. Un `Guid` aleatorio como PK agrupada fragmenta el índice, y en `Bookings`, `Payments` y `Notifications` el insert es constante.

---

## 9. Mapa canónico de enums (C# ↔ cadena en BD)

Única fuente de verdad. Estas cadenas viajan a la BD y a las APIs públicas: cambiarlas es una migración de datos, no un refactor.

| Enum en C# | Columna | Valores |
|---|---|---|
| `BookingStatus` | `Bookings.Status`, `BookingStatusHistory.FromStatus`/`ToStatus` | `pending`, `confirmed`, `checked_in`, `checked_out`, `cancelled` |
| `BookingSource` | `Bookings.Source` | `web`, `booking_ical`, `airbnb_ical`, `manual` |
| `BlockKind` | `ManualBlocks.Reason` | `maintenance`, `deep_clean`, `owner_use`, `internal`, `private_event`, `seasonal_close` |
| `PaymentProvider` | `Payments.Provider` | `stripe`, `mercadopago`, `transfer`, `cash`, `pos_terminal` |
| `PaymentType` | `Payments.PaymentType` | `deposit`, `full`, `balance`, `refund`, `tip` |
| `TableLineState` | `TableOrderLines.State` | `pending`, `in_kitchen`, `served`, `cancelled` |
| `TableCheckBilling` | `TableChecks.Billing` | `room`, `pos`, `cash` |
| `DietFlag` | `ReservationDietFlags.Flag` | `nuts`, `shellfish`, `gluten`, `lactose`, `vegetarian`, `vegan` |
| `TipPayoutMethod` | `TipPayouts.Method` | `equal`, `by_checks`, `manual` |
| `PaymentStatus` | `Payments.Status` | `pending`, `succeeded`, `failed`, `refunded` |
| `AddonPricingType` | `Addons.PricingType` | `per_stay`, `per_night`, `per_guest` |
| `DiscountType` | `PromoCodes.DiscountType` | `percentage`, `fixed` |
| `UnitStatus` | `Units.Status` | `active`, `maintenance`, `inactive` |
| `UserRole` | `Users.Role` | `SuperAdmin`, `Admin`, `Staff` *(PascalCase: viajan en el JWT, no en SQL de negocio)* |
| `IcalPlatform` | `IcalFeeds.Platform` | `booking`, `airbnb`, `expedia`, `other` |
| `SyncStatus` | `IcalFeeds.LastSyncStatus` | `ok`, `error` |
| `EventType` | `PrivateEventInquiries.EventType`, `EventTypeRules.EventType` | `wedding`, `honeymoon`, `private_dinner`, `corporate`, `quinceanera`, `birthday`, `gathering`, `other` |
| `InquiryStatus` | `PrivateEventInquiries.Status` | `new`, `in_review`, `confirmed`, `discarded` |
| `EventGuestKind` | `InquiryGuests.Kind` | `adult`, `minor` |
| `TableStatus` | `RestaurantReservations.Status` | `pending`, `confirmed`, `seated`, `cancelled`, `no_show`, `waiting`, `released` |
| `DietTag` | `DishDietTags.Tag` | `gluten_free`, `vegan`, `vegetarian`, `lactose_free`, `contains_nuts`, `shellfish` |
| `NotifyChannel` | `Notifications.Channel`, `NotificationTemplates.Channel` | `email`, `whatsapp`, `in_app` |
| `NotifyStatus` | `Notifications.Status` | `pending`, `sent`, `failed` |
| `LuggagePieceKind` | `LuggagePieces.Kind` | `suitcase`, `bag`, `box`, `sports` *(`sports`, no `sports_gear`: la columna no gana nada con el sufijo)* |
| `StorageMoment` | `LuggageTickets.Moment` | `pre_check_in`, `post_check_out`, `temporary` |
| `ServiceOrderState` | `ServiceOrders.State` | `received`, `in_progress`, `delivered`, `cancelled`, `reversed` |
| `CashShiftStatus` | `CashShifts.Status` | `open`, `closed` |
| `CashCutType` | `CashCuts.Type` | `partial` (corte X), `final` (corte Z) |
| `TeamArea` | `Users.TeamArea` | `management`, `reception`, `operations` |
| `GoalOrigin` | `StaffGoals.Origin` | `catalog` (indicador sugerido del puesto), `custom` (escrita por gerencia) |
| `GoalRule` | `StaffGoals.Rule` | `minimum` (al menos), `maximum` (como máximo) |
| `GoalPriority` | `StaffGoals.Priority` | `normal` (×1), `high` (×2) |
| `ServiceOrderChannel` | `ServiceOrders.Channel` | `portal`, `phone` |
| `ServiceOrderBilling` | `ServiceOrders.Billing` | `room`, `on_delivery`, `free` |
| `CategoryCatalog` | `Categories.Catalog` | `units`, `dishes`, `services`, `supplies`, `lost_items`, `meal_services` |
| `CategoryTone` | `Categories.Tone`, `SupplyMovements.ItemCategoryTone`, `ServiceOrderLines.CategoryTone` | `blue`, `peach`, `green`, `lilac`, `sand`, `pink` |

**Los valores numéricos de los enums en C# dejan de importar.** Al persistir como cadena, renumerar un enum ya no reinterpreta datos guardados — que era el motivo por el que los tres `BlockKind` originales tenían sus números congelados. Lo que ahora no se puede romper son **estas cadenas**.

El `PaymentMethod` del código (`Cash`, `Transfer`, `CardTerminal`, `OnlineGateway`) describe *cómo* se cobró y el `Provider` del esquema describe *con quién*: `CardTerminal` es `pos_terminal` y `OnlineGateway` se resuelve en `stripe` o `mercadopago` al mapear. No son el mismo enum con otro nombre.

---

## 10. Qué tiene que cambiar en el código actual

El mock de las cuatro vistas ya implementadas no es neutral respecto a este esquema. Lo que el mapeo arrastra, por orden de coste:

| Cambio | Alcance | Por qué |
|---|---|---|
| **`Unit` necesita `Id`** | `record Unit` no tiene identificador: la clave es `Name`, y los slices referencian unidades por `UnitName` — **180 usos en 27 ficheros, más 36 en tests** | Todas las FKs del esquema apuntan a `Units.Id`. Es el trabajo real del mapeo y conviene dimensionarlo antes de empezar |
| **`Unit` y `Money` salen del slice de Bookings** | Los tres slices restantes importan `Bookings.Models`; `AuraStay.Modules.Contracts` está vacío | Un tipo que cruza slices no vive dentro de uno de ellos. Las migraciones fijan los tipos donde estén: moverlos después cuesta una migración de más |
| **`RateRule.Through` ↔ `ThroughDate`** | El nombre en C# ya es correcto; solo el mapeo | Es el único nombre del dominio que no se puede traducir a `EndDate` sin reintroducir el error que evita |
| **`BlockKind` son seis y `Reason` también** | Ya coinciden al añadir `internal` | — |
| **`TaxRate` sale de la propiedad** | `Booking.TaxRate = 0.16m` y `PricingEngineMock(taxRate: 0.16m)` están clavados | `Properties.TaxRatePercent` es la fuente; el `TaxAmount` de la reserva sigue siendo snapshot |
| **`Money.Culture` pasa a ser por propiedad** | Hoy `es-MX` fijo en `Money.cs` **y una copia suelta** en `BookingKpiRow.razor:70` | `Properties.DefaultCurrency` + `Bookings.Currency` ya resuelven multi-moneda. Unificar las dos fuentes **antes** de mapear |
| **`CreatedBy` pasa de texto a FK** | `ManualBlocks`, `RateRules` y `Availability` guardan `"Recepción"` / `"Gerencia"` como cadena | `CreatedByUserId` es NOT NULL: el seed no puede crear bloqueos ni reglas sin una fila en `auth.Users`. Hace falta un usuario de sistema sembrado antes de cualquier dato operativo |
| **`PricingEngineMock` consulta `RateRules`** | Sigue con `+25%` de viernes y sábado hardcodeado | `BookingNightlyRates.AppliedRuleName` exige saber qué regla ganó cada noche, que es justo lo que devuelve `Resolve(unidad, noche)` |
| **El seed deja de ser aleatorio** | Hoy los mocks siembran en memoria con ocupación secuencial y ciclo de canales | Con BD, el seed es un script determinista o Testcontainers. Los tests del seed que hoy pasan atan invariantes que la BD tendrá que seguir cumpliendo |

**Orden recomendado:** remoto y push → `Unit.Id` y mover `Unit`/`Money` a `Common` o `Contracts` → unificar `Money.Culture` → `AppDbContext` con los seis esquemas y los filtros globales → configuraciones por entidad → primera migración → sustituir servicio por servicio, empezando por el dueño de cada dato (`Bookings`, luego `Availability`, luego `ManualBlocks` y `RateRules`).

---

## 11. Esquema `ops` (Operación del mostrador)

Añadido el 30 de noviembre de 2026 por la migración
**`20261201013747_LuggageStorageTables`**, la séptima. Es el primer esquema
que nace **después** que su pantalla: `/luggage/storage` se escribió contra un
mock porque aquí no había nada (apartado 32 de la bitácora), y estas cuatro
tablas son lo que esa pantalla pidió.

Cubre el **guardaequipaje** y, desde la octava migración
(`20261201142244_LostPropertyTables`), los **objetos perdidos**: dos tablas
más, descritas al final de esta sección.

### `ops.StorageRacks`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador de la bodega |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Propiedad dueña |
| `Area` | `string(80)` | NOT NULL | `Bodega Principal`, `Bell Desk`, `Cuarto Frágil` |
| `Name` | `string(80)` | NOT NULL | `Rack A`, `Mostrador`, `VIP` |
| `Capacity` | `int` | `CHECK >= 1` | **Bultos que caben, no folios** |
| `IsActive` | `bool` | NOT NULL | |
| `IsDeleted` | `bool` | NOT NULL | Soft delete con filtro global |

**UNIQUE** (`PropertyId`, `Area`, `Name`).

`Capacity` **se mide en bultos**. Una familia con seis maletas ocupa seis
huecos del rack; contar folios diría que una bodega de veinte espacios aguanta
veinte familias.

Es la **séptima tabla con soft delete**, y amplía la lista cerrada de las
Convenciones Globales: una bodega que se cierra tiene folios viejos
apuntándola, así que no se puede borrar de verdad.

### `ops.LuggageTags`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Code` | `string(32)` | NOT NULL | `TAG-07` |
| `Kind` | `TagKind` → `string(20)` | NOT NULL, DEFAULT `luggage` | `luggage` / `wristband`. Solo `luggage` cuenta para el pool del mostrador |
| `Uid` | `string(32)` | NULL | UID del chip. `NULL` hasta que se lee con el lector; nunca se inventa |
| `Material` | `string(60)` | NOT NULL, DEFAULT `''` | `Acrílico`, `PLA / 3D`, `Silicón` |
| `Condition` | `TagCondition` → `string(20)` | NOT NULL, DEFAULT `ok` | `ok` / `damaged` / `lost` / `retired`. Estado **físico**, no «en uso» |

**UNIQUE** (`PropertyId`, `Code`) — y no global: dos hoteles pueden tener cada
uno su `TAG-01` grabado, y lo normal es que los tengan.

**UNIQUE** (`PropertyId`, `Uid`) `WHERE Uid IS NOT NULL` — un chip no está en
dos tags, y un lote recién dado de alta tiene todos los UID vacíos.

**Desde la décima migración la gestiona también Dispositivos**, que no tiene
tabla de tags propia. `Condition` sustituyó a `IsActive` (los apagados pasaron a
`retired`), y las pulseras entraron en la misma tabla. El pool del mostrador es
`Kind = luggage AND Condition = ok`.

**No lleva columna de estado, y es la decisión central de este esquema.** Si un
tag está libre o tomado **se deriva** de los folios sin entregar; lo mismo el
estado de un folio, que sale de sus piezas. Una columna `IsInUse` que diga «en
uso» sobre un folio ya entregado es un tag perdido del inventario, y con
cuarenta etiquetas físicas eso deja al mostrador sin poder recibir equipaje en
una semana sin que nadie sepa por qué. Derivándolo, **liberarlos al entregar no
es un paso que se pueda olvidar**.

Esta tabla existe para saber **qué etiquetas se grabaron** y poder dar una de
baja cuando se rompa, no para llevar su estado momento a momento.

### `ops.UnitCleanings` *(Limpiezas de una unidad; migración `UnitCleaningPermission`)* — 29 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `UnitId` | `Guid` | **FK** → `core.Units` (`Cascade`) | |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` (`SetNull`) | La estancia cuya salida la dejó pendiente. `NULL` = se pidió a mano |
| `DirtyAtUtc` | `DateTime` | `DATETIME2(3)` | Desde cuándo está pendiente |
| `StartedAtUtc`, `StartedByUserId` | `DateTime?`, `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién empezó. `NULL` si se marcó lista directamente |
| `ReadyAtUtc`, `ReadyByUserId` | `DateTime?`, `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién terminó. `NULL` mientras siga abierta |
| `RowVersion` | `byte[]` | `rowversion` | Para no pisar el cambio de otra persona |

**UNIQUE filtrado** `IX_UnitCleanings_Open` (`UnitId`) `WHERE ReadyAtUtc IS NULL`: una unidad tiene como mucho una limpieza abierta.
**CHECK** `CK_UnitCleanings_Order`: empezar y terminar no pueden ser antes de quedar pendiente.
**El estado se deriva** de la última fila y de la estancia de hoy; `core.Units` no lo guarda.

### `ops.WristbandAssignments` *(Pulseras puestas a una estancia; migración `WristbandAssignments`)* — 10 de diciembre de 2026
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `LuggageTagId` | `Guid` | **FK** → `ops.LuggageTags` (`Restrict`) | Solo tags con `Kind = wristband`; lo valida el servicio |
| `BookingId` | `Guid` | **FK** → `core.Bookings` (`Restrict`) | La estancia |
| `BookingGuestId` | `Guid?` | **FK** → `core.BookingGuests` (`SetNull`) | A quién se le puso. `NULL` = el titular o alguien sin nombre capturado |
| `AssignedAtUtc` | `DateTime` | `DATETIME2(3)`, `SYSUTCDATETIME()` | |
| `AssignedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | |
| `ReturnedAtUtc` | `DateTime?` | `DATETIME2(3)` | `NULL` mientras la lleva puesta |
| `ReturnedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | |

**UNIQUE filtrado** (`LuggageTagId`) `WHERE ReturnedAtUtc IS NULL`: una pulsera no puede estar puesta en dos estancias a la vez. Si dos sesiones la ponen al mismo tiempo, la segunda choca aquí y el servicio lo explica.
**CHECK** `CK_WristbandAssignments_Returned`: `ReturnedAtUtc IS NULL OR ReturnedAtUtc >= AssignedAtUtc`.
**Índice** (`BookingId`, `ReturnedAtUtc`): las pulseras puestas de una estancia, que es lo que leen la puerta del panel y el detalle de la reserva.

**Libre o puesta se deriva, no se guarda**, por la misma razón que dejó a `ops.LuggageTags` sin columna de estado.
- Una pulsera está puesta si tiene una asignación sin `ReturnedAtUtc`.
- Las libres son `Kind = wristband AND Condition = ok`, sin asignación abierta y sin un folio de equipaje sin entregar que la tenga en `WristbandId`.
- Una que no regresa en la salida se cierra igual y el tag pasa a `Condition = lost`.

**El historial se queda.** Devolver no borra la fila: deja quién la puso, quién la recibió y cuándo. Por eso `Bookings` y `LuggageTags` son `Restrict`.
`BookingGuests` es `SetNull` porque borrar un acompañante no debe borrar el registro de una pulsera que sí se entregó.

### `ops.LuggageTickets`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Code` | `string(20)` | NOT NULL | `EQ-0048` |
| `GuestName` | `string(150)` | NOT NULL | |
| `GuestPhone` | `string(40)` | NULL | |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` (`SetNull`) | `NULL` si no está hospedado |
| `WristbandId` | `string(32)` | NULL | Pulsera NFC, en resorts de todo incluido |
| `StorageRackId` | `Guid` | **FK** → `ops.StorageRacks` (`Restrict`) | |
| `Moment` | `string(20)` | NOT NULL | `pre_check_in`, `post_check_out`, `temporary` |
| `ReceivedAtUtc` | `DateTime` | `DATETIME2(3)`, `SYSUTCDATETIME()` | |
| `ReceivedByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién lo recibió. `NULL` en los folios anteriores al 26 de diciembre de 2026 |
| `DeliveredAtUtc` | `DateTime?` | `DATETIME2(3)` | `NULL` mientras siga en bodega |
| `DeliveredByUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | Quién lo entregó. `NULL` si sigue en bodega o es anterior |
| `PartialReason` | `string(300)` | NULL | Por qué se entregó incompleto |

**UNIQUE** (`PropertyId`, `Code`).
**CHECK** `CK_LuggageTickets_Delivered`: `DeliveredAtUtc IS NULL OR DeliveredAtUtc >= ReceivedAtUtc`.

**Índice filtrado** (`PropertyId`, `ReceivedAtUtc`) `WHERE DeliveredAtUtc IS NULL`.
La bandeja con la que se abre el turno es «lo que sigue en bodega», y es casi
toda la carga de la pantalla: el filtrado la resuelve sin recorrer el
histórico, que es lo que crece sin parar. Mismo recurso que
`core.Units.IcalExportToken`, por un motivo distinto.

**`BookingId` nullable no es un descuido.** Mucha gente deja equipaje **sin
estar hospedada** —llega antes del check-in, o ni se aloja—, y la pantalla ya
distingue ese caso. `SetNull` por lo mismo que
`restaurant.RestaurantReservations`: borrar una reserva no puede llevarse por
delante el registro de unas maletas que están físicamente en la bodega.

**No hay columna de estado del folio.** Se deduce: sin piezas verificadas está
`InStorage`; con algunas, `Verifying`; con `DeliveredAtUtc`, `Delivered`. Y que
`PartialReason` esté lleno es lo único que distingue una entrega parcial de una
completa — no hay un segundo campo que pueda contradecir al primero.

### `ops.LuggagePieces`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `LuggageTicketId` | `Guid` | **FK** → `ops.LuggageTickets` (**`Cascade`**) | |
| `Tag` | `string(32)` | NOT NULL | Copia del código grabado |
| `Kind` | `string(20)` | NOT NULL | `suitcase`, `bag`, `box`, `sports` |
| `IsFragile` | `bool` | NOT NULL | |
| `Description` | `string(120)` | NULL | `Maleta rígida azul` |
| `VerifiedAtUtc` | `DateTime?` | `DATETIME2(3)` | `NULL` mientras siga guardada |

**UNIQUE** (`LuggageTicketId`, `Tag`) — un tag no se repite dentro del mismo
folio, que es lo que pasaría si alguien acerca dos veces la misma maleta al
lector. **Índice** en `Tag` suelto: de aquí sale el pool, y «qué folio tiene
tomado este tag» se pregunta en cada lectura de la consola del mostrador.

**Tabla propia y no una columna JSON del folio.** La verificación es pieza por
pieza —es lo que la pantalla de entrega lee y escribe todo el rato— y el pool
de tags se calcula de estas filas. En JSON ninguna de las dos cosas se puede
indexar ni consultar.

**`Tag` es una copia y no una FK a `ops.LuggageTags`.** El tag se reutiliza, y
el folio de hace tres meses tiene que seguir diciendo con qué etiqueta se
guardó aunque esa etiqueta esté hoy en otra maleta. Es un *snapshot*, igual que
`core.BookingNightlyRates.AppliedRuleName`.

**`Cascade`, y es la única FK del esquema `ops` que lo usa.** Encaja con el
criterio del apartado 7: en cascada van las hijas que no significan nada sin su
padre —`BookingNightlyRates`, `UnitImages`, `RestaurantSchedules`—, y en
`Restrict` las que tienen valor propio, como un pago o una bitácora. Un bulto
es de las primeras: no hay ningún caso en que se quiera conservar la fila de
una maleta cuyo folio se borró.

### Filtros globales

`StorageRacks`, `LuggageTags` y `LuggageTickets` filtran por `PropertyId`; solo
el primero añade `!IsDeleted`.

`LuggagePieces` es la **tercera excepción** a la regla de no navegar en un
filtro global, junto con `core.UnitAmenities` y `events.InquiryGuests`, y por
lo mismo que la segunda: no tiene `PropertyId` —cuelga de su folio— pero sí
navegación obligatoria al padre. Sin el filtro, un `db.LuggagePieces` suelto
—que es justo como se calcula el pool de tags— contaría los bultos de otra
propiedad, y el mostrador vería tags ocupados que no son suyos. Es además lo
que pide EF Core: sin él avisa con `EF10622`, y la regla de esta solución es
compilar con cero warnings.

### Datos de prueba

Solo en la base temporal de las pruebas (`tests/AuraStay.Tests/Support/Fixtures/`). Desde el 9 de diciembre de 2026 la aplicación no siembra nada.

`DatabaseSeeder.CompleteLuggageAsync` siembra **3 bodegas, los 40 tags y 5
folios con 16 bultos**, traduciendo lo que genera `LuggageSeed`, que es
como se siembra todo lo demás en este proyecto.

Una cosa no se copia del mock: **el nombre del huésped, cuando el folio tiene
reserva.** El mock inventó los suyos y no cuadran con los códigos que cita
—`AUR-2026-0087` es de Camila Castro en la Suite Poniente, y el mock lo daba
como Camila Toledo en la Suite Aura—. Como la pantalla saca ahora el código y
la unidad de la FK, conservar el nombre inventado pintaría un folio que se
contradice solo. Los folios sin reserva sí conservan el nombre del mock,
porque ahí no hay con qué contrastarlo.

El guardaequipaje se siembra **después de las reservas**: sus folios resuelven
la estancia por el código, y antes no habría ninguna que encontrar.

### `ops.LostItems`

Añadida el 1 de diciembre de 2026 por `20261201142244_LostPropertyTables`, la
octava migración. Es lo que pidió la pantalla `/luggage/lost-property`, que
Codex construyó antes contra un mock.

**No es el guardaequipaje**, aunque compartan esquema: allí se guarda lo que el
huésped entrega a sabiendas y aquí lo que aparece olvidado.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Code` | `string(20)` | NOT NULL | `OP-0112`, impreso en el QR de la bolsa |
| `Description` | `string(120)` | NOT NULL | |
| `CategoryId` | `Guid` | **FK** → `core.Categories` (`Restrict`) | Categoría |
| `SubcategoryId` | `Guid?` | **FK** → `core.Subcategories` (`SET NULL`) | Subcategoría, opcional |
| `IsHighValue` | `bool` | NOT NULL | Si es `true`, va a Caja Fuerte |
| `UnitId` | `Guid?` | **FK** → `core.Units` (`Restrict`) | Dónde apareció, si fue en una unidad |
| `Area` | `string(60)` | NULL | Dónde apareció, si fue en un área común |
| `FoundBy` | `string(80)` | NOT NULL | Quién del personal lo encontró |
| `FoundAtUtc` | `DateTime` | `DATETIME2(3)` | |
| `RetentionDays` | `int` | `CHECK IN (30, 60, 90)` | El vencimiento se calcula, no se guarda |
| `StorageLocation` | `string(120)` | NOT NULL | `Estante B · Bolsa 12`, `Caja Fuerte` |
| `BookingId` | `Guid?` | **FK** → `core.Bookings` (`SetNull`) | Estancia de quien probablemente lo olvidó |
| `NotifiedAtUtc` | `DateTime?` | `DATETIME2(3)` | |
| `NotifyChannel` | `string(20)` | NULL | `email`, `whatsapp` (mismo mapa que `notify`) |
| `NotificationMessage` | `string(2000)` | NULL | El texto que se avisó |
| `ClaimedAtUtc` | `DateTime?` | `DATETIME2(3)` | |
| `DeliveryMethod` | `string(20)` | NULL | `in_person`, `courier` |
| `ReceivedBy` | `string(100)` | NULL | |
| `ReceiverIdentification` | `string(100)` | NULL | Identificación, o número de guía si se envió |
| `ClaimNotes` | `string(1000)` | NULL | |
| `DisposedAtUtc` | `DateTime?` | `DATETIME2(3)` | |
| `DisposalReason` | `string(1000)` | NULL | Obligatorio al descartar |

**UNIQUE** (`PropertyId`, `Code`). **Índice filtrado** (`PropertyId`,
`FoundAtUtc`) `WHERE ClaimedAtUtc IS NULL AND DisposedAtUtc IS NULL`: la bandeja
abre en «en resguardo», que es lo único que se mueve.

Cinco **CHECK**:

- `CK_LostItems_Retention`: el plazo es 30, 60 o 90.
- `CK_LostItems_Place`: hay exactamente un lugar, unidad o área.
- `CK_LostItems_Closed`: un objeto se devuelve o se descarta, no las dos cosas.
- `CK_LostItems_Claim`: una entrega lleva quién recibió, su identificación y el método.
- `CK_LostItems_Disposal`: un descarte lleva su motivo.

**Sin columna de estado**, por lo mismo que el folio del guardaequipaje:
encontrado, notificado, reclamado o descartado se deduce de qué marca de tiempo
está llena (`LostPropertyRules.Status`). **El huésped no se copia**: nombre,
correo y teléfono salen de la reserva, así que el aviso va al teléfono que
tenga la reserva hoy y no al que tenía cuando se registró el hallazgo.

Un área común **sí** admite estancia: unas gafas olvidadas en el Beach Club
tienen dueño si alguien lo identifica.

### `ops.LostItemPhotos`

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `LostItemId` | `Guid` | **PK** y **FK** → `ops.LostItems` (**`Cascade`**) | Una foto por objeto |
| `ContentType` | `string(40)` | NOT NULL | `image/jpeg`, `image/png`, `image/webp`, `image/svg+xml` |
| `Data` | `varbinary(max)?` | | Solo fotos de antes de Cloudinary, hasta que el arranque las sube |
| `PublicId` | `string(255)?` | `CK_LostItemPhotos_Stored`: hay `Data` o `PublicId` | `public_id` en Cloudinary, de tipo **privado** |

Va en tabla aparte para que avisar, entregar o descartar no arrastren cientos
de KB que esas escrituras no tocan. Es la **cuarta excepción** a la regla de no
navegar en un filtro global: no tiene `PropertyId`, filtra por el de su objeto,
y sin ese filtro EF Core avisa con `EF10622`.

**La foto es privada en Cloudinary**: son pertenencias de huéspedes. El panel
la enseña en `/luggage/lost-property/photo/{objeto}`, que exige ver objetos
perdidos y redirige a un enlace firmado que caduca a los diez minutos.

### Datos de prueba de objetos perdidos

Solo en la base temporal de las pruebas (`tests/AuraStay.Tests/Support/Fixtures/`). Desde el 9 de diciembre de 2026 la aplicación no siembra nada.

`DatabaseSeeder.CompleteLostPropertyAsync` siembra los 8 hallazgos de
`LostPropertySeed`, 3 de ellos con foto. **Las estancias del mock no se
copian**: citaba `AUR-2026-0093` y `AUR-2026-0095`, que en la base son reservas
futuras. Cada hallazgo vinculado se ata a una estancia real que estaba en curso
el día que se encontró (o, si no hay ninguna, a la última que había terminado),
y su unidad pasa a ser la de esa estancia. Quedan 6 vinculados.

### `ops.Peripherals`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Name` | `string(120)` | NOT NULL | `Tiquetera térmica Bell Desk` |
| `Model` | `string(80)` | NOT NULL | `POS-80 · ESC/POS` |
| `Kind` | `DeviceKind` → `string(20)` | NOT NULL | `nfc_reader` / `printer_58` / `printer_80` / `qr_scanner` |
| `Connection` | `DeviceConnection` → `string(20)` | NOT NULL | `usb` / `network` / `browser` |
| `IpAddress` | `string(45)` | NULL | Solo para `network` |
| `Port` | `int?` | NULL | Solo para `network` |
| `Station` | `string(40)` | NOT NULL | `Recepción`, `Bell Desk`, `Restaurante`, `Almacén` |
| `IsActive` | `bool` | NOT NULL | En pausa o no |
| `LastProbeOk` | `bool?` | NULL | Resultado de la última prueba. `NULL` si nunca se probó |
| `LastHeartbeatAtUtc` | `DateTime?` → `datetime2(3)` | NULL | Hora de la última prueba con éxito |
| `UsageCount` | `int` | NOT NULL, CHECK `>= 0` | Usos en `UsageDate` |
| `UsageDate` | `DateOnly?` → `date` | NULL | Si no es hoy, los usos de hoy son cero |

**CHECK** `CK_Peripherals_Network`: un equipo `network` tiene IP y puerto entre
1 y 65535.

**«Conectado» es `LastProbeOk`**, no un latido: no hay agente en el mostrador
que lo mande. Una impresora de red se prueba con una conexión TCP desde el
servidor, solo a IPs privadas y a los puertos 9100, 515 y 631. USB y navegador
los confirma quien está delante, porque el servidor no los ve.

### `ops.FixedPlates`
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | |
| `Code` | `string(24)` | NOT NULL | `PLC-SUIT-01` |
| `Action` | `PlateAction` → `string(20)` | NOT NULL | `digital_menu` / `concierge` / `resort_agenda` |
| `LocationKind` | `PlateLocation` → `string(20)` | NOT NULL | `accommodation` / `restaurant` / `common_area` |
| `Location` | `string(120)` | NOT NULL | `Cabaña Coral`, `Brasa & Mar · Mesa 04` |
| `TargetPath` | `string(500)` | NOT NULL | Ruta local (`/guest/cabana-coral`) o URL HTTPS sin credenciales |
| `IsActive` | `bool` | NOT NULL | |
| `CreatedAtUtc` | `DateTime` → `datetime2(3)` | DEFAULT `SYSUTCDATETIME()` | |

**UNIQUE** (`PropertyId`, `Code`).

**No hay columna de escaneos.** Nadie los registra todavía: no existe la página
pública a la que apuntan (`/guest/…`, `/r/…`), así que la pantalla enseña cero.
Cuando exista el portal del huésped, los escaneos irán en su propia tabla de
eventos, no en un contador.

### Datos de prueba de dispositivos

Solo en la base temporal de las pruebas (`tests/AuraStay.Tests/Support/Fixtures/`). Desde el 9 de diciembre de 2026 la aplicación no siembra nada.

`DatabaseSeeder.CompleteDevicesAsync`: 4 periféricos y 8 placas de
`HardwareSeed`. Las placas de alojamiento toman unidades reales y su
slug. Los 40 tags existentes **se completan** con material y UID, y tres pasan a
dañado o extraviado si ningún folio los tiene. Se añaden 12 pulseras. Qué tag
está en uso no se siembra: lo dicen los folios.

`Peripherals` y `FixedPlates` filtran por `PropertyId`, sin soft delete.

### `ops.SupplyItems` *(Insumos del almacén)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Filtro global por propiedad |
| `Name` | `string(120)` | NOT NULL | `Café en grano 1 kg` |
| `Sku` | `string(30)` | NOT NULL | `INS-013`, en mayúsculas |
| `CategoryId` | `Guid` | **FK** → `core.Categories` (`Restrict`) | Categoría |
| `SubcategoryId` | `Guid?` | **FK** → `core.Subcategories` (`SET NULL`) | Subcategoría, opcional |
| `Measure` | `StockMeasure` → `string(20)` | NOT NULL | `piece` / `bottle` / `liter` / `kilogram` / `box` / `package` / `load`. Fija tras el primer movimiento |
| `Place` | `StockPlace` → `string(20)` | NOT NULL | `general` / `kitchen` / `cleaning` / `reception` |
| `Stock` | `decimal(12,3)` | CHECK 0–1,000,000 | Caché del último saldo; solo cambia junto con un movimiento |
| `Minimum` | `decimal(12,3)` | CHECK 0–1,000,000 | |
| `UnitCost` | `decimal(12,2)?` | CHECK 0–1,000,000 | Costo de referencia: el de la última compra |
| `Supplier` | `string(120)` | NOT NULL | Proveedor habitual, texto libre |
| `IsActive` | `bool` | NOT NULL | Desactivar no borra: el historial lo sigue nombrando |
| `Version` | `long` | Token de concurrencia | Sube con cada cambio; la pantalla lo devuelve como `ExpectedVersion` |
| `CreatedAtUtc` / `UpdatedAtUtc` | `DateTime` → `datetime2(3)` | NOT NULL | |

**UNIQUE** (`PropertyId`, `Sku`), también entre inactivos. Sin soft delete.

### `ops.SupplyMovements` *(Entradas, salidas y conteos — y las compras)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` (`Restrict`) | Filtro global por propiedad |
| `SupplyItemId` | `Guid` | **FK** → `ops.SupplyItems` (`Restrict`) | |
| `Type` | `StockMovementType` → `string(20)` | NOT NULL | `entry` / `exit` / `count` |
| `AtUtc` | `DateTime` → `datetime2(3)` | NOT NULL | |
| `Before` / `After` | `decimal(12,3)` | CHECK ≥ 0, `After` ≤ 1,000,000 | Saldo antes y después. Un conteo guarda el total contado |
| `Area` | `StockArea` → `string(20)` | NOT NULL | `kitchen` / `cleaning` / `units` / `maintenance` / `reception` / `purchase` / `count` |
| `UnitId` | `Guid?` | **FK** → `core.Units` (`Restrict`) | Solo en salidas a unidades |
| `Reference` | `string(160)` | NOT NULL | Proveedor, nota o motivo del ajuste |
| `Notes` | `string(500)` | NOT NULL | |
| `StaffUserId` | `Guid?` | **FK** → `auth.Users` (`Restrict`) | De la sesión. Nulo en la semilla |
| `StaffName` | `string(120)` | NOT NULL | Nombre de quien registró, tal como se llamaba entonces |
| `ItemName` / `ItemSku` / `ItemCategory` / `ItemCategoryTone` / `ItemMeasure` | snapshot | NOT NULL | Foto del insumo, con el nombre y el color de su categoría: renombrarlo no reescribe el historial |
| `PurchaseUnitCost` | `decimal(12,2)?` | | Solo en compras |
| `PreviousUnitCost` | `decimal(12,2)?` | | Costo de referencia antes de la compra, leído de la fila |
| `Payment` | `StockPayment?` → `string(20)` | | `cash` / `transfer` / `card` / `courtesy`. Su presencia hace de la entrada una compra |

Índices: (`PropertyId`, `AtUtc`) y (`SupplyItemId`).

**CHECK de dirección:** una entrada sube el saldo, una salida lo baja y un
conteo lo cambia. **CHECK de compra:** costo y pago van juntos, solo en
entradas, y una cortesía cuesta cero. **CHECK de unidad:** `UnitId` solo en
salidas con área `units`.

**No hay tabla de compras.** Una compra es una entrada con pago, y la pestaña
«Compras y costos» la proyecta de aquí. Una segunda tabla sería otra fuente
del mismo gasto. El total (cantidad × costo) se calcula y no se guarda, así
que no hay columna que pueda desbordar `decimal(12,2)`. Una compra **no** es
un cobro de `core.Payments` ni un asiento de caja: «Efectivo / Caja chica»
solo clasifica el gasto.

### Datos de prueba del almacén

Solo en la base temporal de las pruebas (`tests/AuraStay.Tests/Support/Fixtures/`). Desde el 9 de diciembre de 2026 la aplicación no siembra nada.

`DatabaseSeeder.CompleteSuppliesAsync`: los 12 insumos de `SupplySeed`,
su saldo de apertura y los 8 movimientos de hoy (20 movimientos, 3 de ellos
compras). El saldo concilia con el historial. Las 3 compras «previas a la
apertura» del mock **no se siembran**: no tienen movimiento, y sembrarlas
obligaría a inventar entradas que sumarían existencias dos veces.


### `ops.GuestConversations` *(Chat de Atención al huésped — una por estancia)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `BookingId` | `uniqueidentifier` | | FK → `core.Bookings`. **Único**: una conversación por estancia |
| `CreatedAtUtc` | `datetime2(3)` | | |
| `LastMessageAtUtc` | `datetime2(3)` | | Ordena la bandeja |
| `StaffReadAtUtc` | `datetime2(3)` | ✓ | Lo del huésped posterior cuenta como no leído |
| `GuestReadAtUtc` | `datetime2(3)` | ✓ | |

Índice: (`PropertyId`, `LastMessageAtUtc`).

### `ops.GuestMessages` *(Un mensaje por fila mientras dura la estancia)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK. **Lo genera quien escribe**: un reintento no duplica |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `ConversationId` | `uniqueidentifier` | | FK → `ops.GuestConversations`, en cascada |
| `Author` | `ChatAuthor` → `string(20)` | | `guest` / `staff` / `system` |
| `IsInternal` | `bit` | | Nota interna: nunca llega al huésped |
| `StaffUserId` | `uniqueidentifier` | ✓ | FK → `core.Users` |
| `StaffName` | `nvarchar(120)` | | Nombre tal como era al escribir |
| `Body` | `nvarchar(1000)` | | |
| `SentAtUtc` | `datetime2(3)` | | |

Índice: (`ConversationId`, `SentAtUtc`). **CHECK:** solo el personal escribe
notas internas y solo el personal lleva usuario.

### `ops.GuestConversationArchives` *(El hilo de una estancia ya cerrada)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `BookingId` | `uniqueidentifier` | | FK → `core.Bookings`. **Único** |
| `OpenedAtUtc` / `ClosedAtUtc` | `datetime2(3)` | | |
| `MessageCount` | `int` | | |
| `Transcript` | `varbinary(max)` | | JSON comprimido con gzip (`ChatRules.Compress`), notas internas incluidas |

`ChatArchiveService` revisa cada 15 minutos: estancia que ya no está en casa
y cuya salida, más `ChatStorage:ArchiveGraceHoursAfterCheckout` horas (24 por
omisión), ya pasó. Se escribe el histórico y se borra la conversación con sus
mensajes **en el mismo `SaveChanges`**.

### `ops.GuestPortalAccess` *(El PIN del portal del huésped)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `BookingId` | `uniqueidentifier` | | PK y FK → `core.Bookings`, en cascada |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `PinHash` | `nvarchar(200)` | | Hash de Identity. El PIN solo se ve al generarlo |
| `IssuedAtUtc` | `datetime2(3)` | | Va dentro del token del portal: regenerar expulsa al anterior |
| `FailedAttempts` | `int` | | CHECK ≥ 0. A los 5 fallos se bloquea |
| `LockedUntilUtc` | `datetime2(3)` | ✓ | 15 minutos de bloqueo |

El portal vale mientras la reserva esté en `checked_in` **y** no haya llegado
la hora de salida (la de la reserva o, si no hay, la de la casa). Sin semilla:
los PINs y los mensajes nacen del uso.

### `ops.ServiceOrders` *(Pedidos de servicio a la unidad)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `BookingId` | `uniqueidentifier` | | FK → `core.Bookings`, `Restrict`: un folio con cargos no se borra por detrás |
| `Code` | `nvarchar(20)` | | Folio `SRV-0012`. **Único por propiedad** |
| `CommandId` | `uniqueidentifier` | | El envío del cliente. **Único** por (`PropertyId`, `BookingId`, `CommandId`): la idempotencia |
| `Channel` | `ServiceOrderChannel` → `string(20)` | | `portal` / `phone` |
| `Billing` | `ServiceOrderBilling` → `string(20)` | | `room` / `on_delivery` / `free` |
| `State` | `ServiceOrderState` → `string(20)` | | `received` / `in_progress` / `delivered` / `cancelled` |
| `Notes` | `nvarchar(500)` | | Lo que escribió quien pidió |
| `ScheduledAtUtc` | `datetime2(3)` | ✓ | Hora pactada; antes de ella no se entrega |
| `Total` | `decimal(12,2)` | | Suma de las líneas, congelada al crear. CHECK ≥ 0 |
| `ChargeReference` | `nvarchar(40)` | ✓ | El folio del cargo. **Su presencia es la prueba** de que se escribió en la reserva |
| `PaymentId` | `uniqueidentifier` | ✓ | FK → `core.Payments` si se cobró al entregar |
| `CreatedByUserId` | `uniqueidentifier` | ✓ | FK → `auth.Users`. `null` cuando lo pidió el huésped |
| `ClosedByUserId` | `uniqueidentifier` | ✓ | Quien lo entregó o lo canceló |
| `CancelReason` | `nvarchar(300)` | ✓ | Solo en los cancelados |
| `ReverseReason` | `nvarchar(300)` | ✓ | Solo en `reversed`: por qué se anuló una entrega cargada |
| `ReversedByUserId` | `uniqueidentifier` | ✓ | FK → `auth.Users`. Quien anuló, con autorización crítica de Pagos |
| `RefundPaymentId` | `uniqueidentifier` | ✓ | FK → `core.Payments`: el reembolso, si la entrega se había cobrado |
| `CreatedAtUtc` | `datetime2(3)` | | |
| `DeliveredAtUtc` / `CancelledAtUtc` / `ReversedAtUtc` | `datetime2(3)` | ✓ | |
| `RowVersion` | `rowversion` | | Testigo: dos entregas simultáneas no cargan el folio dos veces |

Índices: (`PropertyId`, `Code`) único, (`PropertyId`, `BookingId`,
`CommandId`) único, (`BookingId`, `CreatedAtUtc`) y (`PropertyId`, `State`).
**CHECK:** el cargo y el cobro solo existen en los entregados **y en los
anulados**, que los conservan como prueba de lo que pasó; los dos llevan hora
de entrega; cancelado lleva motivo y hora, y lo no cancelado no los lleva;
anulado lleva motivo, hora y autor, y solo anulado los lleva.

**Anular una entrega** (`reversed`, desde el 3 de diciembre de 2026) es la
única salida de `delivered`. En una transacción: resta el cargo de
`ServicesAmount` y `TotalAmount`, y si se cobró, crea el reembolso
(`refund`, mismo canal, `RefundsPaymentId` al cobro), pasa el cobro a
`refunded` y resta `PaidAmount`. Si el cobro ya tenía reembolsos hechos desde
Pagos, se niega.

### `ops.ServiceCatalogItems` *(Catálogo propio de servicios; migración `ServiceCatalogAndMenuPdf`)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK. La clave en los pedidos es `service:{Id}` |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties`; filtro global |
| `Name` | `nvarchar(120)` | | Único por (`PropertyId`, `Name`) |
| `Description` | `nvarchar(300)` | ✓ | Lo que lee el huésped debajo del nombre |
| `CategoryId` | `uniqueidentifier` | | FK → `core.Categories` (`Restrict`) |
| `SubcategoryId` | `uniqueidentifier` | ✓ | FK → `core.Subcategories` (`SET NULL`) |
| `AreaId` | `uniqueidentifier` | ✓ | FK → `core.Categories` (`Restrict`), catálogo `service_areas`. Obligatoria al guardar |
| `Area` | `nvarchar(80)` | | El nombre del área; cambia al renombrarla |
| `Price` | `decimal(12,2)` | | CHECK ≥ 0; cero es sin cargo |
| `IsActive` | `bit` | | Apagado = no se ofrece, pero no se pierde |
| `SortOrder` | `int` | | Orden dentro de la categoría |
| `CreatedAtUtc` | `datetime2(3)` | | `SYSUTCDATETIME()` |

Los alimentos no están aquí: son de `restaurant.Dishes`. Borrar es físico,
sin `IsDeleted` (no entra en la lista cerrada de borrado lógico): las líneas
de pedido copian clave, nombre y precio, así que retirar un servicio no
reescribe ningún folio. Las claves viejas `addon:…` y `assist:…` siguen en
las líneas guardadas antes del 4 de diciembre de 2026.

### `ops.ServiceOrderLines` *(Las líneas, con el precio del día que se pidió)*

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `ServiceOrderId` | `uniqueidentifier` | | FK → `ops.ServiceOrders`, en cascada |
| `CatalogKey` | `nvarchar(60)` | | **Copia, no FK**: el catálogo puede dejar de tener la clave |
| `Name` | `nvarchar(120)` | | El nombre con el que se pidió |
| `Category` / `CategoryTone` | `nvarchar(80)` / `nvarchar(10)` | | **Copia, no FK**: nombre y color de la categoría cuando se pidió. Los platillos llevan «Alimentos» |
| `Area` | `nvarchar(80)` | | Quién lo prepara |
| `AssignedToUserId` | `uniqueidentifier` | ✓ | FK → `auth.Users`. El responsable de esa área en este pedido |
| `UnitPrice` / `LineTotal` | `decimal(12,2)` | | CHECK ≥ 0 |
| `Quantity` | `int` | | CHECK entre 1 y 20 |

**Por qué el precio se copia:** el pedido de ayer costó lo que costó. Si la
línea apuntara al catálogo, subir la carta reescribiría folios cerrados.

**Lo que escribe la entrega.** En un solo `SaveChanges`, y con el
`RowVersion` de las dos filas como testigo:

1. el pedido pasa a `delivered` y toma su `ChargeReference`;
2. `core.Bookings.ServicesAmount` y `TotalAmount` suben el importe;
3. si se cobró en el momento, nace la fila de `core.Payments` (`balance`,
   `succeeded`) y `PaidAmount` sube con ella.

Cortesías y pedidos sin importe no tocan nada de lo anterior. Sin semilla: los
pedidos nacen del uso.

### `ops.StaffGoals` *(Metas del personal)* — 3 de diciembre de 2026
Objetivos que **gerencia asigna** a cada persona del equipo. El sistema no
mide a nadie por su cuenta: el avance (`Actual`) también lo registra gerencia.

| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, `Restrict` | Propiedad |
| `UserId` | `Guid` | **FK** → `auth.Users`, `Restrict` | A quién se le asignó |
| `Title` | `string(120)` | NOT NULL | Del catálogo, el título del indicador; si no, el de gerencia |
| `Origin` | `string(10)` | NOT NULL | `catalog` o `custom` |
| `MetricKey` | `string(40)` | NULL | Clave del indicador del catálogo. Obligatoria en `catalog` y prohibida en `custom` (`CK_StaffGoals_Origin`) |
| `Unit` | `string(10)` | NOT NULL | `%`, `$`, `#`, `Sí/No`, `min` |
| `Rule` | `string(10)` | NOT NULL | `minimum` / `maximum` |
| `Target`, `Actual` | `decimal(14,2)` | 0–100,000,000; ≤ 100 si es `%` | Objetivo y avance registrado |
| `Priority` | `string(10)` | NOT NULL | `normal` / `high` (pesa doble en el promedio) |
| `StartDate`, `EndDate` | `DateOnly` | Inicio el día 1; fin ≥ inicio | Vigencia mensual o trimestral |
| `Quarterly` | `bool` | NOT NULL | Tres meses desde el inicio |
| `CreatedByUserId`, `UpdatedByUserId` | `Guid` | **FK** → `auth.Users`, `Restrict` | Quién la asignó y quién la tocó por última vez |
| `CreatedAtUtc`, `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | |
| `RowVersion` | `rowversion` | | Quien guarda con una versión vieja recibe aviso en vez de pisar |

Índices: `(PropertyId, StartDate, EndDate)`, `(PropertyId, UserId)`, y
**`UX_StaffGoals_MetricStart`**, único en
`(PropertyId, UserId, MetricKey, StartDate)` filtrado a `MetricKey IS NOT NULL`.
El traslape con otra vigencia (una trimestral y una mensual que empieza dentro
de ella) lo comprueba `StaffGoalStore` en una transacción serializable. Cada
escritura deja línea en `auth.AuditEntries`, módulo `reports`.

### `ops.StaffGoalNotes` *(Notas privadas de gerencia)*
| Columna | Tipo (C# / SQL) | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | Identificador |
| `PropertyId` | `Guid` | **FK** → `core.Properties`, `Restrict` | Propiedad |
| `UserId` | `Guid` | **FK** → `auth.Users`, `Restrict` | De quién es la nota |
| `Month` | `DateOnly` | Día 1 (`CK_StaffGoalNotes_Month`); **UNIQUE (PropertyId, UserId, Month)** | Mes |
| `Body` | `string(2000)` | NOT NULL | Texto. Guardarla vacía la borra |
| `UpdatedByUserId` | `Guid` | **FK** → `auth.Users`, `Restrict` | Última persona que la escribió |
| `UpdatedAtUtc` | `datetime2(3)` | NOT NULL | |
| `RowVersion` | `rowversion` | | |

Solo Admin o SuperAdmin la leen o escriben. La bitácora registra que se
guardó, **sin copiar el texto**.

### `ops.CashShifts` *(Turnos de caja)* — 3 de diciembre de 2026

| Columna | Tipo | Nulo | Notas |
|---|---|---|---|
| `Id` | `uniqueidentifier` | | PK |
| `PropertyId` | `uniqueidentifier` | | FK → `core.Properties` |
| `Code` | `nvarchar(20)` | | `T-20261203-01`. Único por propiedad |
| `CommandId` | `uniqueidentifier` | | Único por propiedad: un doble clic no abre dos turnos |
| `Status` | `CashShiftStatus` → `string(10)` | | `open` / `closed` |
| `OpeningFloat` | `decimal(12,2)` | | Fondo de apertura. CHECK ≥ 0 |
| `FloatSource` | `CashFloatSource` → `string(10)` | ✓ | De dónde salió el fondo al abrir: `personal` (igual al fondo propio de la persona), `hotel` (sin fondo propio e igual al del hotel) o `manual` (cualquier otro importe). `null` en las cajas de antes del 15 de diciembre de 2026: no se adivina. Migración `CashShiftFloatSource` |
| `OpenedByUserId` / `OpenedByName` | `uniqueidentifier` / `nvarchar(120)` | | El usuario de la sesión, con su nombre copiado |
| `OpenedAtUtc` / `ClosedAtUtc` | `datetime2(3)` | `ClosedAtUtc` ✓ | Cerrado lleva hora de cierre y solo cerrado (CHECK) |
| `UpdatedAtUtc` | `datetime2(3)` | | Lo toca cada corte y cada salida, para mover el `RowVersion` |
| `RowVersion` | `rowversion` | | Una salida registrada mientras se cuenta hace fallar el corte |

**`UX_CashShifts_OneOpen`**: índice único (`PropertyId`, `OpenedByUserId`) filtrado por
`Status = 'open'`. Desde el 14 de diciembre de 2026 (migración `CashBoxesPerPerson`) cada turno es la **cajita** de quien lo abre: una abierta por persona, varias a la vez en el hotel. Lo sostiene el índice, no el `if`.

El turno no guarda sumas. Su esperado sale de los cobros sellados con su id en
`core.Payments.CashShiftId` (efectivo, transferencia, terminal), de
`ops.CashOutflows` y de las compras de Insumos pagadas en efectivo por esa
persona (`ops.SupplyMovements.StaffUserId`, leídas de su fila y nunca
copiadas). Las pasarelas ya no entran en ninguna cajita. Un cobro reembolsado entero sigue contando como cobro: el reembolso
se resta aparte.

### `ops.CashOutflows` *(Salidas de efectivo que no son reembolsos)*

`Id`, `PropertyId`, `CashShiftId` (FK, `Restrict`), `CommandId` (único por
propiedad), `Concept` `nvarchar(200)`, `Amount` `decimal(12,2)` CHECK > 0,
`RegisteredByUserId` (FK) y `RegisteredByName`, `AtUtc`. No se deja sacar más
de lo que debería haber en caja.

`ApprovedByUserId` `Guid?` (FK → `auth.Users`, `Restrict`): quien autorizó con
su PIN una salida por encima del tope del hotel (`OutflowLimit` de
`ops.PropertyCashSettings`). `NULL` si no hizo falta, y en el reparto de
propinas, que no pasa por el tope porque el importe lo calcula el servidor.
Añadida el 15 de diciembre de 2026 (migración `PinLockoutAndOutflowApproval`).

### `ops.CashCuts` *(Arqueos X y Z, congelados)*

Todos los importes se copian al guardar, en `decimal(14,2)`: `OpeningFloat`,
`CashReceipts`, `CashRefunds`, `OutflowsTotal`, `ExpectedCash`,
`CountedCash`, `RetainedFloat`, y esperado/confirmado de transferencia y
terminal; Stripe y Mercado Pago solo esperado. Identidades:
`CountedByUserId`/`Name` (**declarado**), `ReceivedByUserId`/`Name`
(obligatorio en Z, distinto de quien cuenta, CHECK), `RecordedByUserId`/`Name`
(**la sesión**, comprobado) e `IdentitySource` en palabras para el ticket.
`Code` `X-0004` / `Z-0005` con numeración compartida, único por propiedad;
`CommandId` único por propiedad. **`UX_CashCuts_OneFinal`**: un solo Z por
turno. El PIN de mostrador no se guarda.

**Bandera roja** (migración `CashBoxesPerPerson`): `DiscrepancyLimit` `decimal(12,2)?` es el tope del hotel congelado al cortar (`NULL` en los cortes anteriores); `IsFlagged` `bit` marca el Z cuya diferencia lo pasó, con índice filtrado `IsFlagged = 1`. La revisión de gerencia: `ReviewedByUserId` (sin FK: el corte es una copia congelada y guarda también el nombre), `ReviewedByName` `nvarchar(120)`, `ReviewedAtUtc` y `ReviewNote` `nvarchar(300)`. La bandera no se borra al revisar.

### `ops.PropertyCashSettings` *(Reglas de caja del hotel)* — 14 de diciembre de 2026

`PropertyId` (**PK**, FK `Cascade`), `DiscrepancyLimit` (tope de descuadre, por defecto 50), `OutflowLimit` (salida de efectivo sin autorización, por defecto 500; desde el 15 de diciembre de 2026, superarlo exige autorización de otra persona con dos PIN; igualarlo no la exige) y `DefaultFloat` (fondo de quien no tiene uno propio, por defecto 0), los tres `decimal(12,2)` con CHECK `>= 0`, y `UpdatedAtUtc`. Sin fila valen los de por defecto. Filtro global por `PropertyId`.

### `ops.CashCutDenominations` y `ops.CashCutOutflows`

El desglose del conteo —(`CashCutId`, `Value`, `IsBill`) único, `Quantity`
entre 0 y un millón— y las salidas tal como estaban al cortar, con
`SourceId` e `IsSupplyPurchase` en vez de FK: el ticket se reimprime igual
aunque la fuente cambie. Las dos en `Cascade` desde su corte.

### `ops.SupplyCounts` y `ops.SupplyCountLines` *(Conteos físicos de bodega)*

La cabecera que faltaba: un conteo en el que todo cuadró no dejaba ningún
movimiento y desaparecía sin rastro. `SupplyCounts`: `Code` `CNT-0001` y
`CommandId`, únicos por propiedad; `Blind`; `CounterUserId`/`Name`
(declarado) y `RecordedByUserId`/`Name` (sesión). `SupplyCountLines`: una por
insumo y conteo, con nombre, SKU, medida, ubicación y costo copiados,
`SystemStock` leído de la fila al guardar, `Counted`, `Reason` y
`SupplyMovementId`. **CHECK:** sin diferencia no hay movimiento, y con
diferencia tiene que haberlo. Los ajustes siguen siendo movimientos `count`
de `ops.SupplyMovements` con `Reference = Code`.
