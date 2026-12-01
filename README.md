# DemoMVC

ASP.NET Core MVC on .NET 10 with EF Core, SQLite, ASP.NET Core Identity,
Bootstrap, jQuery/AJAX, student and department management, permissions,
pagination/search, and Excel import.

## Requirements and restore

- .NET 10 SDK.
- SQLite database files are local application data; SQL Server is not used.

```powershell
dotnet restore
dotnet build .\DemoMVC.csproj -c Release
```

## Database and environments

- **Development:** uses the existing `App.db` under the application
  `ContentRootPath`, with SQLite `Mode=ReadWrite`. The application fails if the
  file is missing; startup never creates a database or applies migrations.
- **Testing:** uses `App_Test.db` under the content root. Unit tests primarily
  use isolated SQLite in-memory connections and do not require or write to
  `App_Test.db` or `App.db`.
- **E2E:** uses only `App_E2E_Test.db`. The E2E fixture provisions its test
  schema from the current EF model only when the file is absent, then provisions
  its test identities and permissions there. It does not read or require
  `App_Test.db`, and never overwrites an existing `App_E2E_Test.db`.
- **Production:** is not configured or ready for deployment. It requires an
  environment-provided `ConnectionStrings__DemoMvcDb` pointing to an existing
  absolute SQLite database path, plus an assigned HTTPS `Authentication__PublicOrigin`
  and non-local `ASPNETCORE_ALLOWEDHOSTS`. It will not fall back to a development,
  test, E2E, or backup database. No production domain is currently assigned.

Do not commit `App.db`, `App_Test.db`, `App_E2E_Test.db`, backups, or personal
database files. Normal application startup does not run migrations. Any future
schema change must be reviewed and approved separately before a migration is
applied to a database.

## Configure and run Development

`AllowedHosts` is restricted to `localhost` and `127.0.0.1`. The HTTPS launch
profile uses `https://localhost:7056`; `Authentication:PublicOrigin` is set to
that fixed local origin in Development and is never inferred from an incoming
request.

Admin bootstrap is **disabled by default**. Configure the bootstrap identity and
password in User Secrets (or environment variables); do not put credentials in
appsettings or source control:

```powershell
dotnet user-secrets set "IdentitySeed:AdminUserName" "<admin-user-name>"
dotnet user-secrets set "IdentitySeed:AdminEmail" "<admin-email>"
dotnet user-secrets set "IdentitySeed:AdminPassword" "<private-strong-password>"
```

Only when intentionally bootstrapping on a local Development database, opt in:

```powershell
dotnet user-secrets set "IdentitySeed:Enabled" "true"
```

Disable it again with:

```powershell
dotnet user-secrets set "IdentitySeed:Enabled" "false"
```

The Seeder runs only when the environment is Development and
`IdentitySeed:Enabled` is explicitly `true`. It is never run in Testing, E2E, or
Production. It creates the `Admin`, `Manager`, and `User` roles idempotently and
grants the default Manager permissions. It creates an Admin account only when
the configured username and email are unused. An existing account is not
confirmed, promoted, or otherwise modified, and its password is never reset.
Conflicting username/email configuration fails with a clear error. Do not run
the application with seeding enabled against a database unless that operation
is intended and approved.

Run the app with its HTTPS Development profile:

```powershell
dotnet run --project .\DemoMVC.csproj --launch-profile https
```

## SMTP and authentication links

SMTP configuration belongs in User Secrets or environment variables. For
example, replace each placeholder locally with values from the chosen provider:

```powershell
dotnet user-secrets set "Email:SmtpServer" "<smtp-host>"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:SenderEmail" "<sender-address>"
dotnet user-secrets set "Email:UserName" "<smtp-user>"
dotnet user-secrets set "Email:Password" "<private-smtp-password>"
dotnet user-secrets set "Email:EnableSsl" "true"
```

For local HTTPS, the configured link origin is `https://localhost:7056`. If the
launch profile changes, update `Authentication:PublicOrigin` explicitly. Email
delivery is not used by the unit tests; E2E uses a local email sink.

## Tests

Unit tests:

```powershell
dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj -c Release
```

The unit-test database fixture uses SQLite in-memory connections. Database
safety checks are read-only; tests must not start the main application or use
`App.db`.

Build and run Playwright E2E separately when explicitly intended. E2E tests write
only to `App_E2E_Test.db`:

```powershell
dotnet build .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj -c Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\DemoMVC.E2E.Tests\bin\Test\net10.0\playwright.ps1 install chromium
dotnet test .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj -c Test --no-build
```

## Application features

- Students are linked to departments by `DepartmentCode`; a department in use
  cannot be deleted. Student codes follow `YY + training-system code + major
  code + four-digit sequence`.
- Student and department lists support search and pagination; students can be
  filtered by department. CRUD forms use AJAX and modal validation.
- Users with `Students.Manage` can download the Excel template, preview an
  import, and confirm valid rows. Imports are limited to 5 MB and 5,000 rows.
- Admin has full access. Manager permissions are claim-based; ordinary users
  receive the `User` role and must confirm email before signing in.
- Identity requires at least eight characters with uppercase, lowercase,
  numeric, and non-alphanumeric characters; five consecutive failed sign-ins
  trigger a 15-minute lockout.
