# Correo por Resend · lo que falta del usuario

**Estado:** pendiente. El código está en `develop` desde el 14 de diciembre de
2026 (apartado 95 de la bitácora), pero **no sale ningún correo real** hasta
completar esta lista. Mientras tanto, los correos se dan por enviados y se
escriben en el log.

El cómo funciona por dentro está en
[`docs/technical/common/email.md`](../technical/common/email.md).

## 1. Cuenta y dominio de AuraStay

- [ ] Crear la cuenta en [resend.com](https://resend.com).
- [ ] Elegir el dominio de AuraStay desde el que firmarán los hoteles sin
      dominio propio. Mejor un **subdominio solo para esto**, por ejemplo
      `correo.aurastay.com`: si algún día algo sale mal, no afecta al correo
      personal ni al de ventas.
- [ ] Darlo de alta en Resend (*Domains → Add domain*).
- [ ] Poner en el DNS de ese dominio los registros que enseña Resend (SPF,
      DKIM y el MX de rebotes).
- [ ] Añadir un registro DMARC: nombre `_dmarc`, tipo `TXT`, valor
      `v=DMARC1; p=none; rua=mailto:<un correo tuyo>`. Sin él, Gmail y Yahoo
      mandan a spam o rechazan.
- [ ] Esperar a que Resend lo marque como **Verified**. El DNS puede tardar
      unas horas.

## 2. Clave de la API

- [ ] Crear una clave en Resend (*API Keys*) con permiso **Full access**: hace
      falta para enviar y para dar de alta los dominios de los hoteles.
- [ ] Una clave por ambiente (dev y, cuando toque, UAT). Así se puede revocar
      una sin tocar la otra.

## 3. Webhook de avisos de entrega

- [ ] En Resend, *Webhooks → Add endpoint*, con la URL
      `https://<url pública de dev>/api/webhooks/resend`.
- [ ] Marcar los eventos `email.delivered`, `email.delivery_delayed`,
      `email.bounced`, `email.complained` y `email.failed`.
- [ ] Copiar el **signing secret** (empieza por `whsec_`).

## 4. GitHub (repositorio → Settings)

**Secrets → Actions:**

- [ ] `DEV_RESEND_API_KEY`: la clave del paso 2.
- [ ] `DEV_RESEND_WEBHOOK_SECRET`: el `whsec_…` del paso 3.

**Variables → Actions:**

- [ ] `DEV_PUBLIC_URL`: la URL con la que se abre el panel de dev, sin barra
      final (`https://…`). Con ella se arman los enlaces de los correos.
- [ ] `EMAIL_PLATFORM_DOMAIN`: el dominio del paso 1 (`correo.aurastay.com`).

UAT lleva los mismos con prefijo `UAT_`, cuando se pase algo a UAT.

Después, cualquier despliegue a dev los recoge solo. Si falta alguno, el
despliegue sigue pero avisa con un *warning*.

## 5. Comprobar

- [ ] Dar de alta a alguien en *Usuarios y roles* con un correo tuyo y
      comprobar que llega la invitación.
- [ ] Probar «¿Olvidaste tu contraseña?» en el login.
- [ ] Mandar un correo a la dirección que da [mail-tester.com](https://www.mail-tester.com)
      y apuntar a una nota de 9 o más.
- [ ] En Gmail, «Mostrar original» debe decir `SPF: PASS`, `DKIM: PASS` y
      `DMARC: PASS`.

## Opcional: probar en local

```bash
dotnet user-secrets set "Email:ResendApiKey" "re_…" --project src/AuraStay.Web
```

Sin clave, en local el correo completo (enlace incluido) sale en el log de la
aplicación, que basta para recorrer el flujo.
