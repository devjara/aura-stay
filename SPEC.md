# SPEC.md — Sistema de Reservas Directas para Hospitalidad (V1 - El Cerebro)

## 1. Contexto, Stack y Blindaje de Alcance

### Stack Tecnológico
- **Framework:** .NET 9 (o .NET 8 LTS)
- **Panel Admin:** Blazor Web App (`InteractiveServer`) con tema **Vyzor** podado a **9 vistas operativas**.
- **API Pública (4 Pieles Penpot):** ASP.NET Core Minimal APIs (`aura-cabanas`, `auralps-beach`, `aurea`, `coastal-almanac`).
- **Arquitectura:** Vertical Slice Architecture (VSA) + Modular Monolith por carpetas de dominio (`MediatR` + `FluentValidation` + `SignalR` para alertas en tiempo real).
- **Base de Datos:** SQL Server + Entity Framework Core (Code-First / Migrations) con esquemas separados por módulo (`core`, `cms`, `events`, `restaurant`, `notify`).
- **Tests:** xUnit + Testcontainers (SQL Server) obligatorios para las **7 Funciones Especializadas**.

### Blindaje de Alcance V1 vs V2 (ESTRICTO)
- **SÍ ENTRA EN V1:**
  - Motor de reservas directas con concurrencia real y bloqueo temporal (10–15 min).
  - Sincronización iCal bidireccional (cada 15 min) con OTAs (Booking, Airbnb, Expedia).
  - Cotización dinámica (temporadas, días de semana, mínimo de noches, cupones, addons).
  - Pagos en línea (Stripe / Mercado Pago: total o anticipo) + registro de pagos en recepción.
  - Hoja de operación diaria: reporte imprimible/PDF de llegadas y salidas del día.
  - CMS dinámico multi-idioma (ES/EN + extensible) y multi-moneda (MXN/USD/EUR) + switch WhatsApp.
  - Eventos (Agenda pública del resort + bandeja de solicitudes privadas/bodas).
  - Restaurante (Catálogo de restaurantes, menús PDF/JSON y reservas de mesa por turno/cupo).
  - Notificaciones (Campana en tiempo real en Vyzor vía SignalR + Email + enlace/plantilla WhatsApp + bitácora).
- **PROHIBIDO EN V1 (Postergado a V2 como módulos cobrables):**
  - NO construir Channel Manager XML / API directa con OTAs.
  - NO construir POS de restaurante, comandas a cocina, recetas, mermas ni inventario de insumos.
  - NO construir contabilidad general. (La facturación electrónica dejó de estar aquí el 30 de diciembre de 2026: empieza por México, ver `docs/technical/modules/invoicing.md`.)

---

## 2. Arquitectura Vertical Slice + Escalabilidad Modular

```text
ResortPlatform.sln
├── src/
│   ├── Resort.Web/                          # Host único: Blazor Admin (Vyzor) + Minimal APIs Públicas
│   │   ├── Common/
│   │   │   ├── Persistence/                 # AppDbContext (multi-schema), Interceptors, Migrations
│   │   │   ├── Modules/                     # IFeatureModule, ModuleRegistry, EnabledModulesGuard
│   │   │   ├── Events/                      # Domain Events (MediatR INotification)
│   │   │   └── Results/                     # Result<T>, Error
│   │   │
│   │   ├── Features/                        # VERTICAL SLICES AGRUPADOS POR MÓDULO
│   │   │   ├── Hospitality/                 # [Módulo Core - Siempre activo]
│   │   │   │   ├── Properties/              # CRUD Propiedad & Config
│   │   │   │   ├── Units/                   # CRUD Unidades & Galerías
│   │   │   │   ├── RateRules/               # CRUD Reglas de Tarifa
│   │   │   │   ├── Addons/                  # CRUD Servicios Premium
│   │   │   │   ├── PromoCodes/              # CRUD Cupones
│   │   │   │   ├── ManualBlocks/            # CRUD Bloqueos & Huéspedes
│   │   │   │   ├── Availability/            # [ESPECIALIZADO] AvailabilityService (sp_getapplock)
│   │   │   │   ├── Pricing/                 # [ESPECIALIZADO] PricingEngine
│   │   │   │   ├── IcalSync/                # [ESPECIALIZADO] IcalSyncService + BackgroundService
│   │   │   │   ├── Payments/                # [ESPECIALIZADO] PaymentService + Webhooks
│   │   │   │   ├── Bookings/                # [ESPECIALIZADO] BookingLifecycleService
│   │   │   │   └── Reporting/               # [ESPECIALIZADO] ReportingService + PDF Llegadas
│   │   │   │
│   │   │   ├── Cms/                         # [Módulo CMS] CRUD cms_sections + Upload/Compresión
│   │   │   ├── Events/                      # [Módulo Eventos] Agenda Resort + Leads Bodas/Privados
│   │   │   ├── Invoicing/                   # [Módulo Facturación] Facturas + Datos de facturación
│   │   │   ├── Restaurant/                  # [Módulo Restaurante] Menús + Reservas de Mesa
│   │   │   └── Notifications/               # [ESPECIALIZADO] NotificationService + SignalR Hub
│   │   │
│   │   ├── Components/                      # Layout Vyzor (Sidebar dinámico según enabled_modules)
│   │   └── Program.cs
│   │
│   ├── AuraStay.Invoicing/                  # Reglas fiscales por país, sin base ni pantallas
│   │
│   └── Resort.Modules.Contracts/            # Contratos compartidos para futuros módulos V2 (POS, CFDI)
│
└── tests/
    └── Resort.Tests/                        # Tests de concurrencia, pricing, webhooks, iCal y estados
```
