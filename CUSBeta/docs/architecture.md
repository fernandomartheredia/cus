# Arquitectura inicial

## Componentes

```text
Next.js web app -> ASP.NET Core API -> MySQL
                              |
                              +-> PDF storage
                              +-> SMTP
                              +-> WhatsApp share link / Cloud API futura
```

## Backend

La API esta organizada por carpetas:

- `Endpoints`: definicion REST.
- `Services`: casos de uso y reglas de aplicacion.
- `Data`: conexion MySQL.
- `Dtos`: contratos HTTP.
- `Domain`: constantes de roles, estados y canales.
- `Infrastructure`: opciones y errores normalizados.

La persistencia usa Dapper + MySqlConnector. Esto mantiene el backend ligero y explicito para el MVP. Si el dominio crece, se puede separar en proyectos `Domain`, `Application` e `Infrastructure`.

## Estados de ficha

- `Draft`: ficha editable.
- `Completed`: validada y lista para PDF.
- `PdfGenerated`: tiene al menos un PDF generado.
- `Sent`: enviada por email o compartida.
- `Cancelled`: anulada.

Una ficha con PDF generado no se edita; se recomienda crear nueva version.

## PDF

El MVP genera PDF real desde backend sin dependencias externas, con un generador simple basado en sintaxis PDF. Para diseno institucional avanzado se recomienda migrar `PdfGenerator` a QuestPDF o iText manteniendo el contrato de servicio.

## Comparticion segura

Email y WhatsApp pueden usar links temporales:

1. Se crea un token aleatorio.
2. Solo se guarda su hash.
3. El link expira segun `App:ShareTokenHours`.
4. El endpoint publico entrega el ultimo PDF de la ficha.

## Auditoria

Las acciones sensibles se registran en `audit_logs`:

- Login.
- Lectura de paciente/ficha.
- Creacion y edicion.
- Completar ficha.
- Generar y descargar PDF.
- Enviar email.
- Crear link WhatsApp.
