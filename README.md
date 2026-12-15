# HelpDesk — Internal Enterprise Helpdesk System

A complete, secure, production-ready internal helpdesk ticketing application built with **.NET 8 / ASP.NET Core MVC**, **PostgreSQL**, **Entity Framework Core 8**, **ASP.NET Core Identity**, and **Bootstrap 5**.

---

## 1. Technology Stack & Packages

- **Framework**: .NET 8.0 (ASP.NET Core MVC)
- **Database**: PostgreSQL 16 (local or cloud)
- **ORM**: Entity Framework Core 8.0.13
- **Database Provider**: `Npgsql.EntityFrameworkCore.PostgreSQL` 8.0.11
- **EF Core Tools & Design**: `Microsoft.EntityFrameworkCore.Design` 8.0.13, `Microsoft.EntityFrameworkCore.Tools` 8.0.13
- **Authentication**: ASP.NET Core Identity (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` 8.0.13)
- **Email Service**: MailKit 4.10.0 (compatible with Brevo SMTP relay or local SMTP)
- **Frontend**: Bootstrap 5.3.3, Bootstrap Icons 1.11.3, Chart.js 4.4.2, Fetch API / Vanilla JavaScript

---

## 2. Architecture & Directory Structure

```text
HelpDesk/
├── BackgroundServices/
│   └── TicketAutoCloseWorker.cs       # 10-min worker (48h reminder, 72h auto-close)
├── Controllers/
│   ├── AccountController.cs          # Login, Logout, Profile, ChangePassword, AccessDenied
│   ├── AdminController.cs            # Dashboard, UnassignedQueue, AllTickets, Management, AuditTrail
│   ├── AttachmentsController.cs      # Secure IDOR-protected download endpoint
│   ├── CommentsController.cs         # WhatsApp-style chat API (fetch/post/unread clear)
│   ├── HomeController.cs             # Role-based root landing dispatcher
│   ├── TicketsController.cs          # EndUser ticket workspace (create, list, confirm/reject)
│   └── WorkstationController.cs      # Technician ticket workstation & resolution submission
├── Data/
│   ├── ApplicationDbContext.cs       # PostgreSQL native enums, xmin concurrency, sequence
│   ├── DbSeeder.cs                   # Idempotent database seeder (roles, accounts, categories)
│   └── Migrations/                   # EF Core Code-First migrations & SQL scripts
├── Models/
│   ├── ApplicationUser.cs            # Extended IdentityUser (FullName, IsActive, CreatedAt)
│   ├── Attachment.cs                 # File attachments metadata
│   ├── Category.cs                   # Helpdesk categories (case-insensitive uniqueness)
│   ├── Comment.cs                    # Public & internal discussion records
│   ├── Enums/
│   │   ├── TicketPriority.cs         # Low, Medium, High, Urgent
│   │   └── TicketStatus.cs           # Open, InProgress, PendingResolution, Closed
│   ├── Ticket.cs                     # Central ticket entity with xmin concurrency token
│   └── TicketLog.cs                  # Append-only immutable audit trail
├── Security/
│   ├── AppClaimsPrincipalFactory.cs  # Adds FullName and IsActive claims
│   └── AppSignInManager.cs           # Strict inactive-user sign-in prevention
├── Services/
│   ├── EmailService.cs               # MailKit SMTP service (graceful warning on missing SMTP)
│   ├── FileStorageService.cs         # Secure storage outside wwwroot with GUID filenames
│   ├── SmtpSettings.cs               # SMTP configuration model
│   ├── TicketService.cs              # Ticket lifecycle, sequence numbering, audit logging
│   └── Interfaces/
│       ├── IEmailService.cs
│       ├── IFileStorageService.cs
│       └── ITicketService.cs
├── Uploads/                          # Secure folder outside wwwroot for ticket attachments
├── ViewModels/                       # Strictly typed ViewModels for all views
├── Views/
│   ├── Account/                      # Login, Profile, ChangePassword, AccessDenied
│   ├── Admin/                        # Dashboard, UnassignedQueue, AllTickets, Management, AuditTrail
│   ├── Shared/                       # _Layout, _CommentsPartial, Error, _ValidationScriptsPartial
│   ├── Tickets/                      # Index, Create, Details
│   └── Workstation/                  # Index, Details
└── wwwroot/
    └── css/site.css                  # Custom enterprise design system & WhatsApp bubble styles
```

---

## 3. Database Setup & PostgreSQL Configuration

### Step A: Verify / Create PostgreSQL Database
Ensure your local PostgreSQL server is running (default port `5432`). If the `HelpDesk` database does not exist yet, create it using `psql` or `createdb`:

```bash
# Using createdb command
createdb -U postgres -h localhost -p 5432 HelpDesk

# OR using psql
psql -U postgres -h localhost -p 5432 -c "CREATE DATABASE \"HelpDesk\";"
```

### Step B: Configure Connection String
Configure your PostgreSQL password either using **.NET User Secrets** (recommended) or in `appsettings.Development.json`.

#### Option 1: .NET User Secrets (Recommended)
```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=HelpDesk;Username=postgres;Password=YOUR_ACTUAL_POSTGRES_PASSWORD"
```

#### Option 2: appsettings.Development.json
Update the `DefaultConnection` string in `appsettings.Development.json`:
```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=HelpDesk;Username=postgres;Password=YOUR_ACTUAL_POSTGRES_PASSWORD"
}
```

### Step C: Apply Database Migrations
Run the EF Core CLI migration update command:
```bash
dotnet ef database update
```
*(Alternatively, an idempotent SQL script is available at `Data/Migrations/InitialCreate_Script.sql` which can be executed directly inside `psql -d HelpDesk -f Data/Migrations/InitialCreate_Script.sql`)*

---

## 4. Initial Seeding & Development Demo Accounts

When the application starts and can connect to PostgreSQL, `DbSeeder.cs` runs automatically and idempotently.

### Default Seeded Accounts:

| Role | Email | Default Password | Permissions |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@helpdesk.local` | `Admin@HelpDesk2026!` | All tickets, unassigned queue, assign/reassign, audit trail, user & category management, internal notes |
| **Technician** | `tech@helpdesk.local` | `Tech@HelpDesk2026!` | Workstation, assigned tickets only, submit resolutions, internal notes & public comments |
| **EndUser** | `user@helpdesk.local` | `User@HelpDesk2026!` | Submit tickets, view own tickets, public comments, confirm & close, reject & reopen |
| **System** | `system@helpdesk.local` | *Locked / Disabled* | Automated background worker audit records (sign in strictly disabled) |

