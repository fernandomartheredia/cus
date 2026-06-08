# Sistema CUS

Monorepo para carga, gestion, generacion PDF y distribucion digital de fichas CUS en Argentina.

## Estructura

- `backend/Cus.Api`: API ASP.NET Core .NET 10 con JWT, MySQL, PDF, email, WhatsApp manual y auditoria.
- `frontend`: aplicacion Next.js con pantallas para login, pacientes y fichas CUS.
- `database`: scripts MySQL.
- `storage/pdfs`: PDFs generados por backend en desarrollo local.

## Requisitos

- .NET SDK 10.
- MySQL 8.
- Node.js y npm para el frontend.
- Opcional: Docker para levantar MySQL con `docker-compose.yml`.

En esta maquina se verifico .NET 10, pero no estan instalados Node.js, Docker ni cliente MySQL.

## Base de datos

Con Docker:

```powershell
docker compose up -d
```

Sin Docker, crear una base MySQL y ejecutar:

```powershell
mysql -u root -p < database/schema.sql
```

La API usa por defecto:

```text
Server=localhost;Port=3306;Database=cus_db;User ID=cus_user;Password=cus_password;
```

## Backend

```powershell
dotnet restore Cus.sln
dotnet run --project backend/Cus.Api --urls http://localhost:5087
```

Endpoints utiles:

- `GET http://localhost:5087/health`
- Swagger en desarrollo: `http://localhost:5087/swagger`

Antes de usar el sistema, crear el primer medico administrador desde la pantalla de login o por API:

```http
POST /api/auth/bootstrap
```

El bootstrap solo funciona mientras no existan usuarios.

## Frontend

```powershell
cd frontend
copy .env.example .env.local
npm install
npm run dev
```

URL esperada:

```text
http://localhost:3000
```

Si instalaste Node con NVM para Windows y `node`/`npm` no aparecen hasta abrir una terminal nueva, activar la version:

```powershell
$env:NVM_HOME="C:\Users\ferna\AppData\Local\nvm"
$env:NVM_SYMLINK="C:\nvm4w\nodejs"
& "$env:NVM_HOME\nvm.exe" use 22.11.0
$env:PATH="$env:NVM_SYMLINK;$env:PATH"
node --version
npm --version
```

## Flujo MVP

1. Crear primer medico administrador.
2. Iniciar sesion.
3. Crear paciente.
4. Crear ficha CUS.
5. Completar ficha.
6. Generar PDF.
7. Descargar, enviar por email o generar link WhatsApp.

## Email

Configurar SMTP en `backend/Cus.Api/appsettings.Local.json` o variables de entorno:

```text
Smtp__Host
Smtp__Port
Smtp__EnableSsl
Smtp__UserName
Smtp__Password
Smtp__FromEmail
Smtp__FromName
```

Si SMTP no esta configurado, el endpoint de email registra el intento fallido y devuelve error controlado.

## WhatsApp

El MVP usa links `wa.me` con un enlace temporal seguro al PDF:

```text
POST /api/cus-forms/{id}/share-whatsapp
```

Para envio automatico por WhatsApp Business Cloud API queda preparado el limite funcional: reemplazar `WhatsappShareService` por un cliente del proveedor y mantener `delivery_events`.

## Seguridad

- JWT con access token corto y refresh token rotativo.
- Password hashing PBKDF2-SHA256.
- Auditoria de login, lectura, creacion, edicion, PDF, email y WhatsApp.
- PDFs en storage local con hash SHA-256 en MySQL.
- Links publicos temporales con token hasheado.
- CORS restringido al frontend local.

Para produccion:

- Cambiar `Jwt:SigningKey`.
- Usar HTTPS obligatorio.
- Usar storage privado cifrado.
- Guardar secretos en vault o variables seguras.
- Revisar firma digital y marco legal aplicable con asesoria sanitaria/legal.
