# HelpDesk — Internal Enterprise Ticketing System (GitHub Project Guide)

An internal enterprise IT helpdesk ticketing application built with **ASP.NET Core 8 MVC**, **PostgreSQL**, **Entity Framework Core 8**, **ASP.NET Core Identity**, and **Brevo REST API** email notifications.

For deep architectural details, database schemas, and request lifecycles, see [HELPDESK-ARCHITECTURE-GUIDE.md](HELPDESK-ARCHITECTURE-GUIDE.md). For Visual Studio-specific startup steps, see [RUN-IN-VISUAL-STUDIO.md](RUN-IN-VISUAL-STUDIO.md).

---

## 1. Project Overview & Main Features

HelpDesk streamlines internal IT support across three distinct roles (**Admin**, **Technician**, and **EndUser**) with strict role-based routing and access control:

- **Role-Based Workspaces:** `/` automatically routes users to the Admin Dashboard, Technician Workstation, or EndUser My Tickets view.
- **Ticket Lifecycle & Atomic Numbering:** Sequential `HD-0001`-style ticket numbers generated via PostgreSQL `TicketNumberSequence`, with native `ticket_status` and `ticket_priority` enums and `xmin` optimistic concurrency.
- **Urgent Escalation & Auto-Close Worker:** Immediate email alerts for Urgent tickets, plus an in-process `TicketAutoCloseWorker` (`BackgroundService`) that sends a closure reminder and automatically closes unresolved `PendingResolution` tickets.
- **Interactive Discussion:** Asynchronous Fetch API comment thread with public replies, Technician/Admin-only internal notes, and unread indicators (`UserHasUnread` / `TechHasUnread`).
- **Secure File Attachments:** IDOR-protected downloads stored outside `wwwroot/` in `Uploads/` with GUID filenames (up to 3 files per ticket, 5 MB max each; `.png`, `.jpg`, `.jpeg`, `.pdf`, `.txt`, `.docx`, `.xlsx`).
- **Immutable Audit Trail & Admin Analytics:** Append-only `TicketLog` history, Chart.js operational dashboards, Mean Time to Resolve (MTTR), and workload-aware technician assignment.

---

## 2. Technology Stack & Versions

