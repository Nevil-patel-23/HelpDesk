# HelpDesk .NET 8 - Visual Studio startup notes

## Important
The project source is included. Build output (`bin/` and `obj/`) is intentionally excluded so Visual Studio rebuilds it on your machine.

## Run in Visual Studio
1. Extract this ZIP to a normal local folder, e.g. `C:\Projects\HelpDesk`. Avoid opening the compiled EXE inside `bin\Debug\net8.0`.
2. Open `Project\HelpDesk.csproj` in Visual Studio 2022 (with the ASP.NET and web development workload and .NET 8 SDK installed).
3. Start PostgreSQL and ensure it listens on localhost port 5432.
4. Open `Project\appsettings.Development.json`. Replace `YOUR_POSTGRES_PASSWORD` with the actual password for the local PostgreSQL `postgres` user. Make the same update in `appsettings.json` if you intend to run in Production. Do not commit real passwords to source control.
5. Ensure the `HelpDesk` database can be created by the `postgres` user, or create it first in pgAdmin.
6. In Visual Studio, choose the `https` or `http` launch profile and press F5 / Ctrl+F5. The launch profile sets `ASPNETCORE_ENVIRONMENT=Development` and runs from the project directory.

## If migrations do not apply automatically
Open Visual Studio > Tools > NuGet Package Manager > Package Manager Console, set Default project to `HelpDesk`, then run:

    Update-Database

Alternatively, in a terminal opened in the folder containing `HelpDesk.csproj`, run:

    dotnet restore
    dotnet ef database update
    dotnet run

If `dotnet ef` is not installed, install it with `dotnet tool install --global dotnet-ef --version 8.*` (or update the existing tool).

## Default seeded accounts
If database migration and seeding succeed, the current configuration seeds these accounts (change these passwords before any real deployment):
- Admin: `admin@helpdesk.local` / `Admin@HelpDesk2026!`
- Technician: `tech@helpdesk.local` / `Tech@HelpDesk2026!`
- End user: `user@helpdesk.local` / `User@HelpDesk2026!`

## Other notes
- SMTP settings are blank in the supplied configuration. Email sending will not work until valid SMTP credentials and a verified sender are configured.
- Do not launch `bin\Debug\net8.0\HelpDesk.exe` directly; run the `.csproj` / launch profile instead.