> **Security Note**: To customize seed credentials, set configuration values via user secrets:
> ```bash
> dotnet user-secrets set "SeedData:AdminEmail" "youradmin@company.com"
> dotnet user-secrets set "SeedData:AdminPassword" "YourStrongPassword123!"
> ```

---

## 5. Configuring SMTP Email (Brevo / Relay)

The application supports sending transactional emails via SMTP. To configure Brevo (formerly Sendinblue) or any SMTP server, update `SmtpSettings` in user secrets:

```bash
dotnet user-secrets set "SmtpSettings:Host" "smtp-relay.brevo.com"
dotnet user-secrets set "SmtpSettings:Port" "587"
dotnet user-secrets set "SmtpSettings:SenderEmail" "support@yourdomain.com"
dotnet user-secrets set "SmtpSettings:SenderName" "HelpDesk Enterprise"
dotnet user-secrets set "SmtpSettings:Username" "your-brevo-login@domain.com"
dotnet user-secrets set "SmtpSettings:Password" "your-brevo-smtp-master-key"
dotnet user-secrets set "SmtpSettings:AppBaseUrl" "https://localhost:7001"
```

> **Offline/Local Development**: If SMTP settings are omitted or blank, the system automatically logs a graceful warning in the console and continues running without crashing.

---

## 6. How to Run the Application

```bash
# Build the application
dotnet build

# Run the development server
dotnet run
```

Then navigate in your browser to:
- `https://localhost:7001` or `http://localhost:5000`

On the login page, you can either enter credentials or click the **Demo Quick Fill** buttons at the bottom of the card (`Admin`, `Technician`, `EndUser`) to quickly log in.

---

## 7. Key Features Implemented

1. **Strict Role-Based Routing**:
   - `/` automatically inspects authentication and role, redirecting Admin to Dashboard, Tech to Workstation, and EndUser to My Tickets.
2. **PostgreSQL Native Enums**:
   - Native `ticket_status` (`open`, `in_progress`, `pending_resolution`, `closed`) and `ticket_priority` (`low`, `medium`, `high`, `urgent`) types.
3. **Atomic Concurrency-Safe Ticket Numbering**:
   - PostgreSQL sequence `TicketNumberSequence` produces sequential `HD-0001`, `HD-0002` numbers atomically under concurrent loads.
4. **Append-Only Audit Trail**:
   - Every creation, assignment, reassignment, status transition, resolution, and automated closure is recorded in `TicketLog` with actor ID and UTC timestamp. Only Admins can view this audit trail.
5. **WhatsApp-Style Interactive Discussion**:
   - Real-time Fetch API asynchronous comments with role filtering.
   - Right-aligned bubbles for current user, left-aligned for others.
   - Internal notes with gold accent and lock icon, strictly hidden from EndUsers at the database query level.
   - `UserHasUnread` and `TechHasUnread` red-dot indicators automatically set and cleared.
6. **Secure Attachments (IDOR & Traversal Protected)**:
   - Stored outside `wwwroot` in `Uploads/` with GUID filenames.
   - Max 3 files per ticket, max 5 MB each.
   - Allowed: `.png`, `.jpg`, `.jpeg`, `.pdf`, `.txt`, `.docx`, `.xlsx`.
   - Download endpoint enforces ticket ownership and role authorization.
7. **Background Worker (Auto-Close & Reminders)**:
   - Runs every 10 minutes.
   - Sends 24-hour reminder email to EndUser at 48 hours.
   - Automatically closes ticket at 72 hours using the System user with audit logging.
   - Concurrency-safe handling using PostgreSQL `xmin`.
8. **Admin Operations Command**:
   - Chart.js donut, bar, and priority charts.
   - Mean Time to Resolve (MTTR) calculation.
   - Unassigned Queue sorted by priority descending, then oldest first.
   - Assignment modal showing live active workload for each technician.
   - User & Category management with safe deactivation rules (preventing admin self-deactivation or last-admin deactivation).