| Layer | Technology |
|---|---|
| **Framework** | .NET 8.0 (`net8.0`), ASP.NET Core MVC |
| **Database** | PostgreSQL (native enums, `xmin` concurrency, sequences) |
| **ORM / Provider** | Entity Framework Core `8.0.13`, `Npgsql.EntityFrameworkCore.PostgreSQL` `8.0.11` |
| **Authentication** | ASP.NET Core Identity (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` `8.0.13`) |
| **Email Delivery** | Brevo (Sendinblue) Transactional REST API (`https://api.brevo.com/v3/smtp/email` via `HttpClient`) |
| **Frontend** | Razor Views, Bootstrap 5.3.3, Bootstrap Icons 1.11.3, Chart.js 4.4.2, Vanilla JS / Fetch API |

*(Note: `MailKit` `4.10.0` and `SmtpSettings.cs` remain in the project from an earlier iteration; active email delivery uses `BrevoSettings` and `HttpClient`.)*

---

## 3. Architecture Overview & Folder Structure

The application follows a layered MVC architecture: **Controllers** handle HTTP/auth and delegate business logic to **Services**, which persist state via **Entity Framework Core** (`ApplicationDbContext`) to **PostgreSQL**, while `TicketAutoCloseWorker` runs in the background. See [HELPDESK-ARCHITECTURE-GUIDE.md](HELPDESK-ARCHITECTURE-GUIDE.md) for sequence diagrams and full data-flow traces.

```text
HelpDesk/
├── BackgroundServices/     # TicketAutoCloseWorker.cs (reminder & auto-close loop)
├── Controllers/            # Account, Admin, Attachments, Comments, Home, TicketLinks, Tickets, Workstation
├── Data/                   # ApplicationDbContext, DbSeeder, EF Core Migrations & SQL scripts
├── Models/                 # Entities (Ticket, Comment, Attachment, TicketLog, Category, ApplicationUser) & Enums
├── Properties/             # launchSettings.json (http/https local profiles)
├── Security/               # AppClaimsPrincipalFactory, AppSignInManager
├── Services/               # TicketService, EmailService (Brevo REST), FileStorageService, BrevoSettings
├── ViewModels/             # Strongly typed MVC ViewModels
├── Views/                  # Razor views per controller + Shared partials
├── wwwroot/                # Static assets (css, js, lib)
├── Program.cs              # DI registration, middleware pipeline, auto-migration & seeding
└── appsettings.example.json# Safe configuration template (copy to appsettings.json)
```

*(The runtime `Uploads/` folder is excluded from version control and created/used locally for ticket attachments.)*

---

## 4. Prerequisites & Required Installations

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [PostgreSQL](https://www.postgresql.org/download/) (16+ recommended, running on `localhost:5432`)
- **EF Core CLI tool** (optional, if running migrations manually):
  ```bash
  dotnet tool install --global dotnet-ef --version 8.*
  ```
- **IDE (optional):** Visual Studio 2022 (ASP.NET and web development workload) or VS Code
- **Brevo Account (optional):** Required only if you want live transactional emails delivered.

---

## 5. Database Setup

1. Ensure PostgreSQL is running on port `5432` and create the `HelpDesk` database:
   ```bash
   createdb -U postgres -h localhost -p 5432 HelpDesk
   ```
   *(Or in `psql`: `CREATE DATABASE "HelpDesk";`)*
2. Configure your connection string (see Section 7).
3. On startup, `Program.cs` automatically runs `Database.MigrateAsync()` and `DbSeeder.SeedAsync()` if PostgreSQL is reachable. To apply migrations manually beforehand:
   ```bash
   dotnet ef database update
   ```

---

## 6. Brevo Email Integration Overview

`EmailService` ([Services/EmailService.cs](Services/EmailService.cs)) sends HTML emails via `POST https://api.brevo.com/v3/smtp/email` authenticated with the `api-key` header from `BrevoSettings`:

- **Urgent Ticket Created:** Alerts all active `Admin` users.
- **Urgent Ticket Assigned / Reassigned:** Alerts the assigned `Technician`.
- **Resolution Submitted:** Sends resolution steps and auto-close deadline (formatted in IST) to the `EndUser`.
- **Auto-Close Reminder:** Sent by `TicketAutoCloseWorker` before automatic closure.

If `BrevoSettings:ApiKey` or `BrevoSettings:SenderEmail` is blank, `EmailService` logs a warning and returns `false` without crashing the application.

---

## 7. Configuration Instructions

Real configuration files (`appsettings.json`, `appsettings.Development.json`) are excluded from Git. Before running locally:

1. Copy the template file:
   ```bash
   cp appsettings.example.json appsettings.json
   ```
   *(On Windows PowerShell: `Copy-Item appsettings.example.json appsettings.json`)*
2. Fill in your local PostgreSQL password, optional Brevo API key / verified sender email, and `AppBaseUrl` (`http://localhost:5145` or `https://localhost:7076`), **or** store secrets safely using .NET User Secrets:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=HelpDesk;Username=postgres;Password=YOUR_POSTGRES_PASSWORD"
   dotnet user-secrets set "BrevoSettings:ApiKey" "YOUR_BREVO_API_KEY"
   dotnet user-secrets set "BrevoSettings:SenderEmail" "verified-sender@yourdomain.com"
   dotnet user-secrets set "BrevoSettings:AppBaseUrl" "http://localhost:5145"
   ```

---

## 8. Running & Accessing the Application

### CLI
```bash
dotnet restore
dotnet build
dotnet run
```

### Visual Studio
Open `HelpDesk.sln` / `HelpDesk.slnx` or `HelpDesk.csproj` and press **F5** / **Ctrl+F5**. See [RUN-IN-VISUAL-STUDIO.md](RUN-IN-VISUAL-STUDIO.md) for full Visual Studio notes.

### Accessing the App
Open your browser to the URL shown in `Properties/launchSettings.json`:
- **HTTP:** `http://localhost:5145`
- **HTTPS:** `https://localhost:7076`

Default seeded accounts (configured via `SeedData` in `appsettings.json` / `DbSeeder.cs`, and available via **Demo Quick Fill** on the login page):
- **Admin:** `admin@helpdesk.local` / `Admin@HelpDesk2026!`
- **Technician:** `tech@helpdesk.local` / `Tech@HelpDesk2026!`
- **EndUser:** `user@helpdesk.local` / `User@HelpDesk2026!`

---

## 9. Troubleshooting

- **Database connection warning on startup:** Verify PostgreSQL is running on port `5432`, the `HelpDesk` database exists, and `ConnectionStrings:DefaultConnection` has the correct password.
- **Emails not sending:** Ensure `BrevoSettings:ApiKey` is valid and `BrevoSettings:SenderEmail` is a verified sender in your Brevo account. Check console logs for `Brevo API failed` warnings.
- **Wrong links in emails:** Update `BrevoSettings:AppBaseUrl` to match your active launch URL (`http://localhost:5145` or `https://localhost:7076`).
- **Migrations not applying:** Run `dotnet ef database update` or execute `Data/Migrations/InitialCreate_Script.sql` directly in `psql`.
