# Módulos contratados · notas técnicas

## Código

### [`Features/Admin/Modules/ContractedModules.razor`](../../../src/AuraStay.Web/Features/Admin/Modules/ContractedModules.razor)

`[Authorize(Policy = "module:users:critical", Roles = "SuperAdmin")]`: un mismo
atributo con política y rol exige los dos. El rol es lo que de verdad la
restringe. La política está porque `StaffAccessRulesTests` exige que toda
página del panel pida un módulo, para que ninguna quede abierta a cualquiera
con sesión; SuperAdmin la cumple siempre.

El interruptor se deshabilita mientras guarda y la lista se relee al terminar,
haya ido bien o mal, para no dejar el switch en un estado que no es el guardado.
Los avisos de resultado van por `ToastService` (`Common/Ui/Toasts`), abajo al centro.

### [`Features/Admin/Modules/Services/ContractedModuleService.cs`](../../../src/AuraStay.Web/Features/Admin/Modules/Services/ContractedModuleService.cs)

#### `ContractedModuleService`

Comprueba SuperAdmin en el servicio además de en la página: la página no es la
única puerta posible.

#### `ContractedModuleService.SetCmsAsync()`

Repetir el mismo estado no escribe nada ni deja entrada en la bitácora. La
entrada usa `ModuleAccess.Cms` como módulo, para que aparezca junto al resto
de la actividad del CMS de esa propiedad.

## Pruebas

Ver la sección **Pruebas** de [Common/Modules](../common/modules.md).
