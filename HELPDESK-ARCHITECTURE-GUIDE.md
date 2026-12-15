# HelpDesk Project — Complete Architecture & Implementation Guide

> **Project Name:** HelpDesk Enterprise Support Portal  
> **Target Framework:** .NET 8.0 (C# 12) / ASP.NET Core MVC  
> **Database:** PostgreSQL (via Entity Framework Core 8 with Npgsql provider)  
> **Authentication & Security:** ASP.NET Core Identity & Cookie Authentication  
> **Email Provider:** Brevo (Sendinblue) Transactional REST API  
> **Generated:** October 2026  

---

## Table of Contents

1. [PART 1: Understand the Project Structure](#part-1-understand-the-project-structure)
   - [Technology Stack](#1-technology-stack)
   - [Directory Breakdown](#2-directory-breakdown)
   - [Important Files & Classes](#3-important-files-and-classes)
   - [Responsibility Separation Map](#4-responsibility-separation-map)
   - [Application Startup in Program.cs](#5-application-startup-in-programcs)
   - [Request Travel Sequence](#6-request-travel-sequence)
2. [PART 2: Understand the Three Roles](#part-2-understand-the-three-roles)
   - [Role Definitions & Storage](#1-role-definitions-and-storage)
   - [Login Flow & Identity Establishment](#2-login-flow-and-identity-establishment)
   - [Authentication vs. Authorization](#3-authentication-vs-authorization)
   - [Access Restrictions & IDOR Protection](#4-access-restrictions-and-idor-protection)
   - [Navigation Menu Customization](#5-navigation-menu-customization)
   - [Role vs. Functionality Matrix](#6-role-vs-functionality-matrix)
3. [PART 3: Trace the Complete Ticket Lifecycle](#part-3-trace-the-complete-ticket-lifecycle)
   - [A. End User Raises a Ticket](#a-end-user-raises-a-ticket)
   - [B. Admin Assigns a Ticket to a Technician](#b-admin-assigns-a-ticket-to-a-technician)
   - [C. Technician & End User Communication (Comments)](#c-technician--end-user-communication-through-comments)
   - [D. Private Notes for Admins and Technicians](#d-private-notes-for-admins-and-technicians-security-inspection)
   - [E. Notifications for New Ticket Messages](#e-notifications-for-new-ticket-messages)
   - [F. Email Notifications (Brevo REST API)](#f-email-notifications)
   - [G. Resolution & Automatic Ticket Closure](#g-resolution-and-automatic-ticket-closure)
4. [PART 4: Follow the Data into the Database](#part-4-follow-the-data-into-the-database)
   - [Entity Overview & Relationships](#1-database-entity-overview--relationships)
   - [Database Concepts in This Project](#2-core-database-concepts-in-this-project)
   - [Step-by-Step Ticket Creation Database Sequence](#3-step-by-step-database-sequence-creating-a-ticket-with-attachments)
5. [PART 5: Complete User Journey Walkthrough](#part-5-complete-user-journey-walkthrough)
6. [PART 6: File-by-File Learning Map](#part-6-file-by-file-learning-map)
   - [Practical File Guide Table](#practical-file-guide-table)
   - [Recommended Reading Order](#recommended-code-reading-order)
7. [PART 7: Teach Me How to Read the Code](#part-7-teach-me-how-to-read-the-code)
   - [Detailed Call-Chain Dissection: Ticket Creation](#detailed-call-chain-dissection-ticket-creation)
8. [PART 8: Final Summary](#part-8-final-summary)
   - [Application Architecture Diagram](#1-application-architecture-diagram)
   - [Role Permissions Table](#2-role-permissions-summary-table)
   - [Ticket Lifecycle State Machine](#3-ticket-lifecycle-state-machine)
   - [Top Files to Read First](#4-top-files-to-understand-first)
   - [Implementation Status List](#5-feature-implementation-status-list)
   - [Security Concerns & Implementation Gaps](#6-security-concerns--implementation-gaps-discovered)
   - [10 Practical Grounded Questions & Answers](#7-ten-practical-questions-you-can-now-answer)

---

# PART 1: Understand the Project Structure

## 1. Technology Stack

By inspecting the source code ([HelpDesk.csproj](file:///c:/Users/patel/Desktop/HelpDesk/HelpDesk.csproj), [Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs), and [ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs)), this project utilizes:

- **Runtime & Web Framework:** **.NET 8.0 (C# 12)** with **ASP.NET Core MVC (Model-View-Controller)**.
- **Database & ORM:** **PostgreSQL** accessed through **Entity Framework Core 8.0.13** (`Npgsql.EntityFrameworkCore.PostgreSQL 8.0.11`). It features:
  - PostgreSQL-native custom ENUM types: `ticket_status` (`open`, `in_progress`, `pending_resolution`, `closed`) and `ticket_priority` (`low`, `medium`, `high`, `urgent`).
  - PostgreSQL-native sequence: `TicketNumberSequence` for atomic ticket numbering (`HD-0001`, `HD-0002`).
  - PostgreSQL-native `xmin` system column for optimistic concurrency control on tickets.
- **Identity & Security:** **ASP.NET Core Identity 8.0.13** (`Microsoft.AspNetCore.Identity.EntityFrameworkCore`) backed by encrypted cookie authentication, anti-forgery CSRF tokens, and account lockout policies.
- **Email Delivery:** Configured to use the **Brevo (formerly Sendinblue) v3 REST API** (`https://api.brevo.com/v3/smtp/email`) via an injected `HttpClient`. *(Note: While `MailKit` is referenced in the `.csproj` and an unused `SmtpSettings.cs` exists, the active implementation in [EmailService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs#L270-L347) uses Brevo's HTTP API directly).*
- **Background Tasks:** An in-process hosted worker service inheriting from **`Microsoft.Extensions.Hosting.BackgroundService`** ([TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs)).
- **Frontend & Styling:** **ASP.NET Core Razor Views (`.cshtml`)**, **Bootstrap 5.3.3**, **Bootstrap Icons 1.11.3**, **Chart.js 4.4.2** (for analytics charts), and a custom CSS design system in [site.css](file:///c:/Users/patel/Desktop/HelpDesk/wwwroot/css/site.css). Dynamic client interactions (comment loading and polling) use vanilla JavaScript with the browser `fetch` API.

---

## 2. Directory Breakdown

| Folder | Purpose in THIS Project |
| :--- | :--- |
| **[Controllers/](file:///c:/Users/patel/Desktop/HelpDesk/Controllers)** | The backend entry points that receive incoming HTTP requests from the browser, authorize the user, invoke service logic or query the database, and return either a Razor HTML View or JSON data. |
| **[Models/](file:///c:/Users/patel/Desktop/HelpDesk/Models)** | The database entity classes (mapped to PostgreSQL tables by Entity Framework Core) and domain Enums (e.g., [Ticket.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Ticket.cs), [Comment.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Comment.cs), [Attachment.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Attachment.cs), [TicketStatus.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Enums/TicketStatus.cs)). |
| **[ViewModels/](file:///c:/Users/patel/Desktop/HelpDesk/ViewModels)** | Data transfer classes tailored specifically for Views and forms. They contain UI validation attributes (e.g. `[Required]`, `[MaxLength]`), dropdown option lists, and aggregated data for dashboards without exposing raw database entities. |
| **[Views/](file:///c:/Users/patel/Desktop/HelpDesk/Views)** | Razor templates (`.cshtml`) combining HTML and C# to generate the frontend user interface displayed in the browser. |
| **[Data/](file:///c:/Users/patel/Desktop/HelpDesk/Data)** | Database infrastructure, including [ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs) (EF Core context), [DbSeeder.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs) (initial roles, categories, and test user accounts), and the EF Core database migrations. |
| **[Services/](file:///c:/Users/patel/Desktop/HelpDesk/Services)** | Core business logic separated from controllers: ticket number generation, assignment, attachment validation/saving, and Brevo transactional email sending. |
| **[BackgroundServices/](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices)** | Long-running background worker ([TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs)) that runs periodically on a timer loop to send 24-hour reminder emails and auto-close overdue tickets. |
| **[Security/](file:///c:/Users/patel/Desktop/HelpDesk/Security)** | Custom Identity extensions: [AppSignInManager.cs](file:///c:/Users/patel/Desktop/HelpDesk/Security/AppSignInManager.cs) (enforcing active account status on login) and [AppClaimsPrincipalFactory.cs](file:///c:/Users/patel/Desktop/HelpDesk/Security/AppClaimsPrincipalFactory.cs) (adding custom claims like `FullName` and `IsActive` to the user's cookie). |
| **[Uploads/](file:///c:/Users/patel/Desktop/HelpDesk/Uploads)** | Physical file directory on the server disk where ticket attachments are stored. Crucially, this folder is located outside `wwwroot` to prevent unauthorized direct URL downloads. |
| **[wwwroot/](file:///c:/Users/patel/Desktop/HelpDesk/wwwroot)** | Public static web assets served directly by Kestrel: custom CSS, site-wide JavaScript, Bootstrap, jQuery, and validation libraries. |
| **[Properties/](file:///c:/Users/patel/Desktop/HelpDesk/Properties)** | Project launch profiles (`launchSettings.json`) configuring local ports, HTTPS profiles, and environment variables. |

---

## 3. Important Files and Classes

- **[Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs):** The application root. Configures services, dependency injection, database connection, ASP.NET Core Identity, cookie policies, request limits, HTTP middleware, routing, and runs startup database migration/seeding.
- **[ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs):** The Entity Framework Core database session. Bridges C# models and the PostgreSQL relational schema, configures foreign key cascade/restrict rules, registers native PostgreSQL enums, and enforces UTC timestamps.
- **[DbSeeder.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs):** Runs upon application startup if PostgreSQL is reachable. Seeds default roles (`Admin`, `Technician`, `EndUser`), default categories, the disabled `system@helpdesk.local` audit account, and sample user accounts.
- **[TicketService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs):** The central business logic engine. Generates sequential ticket numbers (`HD-0001`), creates tickets with attachments, executes technician assignment, records audit logs into `TicketLogs`, processes resolution submissions, and handles user confirmation or rejection of fixes.
- **[FileStorageService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/FileStorageService.cs):** Validates uploaded file extensions and sizes, saves files to disk using unique GUID-based filenames under the `Uploads/` directory, and securely retrieves file streams while preventing directory traversal attacks.
- **[EmailService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs):** Formats responsive HTML email notifications and sends them over HTTPS to the Brevo API.
- **[TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs):** A background hosted service checking every 10 seconds for tickets due for closure or 24-hour reminder emails.
- **[TicketLinksController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketLinksController.cs):** A role-based routing hub. Any link in an email points to `/TicketLinks/Details/{id}`, which inspects the logged-in user's role and redirects them to the appropriate screen (`Admin/TicketDetails`, `Workstation/Details`, or `Tickets/Details`) while enforcing access rights.
- **[CommentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs):** API endpoint handling AJAX comment retrieval and submission, unread status indicators, and internal note isolation.

---

## 4. Responsibility Separation Map

```
Frontend:
  ├── Razor Views (.cshtml) in Views/Tickets, Views/Admin, Views/Workstation, Views/Account
  ├── Partial Views: Views/Shared/_CommentsPartial.cshtml, _ValidationScriptsPartial.cshtml
  ├── Public Assets: wwwroot/css/site.css, wwwroot/js/site.js, Bootstrap & Icons

Backend Processing:
  ├── Controllers: AccountController, AdminController, TicketsController, WorkstationController,
  │                CommentsController, AttachmentsController, TicketLinksController
  ├── Service Layer: TicketService, FileStorageService, EmailService
  ├── ViewModels: Strong typing & UI validation in ViewModels/*.cs

Database Access:
  ├── EF Core: ApplicationDbContext.cs
  ├── PostgreSQL Provider: Npgsql with native enums & sequence
  ├── Migrations: Data/Migrations/*.cs and InitialCreate_Script.sql

Authentication & Authorization:
  ├── Identity: Microsoft.AspNetCore.Identity with ApplicationUser & IdentityRole
  ├── Custom Security: AppSignInManager.cs, AppClaimsPrincipalFactory.cs
  ├── Role Filters: [Authorize(Roles = "...")] on Controllers and Actions

File Storage:
  ├── Service: FileStorageService.cs (validates extensions & size)
  ├── Disk: Uploads/ (outside web root, GUID-named files)
  ├── Download Endpoint: AttachmentsController.Download (verifies ticket access)

Email Notifications:
  ├── Configuration: BrevoSettings.cs (bound from appsettings.json)
  ├── Delivery: EmailService.cs via HttpClient to Brevo REST API

Scheduled Background Tasks:
  ├── Hosted Service: BackgroundServices/TicketAutoCloseWorker.cs
```

---

## 5. Application Startup in `Program.cs`

When you launch the application, execution starts at line 12 of [Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L12):

```
[1. builder = WebApplication.CreateBuilder(args)]
   │
   ├── 2. Register MVC Controllers and Views: builder.Services.AddControllersWithViews()
   │
   ├── 3. Build NpgsqlDataSource with PostgreSQL native enums:
   │      - MapEnum<TicketStatus>("ticket_status")
   │      - MapEnum<TicketPriority>("ticket_priority")
   │      - Register ApplicationDbContext with options.UseNpgsql(dataSource)
   │
   ├── 4. Register ASP.NET Core Identity:
   │      - AddIdentity<ApplicationUser, IdentityRole>(options => { ... })
   │      - Password rules: digit, lowercase, uppercase, non-alphanumeric, min length 8
   │      - Lockout rules: 5 failed attempts = 15-minute lockout
   │      - Store in ApplicationDbContext
   │      - Register custom AppSignInManager and AppClaimsPrincipalFactory
   │
   ├── 5. Configure Authentication Cookie:
   │      - LoginPath = "/Account/Login", AccessDeniedPath = "/Account/AccessDenied"
   │      - HttpOnly = true, SameSite = Lax, ExpireTimeSpan = 8 hours, SlidingExpiration = true
   │
   ├── 6. Register Dependency Injection Services:
   │      - Configure<BrevoSettings>(...)
   │      - AddHttpClient<IEmailService, EmailService>()
   │      - AddScoped<IEmailService, EmailService>()
   │      - AddScoped<IFileStorageService, FileStorageService>()
   │      - AddScoped<ITicketService, TicketService>()
   │      - AddHostedService<TicketAutoCloseWorker>() (Background service)
   │
   ├── 7. Configure Request Limits:
   │      - MaxRequestBodySize = 20 MB (Kestrel)
   │      - MultipartBodyLengthLimit = 20 MB (FormOptions)
   │
[8. app = builder.Build()]
   │
   ├── 9. Configure HTTP Middleware Pipeline:
   │      - ExceptionHandler / DeveloperExceptionPage
   │      - StatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}")
   │      - UseHttpsRedirection()
   │      - UseStaticFiles() (Serves wwwroot)
   │      - UseRouting()
   │      - UseAuthentication()   <-- Identifies who the user is from the cookie
   │      - UseAuthorization()    <-- Checks if the user is allowed to access the route
   │      - MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}")
   │
   ├── 10. Startup Migration & Seeding Hook:
   │       - Creates an IServiceScope
   │       - Calls db.Database.CanConnectAsync()
   │       - If connected: calls db.Database.MigrateAsync() and DbSeeder.SeedAsync(...)
   │       - If database is unreachable: catches exception, logs warning, and continues without crashing
   │
[11. app.Run()] --> Begins listening for HTTP requests on configured ports
```

---

## 6. Request Travel Sequence

```mermaid
sequenceDiagram
    autonumber
    actor User as Browser / User
    participant Kestrel as Kestrel Web Server
    participant Middleware as Middleware Pipeline (Auth & Routing)
    participant Controller as Controller (e.g. TicketsController)
    participant Service as Service Layer (e.g. TicketService)
    participant Db as PostgreSQL Database
    participant Disk as Disk Storage (Uploads/)
    participant View as Razor View Engine

    User->>Kestrel: HTTP GET /Tickets/Index (with Cookie)
    Kestrel->>Middleware: Pass HttpContext
    Middleware->>Middleware: UseAuthentication() reads cookie -> sets User (ClaimsPrincipal)
    Middleware->>Middleware: UseAuthorization() checks [Authorize(Roles="EndUser")]
    alt User not logged in
        Middleware-->>User: HTTP 302 Redirect to /Account/Login
    else User is Technician (wrong role)
        Middleware-->>User: HTTP 302 Redirect to /Account/AccessDenied
    else User is Authorized EndUser
        Middleware->>Controller: Invoke TicketsController.Index()
        Controller->>Db: Query Tickets WHERE CreatedByUserId = currentUserId (via EF Core)
        Db-->>Controller: Return ticket entity records
        Controller->>Controller: Map entities to TicketListViewModel
        Controller->>View: return View(model)
        View-->>Controller: Rendered HTML
        Controller-->>User: HTTP 200 OK (HTML Page)
    end
```

---

# PART 2: Understand the Three Roles

The application defines three roles in [DbSeeder.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs#L9-L11):

```csharp
// file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs: lines 9-11
public const string RoleAdmin = "Admin";
public const string RoleTechnician = "Technician";
public const string RoleEndUser = "EndUser";
```

---

## 1. Role Definitions and Storage

Roles are stored in standard ASP.NET Core Identity relational tables:
- **`AspNetRoles`**: Contains role definitions (`Id`, `Name`, `NormalizedName`).
- **`AspNetUserRoles`**: A join table mapping `UserId` to `RoleId`.

During application startup, [DbSeeder.SeedAsync](file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs#L22-L38) queries `RoleManager<IdentityRole>` and creates any missing roles.

---

## 2. Login Flow and Identity Establishment

When a user submits the login form ([AccountController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs#L42-L99)):

```csharp
// file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs: lines 58-72
// Active account enforcement
if (!user.IsActive)
{
    ModelState.AddModelError(string.Empty, "This account is inactive. Please contact an administrator.");
    return View(model);
}

// Attempt sign-in with lockout on failure
var result = await _signInManager.PasswordSignInAsync(
    user.UserName!,
    model.Password,
    model.RememberMe,
    lockoutOnFailure: true);
```

1. **Active Check:** [AppSignInManager.CanSignInAsync](file:///c:/Users/patel/Desktop/HelpDesk/Security/AppSignInManager.cs#L22-L30) and `AccountController` both verify `user.IsActive == true`. Inactive accounts are blocked.
2. **Password Validation:** `PasswordSignInAsync` verifies the PBKDF2 password hash. If 5 failed attempts occur within 15 minutes, the account is locked out ([Program.cs: lines 41-44](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L41-L44)).
3. **Claims Generation:** [AppClaimsPrincipalFactory.GenerateClaimsAsync](file:///c:/Users/patel/Desktop/HelpDesk/Security/AppClaimsPrincipalFactory.cs#L18-L26) adds custom claims (`FullName`, `IsActive`) alongside standard Identity claims (`NameIdentifier`, `Email`, and `Role`).
4. **Cookie Issuance:** ASP.NET Core packages these claims into an encrypted HTTP-only cookie (`.AspNetCore.Identity.Application`).
5. **Post-Login Redirection:** Based on the user's role ([AccountController.cs: lines 173-187](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs#L173-L187)):
   - **Admin** $\rightarrow$ `/Admin/Dashboard`
   - **Technician** $\rightarrow$ `/Workstation/Index`
   - **EndUser** $\rightarrow$ `/Tickets/Index`

---

## 3. Authentication vs. Authorization

- **Authentication ("Who are you?"):** Verifying the user's credentials against `AspNetUsers`. If valid, an encrypted cookie is issued to identify the user on subsequent requests.
- **Authorization ("What are you allowed to do?"):** Inspecting the claims in `HttpContext.User` to verify the user belongs to the required role before granting access to a controller or action.

---

## 4. Access Restrictions and IDOR Protection

Access is enforced at the controller level using `[Authorize(Roles = ...)]`:
- [AdminController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L14): `[Authorize(Roles = DbSeeder.RoleAdmin)]`
- [WorkstationController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs#L13): `[Authorize(Roles = DbSeeder.RoleTechnician)]`
- [TicketsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L16): `[Authorize(Roles = DbSeeder.RoleEndUser)]`
- [CommentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L11): `[Authorize]` (accessible by all signed-in users, but individual actions enforce fine-grained ticket ownership).
- [AttachmentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AttachmentsController.cs#L11): `[Authorize]` (enforces ticket ownership before allowing file download).

### Handling Unauthorized Access

1. **Unauthenticated user (not logged in):** Redirected to `/Account/Login?ReturnUrl=%2FAdmin%2FDashboard` ([Program.cs: line 58](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L58)).
2. **User logged in with wrong role (e.g. EndUser enters `/Admin/Dashboard`):** Redirected to `/Account/AccessDenied` ([Program.cs: line 60](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L60)).
3. **Insecure Direct Object Reference (IDOR) Protection:** Even if an EndUser accesses a valid EndUser URL like `/Tickets/Details/42`, [TicketsController.cs line 232](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L232) verifies:
   ```csharp
   if (ticket.CreatedByUserId != currentUserId)
   {
       return Forbid(); // Returns HTTP 403 Forbidden
   }
   ```
   Similarly, a Technician attempting to inspect a ticket assigned to another technician in [WorkstationController.cs line 137](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs#L137) is blocked:
   ```csharp
   if (ticket.AssignedToUserId != currentUserId)
   {
       return Forbid();
   }
   ```

---

## 5. Navigation Menu Customization

In [Views/Shared/_Layout.cshtml: lines 40-84](file:///c:/Users/patel/Desktop/HelpDesk/Views/Shared/_Layout.cshtml#L40-L84), the top navigation bar renders dynamically based on `User.IsInRole()`:
- **Admin sees:** Dashboard (`Admin/Dashboard`), Unassigned Queue (`Admin/UnassignedQueue`), All Tickets (`Admin/AllTickets`), and Management (`Admin/Management`).
- **Technician sees:** My Workstation (`Workstation/Index`).
- **EndUser sees:** My Tickets (`Tickets/Index`) and New Ticket (`Tickets/Create`).

---

## 6. Role vs. Functionality Matrix

| Functionality | Admin | Technician | End User | Code Evidence & Notes |
| :--- | :---: | :---: | :---: | :--- |
| **Log in / Log out / Profile / Change Password** | ✅ Confirmed | ✅ Confirmed | ✅ Confirmed | [AccountController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs) |
| **Create New Ticket** | ❌ Blocked | ❌ Blocked | ✅ Confirmed | Restricted by `[Authorize(Roles = "EndUser")]` on [TicketsController](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L16). |
| **View Own Submitted Tickets** | ❌ (Via user page) | ❌ (Via user page) | ✅ Confirmed | [TicketsController.Index](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L37). |
| **View All Tickets System-Wide** | ✅ Confirmed | ❌ Blocked | ❌ Blocked | [AdminController.AllTickets](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L175). |
| **Assign / Reassign Technician** | ✅ Confirmed | ❌ Blocked | ❌ Blocked | [AdminController.Assign](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L342). |
| **View Assigned Tickets** | ❌ (Via workstation) | ✅ Confirmed | ❌ Blocked | [WorkstationController.Index](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs#L34). |
| **Submit Resolution Instructions** | ❌ Blocked | ✅ Confirmed | ❌ Blocked | [WorkstationController.SubmitResolution](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs#L182) & [TicketService.SubmitResolutionAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L303). |
| **Confirm or Reject Proposed Fix** | ❌ Blocked | ❌ Blocked | ✅ Confirmed | [TicketsController.ConfirmFix](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L277) / [RejectFix](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L297). |
| **Post Public Ticket Comments** | ✅ Confirmed | ✅ Confirmed | ✅ Confirmed | Allowed if user is ticket creator, assigned tech, or admin ([CommentsController.cs: line 144](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L144)). |
| **Post Private Internal Notes** | ✅ Confirmed | ✅ Confirmed | ❌ Blocked | Server forces `isInternal = false` if EndUser posts ([CommentsController.cs: line 163](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L163)). |
| **Read Private Internal Notes** | ✅ Confirmed | ✅ Confirmed | ❌ Blocked | SQL filter `Where(!c.IsInternalNote)` applies for EndUsers ([CommentsController.cs: line 89](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L89)). |
| **Download Ticket Attachments** | ✅ Any ticket | ✅ Assigned only | ✅ Own tickets only| [AttachmentsController.Download](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AttachmentsController.cs#L52-L64). |
| **User & Category Management** | ✅ Confirmed | ❌ Blocked | ❌ Blocked | [AdminController.Management](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L454). |
| **Inspect Ticket Audit Trail** | ✅ Confirmed | ❌ Blocked | ❌ Blocked | [AdminController.AuditTrail](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L368). |

---

# PART 3: Trace the Complete Ticket Lifecycle

## A. End User Raises a Ticket

### 1. Form Submission & Client-Side Validation
- **View:** [Views/Tickets/Create.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Tickets/Create.cshtml).
- **Model:** [CreateTicketViewModel](file:///c:/Users/patel/Desktop/HelpDesk/ViewModels/TicketViewModels.cs#L35-L60).
- **Form:** An HTML `<form>` using `method="post"` and `enctype="multipart/form-data"`, protected by `@Html.AntiForgeryToken()`.
- **Client-Side Validation:** JavaScript ([Create.cshtml: lines 342-378](file:///c:/Users/patel/Desktop/HelpDesk/Views/Tickets/Create.cshtml#L342-L378)) verifies:
  - Max 3 files.
  - Max 5 MB per file and non-empty (> 0 bytes).
  - Allowed extensions: `.png`, `.jpg`, `.jpeg`, `.pdf`, `.txt`, `.docx`, `.xlsx`.

### 2. Backend Controller Processing
The request hits `[HttpPost] TicketsController.Create` ([TicketsController.cs: lines 141-215](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L141-L215)):
1. **Server-Side Validation:** Re-validates attachment count, size, and extensions ([lines 152-175](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs#L152-L175)) and checks `ModelState.IsValid`.
2. **Category & Account Checks:** Handled in [TicketService.CreateTicketAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L55). Verifies the category and user are active.

### 3. Ticket Number Generation
[TicketService.GenerateTicketNumberAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L36-L53) executes:
```sql
SELECT nextval('"TicketNumberSequence"') AS "Value"
```
It formats the value as `HD-0001`. If the sequence fails, it counts existing tickets + 1 as fallback.

### 4. File Storage: Disk vs. Database
In [FileStorageService.SaveFileAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/FileStorageService.cs#L53-L89):
- **Disk:** Stored in physical `Uploads/` directory under a GUID filename (e.g., `e53836b630854b17bb3336ce1c7eea1c.txt`).
- **Database (`Attachments` table):** Stores metadata: `FilePath` (GUID filename), `OriginalFileName` (e.g. `error.txt`), `FileSizeBytes`, `ContentType`, and `TicketId`.

### 5. Database Records Created
1. **`Tickets`**: `Id`, `TicketNumber`, `Title`, `Description`, `Status = Open`, `Priority`, `CategoryId`, `CreatedByUserId`, `CreatedAt = UtcNow`, `TechHasUnread = true`.
2. **`TicketLogs`**: `Action = "TicketCreated"`, `NewValue = "HD-0001"`, `ChangedByUserId = currentUserId`.
3. **`Attachments`**: One row for each uploaded file, pointing to `TicketId`.

### 6. Urgent Email Alert
If `ticket.Priority == TicketPriority.Urgent`, [TicketService.cs: lines 141-180](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L141-L180) sends an alert to all active admins via [EmailService.SendUrgentTicketCreatedEmailAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs#L80).

### 7. User Response
Controller sets `TempData["SuccessMessage"]` and returns an **HTTP 302 Redirect** to `Tickets/Details/{id}`.

---

## B. Admin Assigns a Ticket to a Technician

### 1. Workload-Based Assignment
The Admin opens `/Admin/UnassignedQueue` or `/Admin/TicketDetails/{id}`:
- Queries active technicians: `_userManager.GetUsersInRoleAsync(DbSeeder.RoleTechnician)`.
- Workload count: A SQL `GROUP BY AssignedToUserId` counting open tickets. Technicians are sorted with the lowest workload first ([AdminController.cs: lines 156-169](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L156-L169)).

### 2. Assignment Submission
Admin submits POST request to `/Admin/Assign`:
- Controller: [AdminController.Assign](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L342-L364).
- Service: [TicketService.AssignTicketAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L185-L283).
- Validates ticket is not `Closed` and technician account is active.

### 3. Database Updates
- `ticket.AssignedToUserId = technicianId`.
- **Status Change:** If `Status == Open`, transitions automatically to **`InProgress`** ([TicketService.cs: line 218](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L218)).
- `ticket.TechHasUnread = true`.
- **`TicketLogs` Entries:** Records `Action = "Assigned"` (or `"Reassigned"`) with `OldValue` and `NewValue`. If status changed, records `Action = "StatusChanged"`.
- **Email:** Dispatched **only if ticket is Urgent** via [EmailService.SendUrgentTicketAssignedEmailAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs#L141).

---

## C. Technician & End User Communication Through Comments

### 1. Polling Architecture (No SignalR)
Real-time updates use **HTTP Fetch with 30-second client-side polling**:
```javascript
// Views/Shared/_CommentsPartial.cshtml: lines 184-185
loadComments();
setInterval(loadComments, 30000);
```

### 2. Submission & Authorization
User submits message $\rightarrow$ POST `/Comments/AddComment`:
- [CommentsController.AddComment](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L120-L208) checks:
  - Caller must be ticket creator, assigned technician, or an administrator.
  - If `ticket.Status == Closed`, returns HTTP 400 (`"This ticket is closed and cannot receive new comments"`).
- Saved to `Comments` table (`TicketId`, `UserId`, `Message`, `IsInternalNote`, `CreatedAt = UtcNow`).

### 3. Notification Flags
Public comments (`!isInternal`) update unread flags ([CommentsController.cs: lines 177-192](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L177-L192)):
- Admin commented $\rightarrow$ `UserHasUnread = true` AND `TechHasUnread = true`.
- Technician commented $\rightarrow$ `UserHasUnread = true`.
- EndUser commented $\rightarrow$ `TechHasUnread = true`.

---

## D. Private Notes for Admins and Technicians (Security Inspection)

### 1. Database Storage
Private notes use the **same `Comments` table** via a boolean flag:
```csharp
// file:///c:/Users/patel/Desktop/HelpDesk/Models/Comment.cs: line 19
public bool IsInternalNote { get; set; } = false;
```

### 2. Frontend Distinctions
- **Input Switch:** Switch `#chkInternalNote` ("Post as Internal Note") in [_CommentsPartial.cshtml line 25](file:///c:/Users/patel/Desktop/HelpDesk/Views/Shared/_CommentsPartial.cshtml#L25) is hidden by default (`d-none`) and only shown if `canPostInternalNotes: true` (Admin or Technician).
- **Styling:** Internal notes render with `.chat-bubble-internal` (yellow background, lock icon, and "Internal Note" badge).

### 3. Backend Authorization & Data Leakage Prevention
In [CommentsController.GetComments](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L82-L95):
```csharp
var commentsQuery = _context.Comments
    .Include(c => c.User)
    .Where(c => c.TicketId == ticketId);

if (isEndUser)
{
    commentsQuery = commentsQuery.Where(c => !c.IsInternalNote);
}
```
Because filtering happens in the **SQL query (`IQueryable.Where`)**, internal notes are **never transmitted over the network to an End User**, even if they inspect browser DevTools or call the API directly.

If an End User tampers with the request payload and sends `{ "isInternalNote": true }`, line 163 sanitizes it:
```csharp
var isInternal = dto.IsInternalNote && (isAdmin || isTechnician);
```
Since `isAdmin` and `isTechnician` are both `false`, `isInternal` evaluates to `false`.

### 4. Implementation Gap Identified (Admin vs. Technician Notes)
Both Admins and Technicians can see **all** internal notes on tickets assigned to that technician. There is no mechanism to create an "Admin-Only" note hidden from the Technician.

---

## E. Notifications for New Ticket Messages

### 1. Storage & Delivery
There is **no separate `Notifications` table**. Notifications are implemented as boolean flags directly on the `Tickets` table ([Ticket.cs: lines 45-47](file:///c:/Users/patel/Desktop/HelpDesk/Models/Ticket.cs#L45-L47)):
```csharp
public bool UserHasUnread { get; set; } = false;
public bool TechHasUnread { get; set; } = false;
```

### 2. Display & Clearing
- In ticket lists ([Tickets/Index.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Tickets/Index.cshtml#L169), [Workstation/Index.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Workstation/Index.cshtml#L94)), a red pulsing dot badge (`unread-indicator`) displays if `HasUnread == true`.
- When an End User opens `Tickets/Details` or calls `/Comments/GetComments`, `ticket.UserHasUnread = false` is saved to PostgreSQL ([CommentsController.cs: lines 59-62](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L59-L62)). Similarly, when a Technician or Admin opens the ticket, `ticket.TechHasUnread = false`.

---

## F. Email Notifications

| Event | Triggers Email? | Method & File | Recipient |
| :--- | :---: | :--- | :--- |
| **Urgent Ticket Created** | **YES** | [TicketService.CreateTicketAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L161) | All active Administrators |
| **Non-Urgent Ticket Created** | **NO** | N/A | None (Only sets `TechHasUnread = true`) |
| **Urgent Ticket Assigned** | **YES** | [TicketService.AssignTicketAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L262) | The assigned Technician |
| **Non-Urgent Ticket Assigned**| **NO** | N/A | None (Only sets `TechHasUnread = true`) |
| **Resolution Instructions Submitted**| **YES** | [TicketService.SubmitResolutionAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L354) | The End User requester |
| **24-Hour Closure Reminder** | **YES** | [TicketAutoCloseWorker.ProcessPendingTicketsAsync](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs#L141) | The End User requester |
| **New Public Comment Added** | **NO** | N/A (Feature not present) | None |
| **Ticket Closed** | **NO** | N/A (Feature not present) | None |

Emails are sent asynchronously via `HttpClient` calling Brevo's REST API endpoint `https://api.brevo.com/v3/smtp/email` ([EmailService.cs: line 310](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs#L310)). **`_context.SaveChangesAsync()` runs BEFORE the email call**, and email sending is wrapped in `try/catch`. If email sending fails, the error is logged, and the database transaction is not rolled back.

---

## G. Resolution and Automatic Ticket Closure

### 1. Technician Submits Resolution
In `/Workstation/Details/{id}`, technician submits resolution modal:
- Controller: [WorkstationController.SubmitResolution](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs#L182) $\rightarrow$ [TicketService.SubmitResolutionAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L285).
- State changes:
  - `ticket.Status = TicketStatus.PendingResolution`.
  - `ticket.ResolutionNotes = resolutionNotes.Trim()`.
  - `ticket.UserHasUnread = true`.
  - `ticket.ReminderSentAt = null`.
  - `ticket.AutoCloseAt = DateTime.UtcNow.AddMinutes(2); // Change AddHour(72)` *(Currently set to 2 minutes for testing)*.
- Audit logs: `"ResolutionSubmitted"` and `"StatusChanged"`.
- Email: [EmailService.SendResolutionSubmittedEmailAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs#L25) delivers step-by-step instructions to the End User.

### 2. End User Confirmation or Rejection
- **Confirm Fix:** Calls `TicketsController.ConfirmFix` $\rightarrow$ [TicketService.ConfirmFixAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L377):
  - Sets `Status = TicketStatus.Closed`, `ResolvedAt = UtcNow`, `AutoCloseAt = null`.
  - Logs `Action = "StatusChanged"`.
- **Reject Fix:** Calls `TicketsController.RejectFix` $\rightarrow$ [TicketService.RejectFixAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L414):
  - Requires user feedback explaining why the fix failed.
  - Adds feedback as a public comment: `"[Fix Rejected]: " + feedback`.
  - Reverts status: `Status = TicketStatus.InProgress`.
  - Clears timers: `AutoCloseAt = null`, `ReminderSentAt = null`.
  - Sets `TechHasUnread = true`.

### 3. Automatic Closure Worker (`TicketAutoCloseWorker`)
[TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs) runs continuously on a 10-second timer:
- **Overdue Closure:** Finds tickets where `Status == PendingResolution && AutoCloseAt <= nowUtc`. Sets `Status = Closed`, `ResolvedAt = UtcNow`, `AutoCloseAt = null`, and logs audit entry under `system@helpdesk.local`.
- **24-Hour Reminder:** Finds tickets where `Status == PendingResolution && AutoCloseAt <= nowUtc.AddMinutes(1) && ReminderSentAt == null` *(Test setting; `AddHours(24)` in production)*.
- **Duplicate Prevention:** Sets `ticket.ReminderSentAt = DateTime.UtcNow` in PostgreSQL immediately upon sending. Because `ReminderSentAt` is no longer null, duplicate reminders are never sent.
- **Server Restart Resilience:** All deadlines are stored in PostgreSQL. If the server restarts, the worker picks up any overdue tickets on its very first tick.

---

# PART 4: Follow the Data into the Database

## 1. Database Entity Overview & Relationships

```mermaid
erDiagram
    AspNetUsers ||--o{ Tickets : "CreatedByUser (1:N)"
    AspNetUsers ||--o{ Tickets : "AssignedToUser (0..1:N)"
    AspNetUsers ||--o{ Comments : "UserId (1:N)"
    AspNetUsers ||--o{ TicketLogs : "ChangedByUserId (1:N)"
    Categories ||--o{ Tickets : "CategoryId (1:N)"
    Tickets ||--o{ Comments : "TicketId (1:N, Cascade)"
    Tickets ||--o{ Attachments : "TicketId (1:N, Cascade)"
    Tickets ||--o{ TicketLogs : "TicketId (1:N, Cascade)"

    AspNetUsers {
        string Id PK
        string FullName
        string Email
        bool IsActive
        DateTime CreatedAt
    }

    Categories {
        int Id PK
        string Name UK
        bool IsActive
    }

    Tickets {
        int Id PK
        string TicketNumber UK
        string Title
        string Description
        ticket_status Status
        ticket_priority Priority
        int CategoryId FK
        string CreatedByUserId FK
        string AssignedToUserId FK
        string ResolutionNotes
        DateTime CreatedAt
        DateTime ResolvedAt
        DateTime AutoCloseAt
        DateTime ReminderSentAt
        bool UserHasUnread
        bool TechHasUnread
        uint xmin ConcurrencyToken
    }

    Comments {
        int Id PK
        int TicketId FK
        string UserId FK
        string Message
        bool IsInternalNote
        DateTime CreatedAt
    }

    Attachments {
        int Id PK
        int TicketId FK
        string FilePath
        string OriginalFileName
        bigint FileSizeBytes
        string ContentType
        DateTime UploadedAt
    }

    TicketLogs {
        int Id PK
        int TicketId FK
        string ChangedByUserId FK
        string Action
        string OldValue
        string NewValue
        DateTime Timestamp
    }
```

---

## 2. Core Database Concepts in This Project

- **Primary Key (PK):** Unique identifier for every row (`Tickets.Id` is an integer identity column; `AspNetUsers.Id` is a GUID string).
- **Foreign Key (FK):** References the PK of another table (`Comments.TicketId` references `Tickets.Id`).
- **Cascade Delete (`DeleteBehavior.Cascade`):** If a `Ticket` is deleted, EF Core and PostgreSQL automatically delete its `Comments`, `Attachments`, and `TicketLogs`.
- **Restrict Delete (`DeleteBehavior.Restrict`):** Configured on `Tickets.CreatedByUserId` and `Tickets.CategoryId` to prevent deleting users or categories that are referenced by existing tickets.
- **Optimistic Concurrency with PostgreSQL `xmin`:** [ApplicationDbContext.cs line 60](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs#L60) configures `entity.Property(t => t.Version).IsRowVersion()`, mapped to PostgreSQL's native transaction ID column `xmin`. Prevents concurrent conflicting writes by throwing a `DbUpdateConcurrencyException`.

---

## 3. Step-by-Step Database Sequence: Creating a Ticket with Attachments

1. **Sequence Fetch:**
   ```sql
   SELECT nextval('"TicketNumberSequence"') AS "Value";
   ```
2. **First `SaveChangesAsync` (Insert Ticket):**
   ```sql
   INSERT INTO "Tickets" ("TicketNumber", "Title", "Description", "Status", "Priority", 
                          "CategoryId", "CreatedByUserId", "CreatedAt", "TechHasUnread")
   VALUES ('HD-0042', 'Cannot print', 'Printer offline', 'open', 'medium', 1, 'user-guid', NOW(), TRUE)
   RETURNING "Id", "xmin";
   ```
3. **Insert Audit Log:**
   ```sql
   INSERT INTO "TicketLogs" ("TicketId", "ChangedByUserId", "Action", "NewValue", "Timestamp")
   VALUES (105, 'user-guid', 'TicketCreated', 'HD-0042', NOW());
   ```
4. **File Copy & Insert Attachments:**
   ```sql
   INSERT INTO "Attachments" ("TicketId", "FilePath", "OriginalFileName", "FileSizeBytes", "ContentType", "UploadedAt")
   VALUES (105, 'a760dfbb...docx', 'error.docx', 45056, 'application/vnd.openxmlformats...', NOW());
   ```
5. **Second `SaveChangesAsync`:** Commits `TicketLogs` and `Attachments` records.

---

# PART 5: Complete User Journey Walkthrough

```mermaid
sequenceDiagram
    autonumber
    actor User as Sarah (End User)
    actor Admin as Admin
    actor Tech as Alex (Technician)
    participant Web as Web / Controllers
    participant Svc as TicketService / FileStorage
    participant DB as PostgreSQL
    participant Mail as Brevo Email API
    participant Worker as Background Worker

    Note over User,Web: Step 1: Login
    User->>Web: POST /Account/Login
    Web->>DB: Check password & IsActive
    Web-->>User: Issue Cookie, Redirect to /Tickets/Index

    Note over User,Mail: Step 2 & 3: Create Urgent Ticket with File
    User->>Web: POST /Tickets/Create (Urgent + PDF)
    Web->>Svc: CreateTicketAsync()
    Svc->>DB: INSERT Ticket (HD-0005, Urgent, Open) & TicketLog
    Svc->>Svc: Save PDF to Uploads/
    Svc->>DB: INSERT Attachment
    Svc->>Mail: POST Urgent Email to All Admins
    Web-->>User: Redirect to Tickets/Details/5

    Note over Admin,Tech: Step 4 & 5: Admin Assigns Technician
    Admin->>Web: POST /Admin/Assign (Ticket #5 -> Alex)
    Web->>Svc: AssignTicketAsync()
    Svc->>DB: UPDATE Ticket (AssignedTo=Alex, Status=InProgress, TechHasUnread=true)
    Svc->>DB: INSERT TicketLogs (Assigned, StatusChanged)
    Svc->>Mail: POST Urgent Assigned Email to Alex

    Note over Tech,DB: Step 6: Tech Adds Private Note
    Tech->>Web: POST /Comments/AddComment (isInternal=true)
    Web->>DB: INSERT Comment (IsInternalNote=true)
    Note over DB: EndUser query excludes this note!

    Note over Tech,User: Step 7 & 8: Tech & User Public Communication
    Tech->>Web: POST /Comments/AddComment (isInternal=false)
    Web->>DB: INSERT Comment & SET UserHasUnread=true
    User->>Web: Polls /Comments/GetComments (every 30s) -> Sees message
    User->>Web: POST /Comments/AddComment (Reply)
    Web->>DB: INSERT Comment & SET TechHasUnread=true

    Note over Tech,User: Step 9: Tech Submits Resolution
    Tech->>Web: POST /Workstation/SubmitResolution
    Web->>Svc: SubmitResolutionAsync()
    Svc->>DB: UPDATE Ticket (Status=PendingResolution, AutoCloseAt=Now+2m, UserHasUnread=true)
    Svc->>Mail: POST Resolution Instructions Email to Sarah

    Note over Worker,DB: Step 10 & 11: Reminder & Auto-Closure
    Worker->>DB: Check overdue reminder (AutoCloseAt within 1m)
    Worker->>Mail: POST 24h Reminder Email to Sarah
    Worker->>DB: SET ReminderSentAt = UtcNow
    Worker->>DB: Check overdue closure (AutoCloseAt <= UtcNow)
    Worker->>DB: UPDATE Ticket (Status=Closed, AutoCloseAt=null)
    Worker->>DB: INSERT TicketLog (AutoClosed by system@helpdesk.local)
```

1. **End User Logs In:** Visits `/Account/Login`. [AccountController.Login](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs#L42) authenticates credentials. The user is redirected to `Tickets/Index`.
2. **End User Creates Urgent Ticket with Attachment:** Submits form at `Tickets/Create`. `FileStorageService` saves file to `Uploads/`, `TicketService` inserts `Tickets` row with `Status = Open, Priority = Urgent, TechHasUnread = true`, adds `Attachments` row and `TicketLogs` row.
3. **Urgent Email Dispatch:** `EmailService.SendUrgentTicketCreatedEmailAsync` delivers HTML alert to all active admins via Brevo API.
4. **Admin Opens & Assigns Ticket:** Admin sees unassigned ticket in `/Admin/UnassignedQueue`, selects Alex Rivers, and posts to `/Admin/Assign`.
5. **Technician Notification:** Status updates to `InProgress`, `TechHasUnread = true`, audit log records assignment, and an urgent assignment email is dispatched to Alex.
6. **Technician Adds Private Note:** In `/Workstation/Details/5`, Alex turns on the "Internal Note" switch and submits. Stored in `Comments` with `IsInternalNote = true`. End user cannot see this note.
7. **Technician Sends Public Comment:** Alex submits a public comment. Saved to `Comments` with `IsInternalNote = false`, sets `ticket.UserHasUnread = true`.
8. **End User Receives & Replies:** Sarah's browser fetches `/Comments/GetComments/5` on its 30-second poll, clears `UserHasUnread`, and renders the message. Sarah replies with a comment, setting `ticket.TechHasUnread = true`.
9. **Technician Submits Resolution:** Alex clicks "Submit Resolution" in workstation. Ticket status becomes `PendingResolution`, `AutoCloseAt` is set, and a resolution email is sent to Sarah.
10. **24-Hour Reminder:** `TicketAutoCloseWorker` detects the reminder threshold and sends a reminder email, setting `ReminderSentAt = UtcNow`.
11. **Automatic Closure:** If Sarah takes no action, `TicketAutoCloseWorker` detects `AutoCloseAt <= nowUtc`, transitions the ticket to `Closed`, and records an audit log under `system@helpdesk.local`.

---

# PART 6: File-by-File Learning Map

### Practical File Guide Table

| File or Folder | Important Class or Method | Responsibility | What Calls It | What It Calls Next |
| :--- | :--- | :--- | :--- | :--- |
| **[Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs)** | Application Entrypoint | Configures DI services, Identity, Cookie auth, routing, and DB migration. | .NET Host Runtime | `ApplicationDbContext`, `DbSeeder`, Middleware pipeline |
| **[DbSeeder.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/DbSeeder.cs)** | `SeedAsync()` | Idempotently seeds default roles, categories, system user, and accounts. | [Program.cs: line 134](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L134) | `RoleManager`, `UserManager`, `ApplicationDbContext` |
| **[AccountController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs)** | `Login()`, `Logout()`, `ChangePassword()` | User authentication, lockout enforcement, session cookie creation. | User browser requests to `/Account/*` | `AppSignInManager`, `UserManager`, `RedirectUserByRoleAsync()` |
| **[AppSignInManager.cs](file:///c:/Users/patel/Desktop/HelpDesk/Security/AppSignInManager.cs)** | `CanSignInAsync()`, `CheckPasswordSignInAsync()` | Enforces `IsActive == true` check on sign-in. | `AccountController.Login()` | Base Identity `SignInManager` |
| **[TicketsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs)** | `Create()`, `Index()`, `Details()`, `ConfirmFix()`, `RejectFix()` | EndUser ticket management, ownership checks, fix confirmation/rejection. | Browser requests to `/Tickets/*` | `TicketService`, `ApplicationDbContext`, Views |
| **[TicketService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs)** | `CreateTicketAsync()`, `AssignTicketAsync()`, `SubmitResolutionAsync()` | Core ticket business logic, audit logging, sequence generation. | `TicketsController`, `AdminController`, `WorkstationController` | `FileStorageService`, `EmailService`, `ApplicationDbContext` |
| **[FileStorageService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/FileStorageService.cs)** | `SaveFileAsync()`, `GetFile()` | File validation (type, size, count), GUID storage on disk, stream reading. | `TicketService.CreateTicketAsync()`, `AttachmentsController.Download()` | System.IO file APIs on server disk |
| **[EmailService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/EmailService.cs)** | `SendEmailAsync()`, `SendUrgentTicketCreatedEmailAsync()` | Formats HTML emails and delivers via Brevo HTTP REST API. | `TicketService`, `TicketAutoCloseWorker` | Brevo REST API endpoint via `HttpClient` |
| **[AdminController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs)** | `Dashboard()`, `UnassignedQueue()`, `Assign()`, `Management()` | Admin metrics, technician assignment, user and category administration. | Browser requests to `/Admin/*` | `TicketService`, `UserManager`, `ApplicationDbContext` |
| **[WorkstationController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/WorkstationController.cs)** | `Index()`, `Details()`, `SubmitResolution()` | Technician ticket triage, personal MTTR metrics, resolution submission. | Browser requests to `/Workstation/*` | `TicketService`, `ApplicationDbContext`, Views |
| **[CommentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs)** | `GetComments()`, `AddComment()` | JSON API for comments, SQL filtering of internal notes, unread indicators. | Fetch calls from [_CommentsPartial.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Shared/_CommentsPartial.cshtml) | `ApplicationDbContext`, `UserManager` |
| **[AttachmentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AttachmentsController.cs)** | `Download()` | Secure attachment file download with IDOR ownership validation. | Browser links to `/Attachments/Download/{id}` | `FileStorageService.GetFile()`, `ApplicationDbContext` |
| **[TicketLinksController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketLinksController.cs)** | `Details()` | Universal email link router; redirects user to correct view based on role. | Email action buttons `/TicketLinks/Details/{id}` | Redirects to `Admin`, `Workstation`, or `Tickets` |
| **[TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs)** | `ExecuteAsync()`, `ProcessPendingTicketsAsync()` | Background worker timer; auto-closes tickets and sends 24h reminders. | Registered in [Program.cs: line 84](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L84) | `EmailService`, `ApplicationDbContext` |
| **[ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs)** | `OnModelCreating()` | EF Core configuration: native enums, sequences, cascade rules, UTC converters. | All controllers, services, and workers | PostgreSQL Database Driver (`Npgsql`) |

---

### Recommended Code Reading Order

1. **[Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs):** Understand how the app initializes services, database, and middleware.
2. **[Models/Ticket.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Ticket.cs), [Comment.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Comment.cs), [Attachment.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/Attachment.cs):** Inspect domain entities.
3. **[Data/ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs):** See how entities map to PostgreSQL schema and constraints.
4. **[Controllers/AccountController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs):** Trace authentication and post-login redirection.
5. **[Views/Tickets/Create.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Tickets/Create.cshtml) $\rightarrow$ [Controllers/TicketsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/TicketsController.cs):** Follow ticket creation from UI to backend.
6. **[Services/TicketService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs):** Read core business logic (creation, assignment, resolution).
7. **[Services/FileStorageService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/FileStorageService.cs) & [Controllers/AttachmentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AttachmentsController.cs):** See secure file upload and download mechanics.
8. **[Controllers/CommentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs) & [Views/Shared/_CommentsPartial.cshtml](file:///c:/Users/patel/Desktop/HelpDesk/Views/Shared/_CommentsPartial.cshtml):** Understand comment polling, unread badges, and internal notes.
9. **[BackgroundServices/TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs):** Learn how scheduled background jobs operate.

---

# PART 7: Teach Me How to Read the Code

### Detailed Call-Chain Dissection: Ticket Creation

```
User Clicks Submit 
  ↳ Form submit event (Create.cshtml)
    ↳ Client JS validateFiles() (Create.cshtml:L342)
      ↳ HTTP POST /Tickets/Create (multipart/form-data)
        ↳ Middleware Pipeline (Auth cookie & Antiforgery validation)
          ↳ TicketsController.Create() (TicketsController.cs:L143)
            ↳ Controller validates attachments & ModelState (TicketsController.cs:L152)
              ↳ TicketService.CreateTicketAsync() (TicketService.cs:L55)
                ↳ TicketService.GenerateTicketNumberAsync() (TicketService.cs:L36)
                  ↳ PostgreSQL sequence nextval('TicketNumberSequence')
                ↳ DbContext.Tickets.Add(ticket) & SaveChangesAsync()
                ↳ DbContext.TicketLogs.Add(log)
                ↳ FileStorageService.SaveFileAsync() (FileStorageService.cs:L53)
                  ↳ FileStream writes GUID file to Uploads/ disk
                ↳ DbContext.Attachments.Add(attachment) & SaveChangesAsync()
                ↳ EmailService.SendUrgentTicketCreatedEmailAsync() (if Urgent)
            ↳ Controller sets TempData["SuccessMessage"]
          ↳ HTTP 302 Redirect to /Tickets/Details/{id}
      ↳ Browser GET /Tickets/Details/{id}
    ↳ TicketsController.Details() renders ticket page with success banner
```

---

# PART 8: Final Summary

## 1. Application Architecture Diagram

```mermaid
graph TD
    Client[Browser Client]
    
    subgraph WebServer[Kestrel Web Server]
        Pipeline[Middleware Pipeline: HTTPS, StaticFiles, AuthCookie, Routing]
        
        subgraph ControllersLayer[Controllers]
            AC[AccountController]
            TC[TicketsController]
            WC[WorkstationController]
            AdC[AdminController]
            CC[CommentsController]
            AttC[AttachmentsController]
            TLC[TicketLinksController]
        end

        subgraph ServiceLayer[Application Services]
            TS[TicketService]
            FS[FileStorageService]
            ES[EmailService]
            BG[TicketAutoCloseWorker Hosted Service]
        end

        subgraph DataLayer[Data & Security]
            DbContext[ApplicationDbContext]
            Identity[ASP.NET Core Identity]
            Disk[(Uploads/ Disk Directory)]
        end
    end

    subgraph External[External Services]
        Postgres[(PostgreSQL Database)]
        Brevo[Brevo REST API]
    end

    Client <-->|HTTPS Requests / HTML & JSON| Pipeline
    Pipeline --> ControllersLayer
    ControllersLayer --> ServiceLayer
    ControllersLayer --> DataLayer
    ServiceLayer --> DataLayer
    BG --> ServiceLayer
    BG --> DataLayer

    FS <-->|GUID Files Stream| Disk
    DbContext <-->|Npgsql EF Core 8| Postgres
    ES -->|HTTPS REST| Brevo
```

---

## 2. Role Permissions Summary Table

| Permission Area | Admin | Technician | End User |
| :--- | :---: | :---: | :---: |
| **Submit Tickets** | ❌ | ❌ | ✅ |
| **View Personal Tickets** | ❌ (View all) | ❌ (View assigned) | ✅ |
| **View All Tickets** | ✅ | ❌ | ❌ |
| **Assign / Reassign Technician** | ✅ | ❌ | ❌ |
| **Submit Resolution Instructions**| ❌ | ✅ | ❌ |
| **Confirm or Reject Resolution** | ❌ | ❌ | ✅ |
| **Post Public Comments** | ✅ | ✅ | ✅ |
| **Post Private Internal Notes** | ✅ | ✅ | ❌ |
| **Read Private Internal Notes** | ✅ | ✅ | ❌ |
| **Download Attachments** | ✅ (Any) | ✅ (Assigned only) | ✅ (Own only) |
| **User & Category Administration** | ✅ | ❌ | ❌ |
| **Inspect Audit Log** | ✅ | ❌ | ❌ |

---

## 3. Ticket Lifecycle State Machine

```mermaid
stateDiagram-v2
    [*] --> Open: EndUser Creates Ticket
    
    Open --> InProgress: Admin Assigns Technician
    
    InProgress --> InProgress: Technician Reassigned by Admin
    InProgress --> InProgress: Public Comments Exchanged
    InProgress --> InProgress: Internal Notes Exchanged (Admin & Tech)
    
    InProgress --> PendingResolution: Technician Submits Resolution
    
    PendingResolution --> Closed: EndUser Clicks 'Confirm Fix'
    PendingResolution --> Closed: AutoCloseAt Deadline Reached (Worker)
    PendingResolution --> InProgress: EndUser Clicks 'Reject Fix' (Reopened)
    
    Closed --> [*]: Permanent Read-Only State
```

---

## 4. Top Files to Understand First

1. **[Program.cs](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs):** The application root defining the pipeline, dependency injection, and security rules.
2. **[Services/TicketService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs):** The core business logic orchestrator for ticket creation, assignment, resolution, and audit logs.
3. **[Data/ApplicationDbContext.cs](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs):** The database configuration mapping tables, PostgreSQL enums, and foreign key rules.
4. **[Controllers/CommentsController.cs](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs):** Demonstrates real-world API security, internal note SQL filtering, and unread indicator flags.
5. **[BackgroundServices/TicketAutoCloseWorker.cs](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs):** Demonstrates background scheduling, reminder dispatch, and automatic state changes.

---

## 5. Feature Implementation Status List

- **Fully Implemented:**
  - Role-based authentication and authorization (Admin, Technician, EndUser).
  - Account lockout (5 failed attempts = 15-minute lock) and active account checks.
  - Ticket creation with atomic sequence numbering (`HD-0001`).
  - Secure file upload handling (GUID naming, outside `wwwroot`, IDOR-protected download endpoint).
  - Technician assignment with workload balancing indicators and audit trail logging.
  - Discussion system with client polling and unread indicator red-dot badges.
  - Internal notes hidden at the database query level from EndUsers.
  - Resolution submission by technicians with EndUser confirmation/rejection workflows.
  - Background hosted service for auto-closing overdue tickets.
  - Brevo HTTP REST API email delivery for urgent tickets, assignments, resolutions, and reminders.
- **Partially Implemented / Configured for Testing:**
  - **Auto-Close Timers:** [TicketService.cs line 317](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L317) sets `AutoCloseAt` to **2 minutes** (`DateTime.UtcNow.AddMinutes(2)`) instead of the enterprise specification of 72 hours.
  - **Reminder Timers:** [TicketAutoCloseWorker.cs line 127](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs#L127) checks `nowUtc.AddMinutes(1)` instead of 24 hours.
  - **Worker Polling Interval:** [TicketAutoCloseWorker.cs line 17](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs#L17) checks every 10 seconds instead of minutes.
- **Unverified (Environment-Dependent):**
  - Live PostgreSQL database connectivity and migration execution. (Code confirms that if PostgreSQL is offline, `Program.cs` catches the connection failure and starts anyway).
  - Brevo API live delivery (source code confirms correct JSON payload and API key header formatting).
- **Missing / Not Present:**
  - **SignalR Real-Time Hubs:** No WebSockets or SignalR packages are installed; discussion uses 30-second polling.
  - **Separate Notifications Table:** Unread notifications exist only as boolean flags on the `Ticket` table.
  - **Comment & Closure Emails:** No emails are triggered when a public comment is posted or when a ticket is confirmed/closed.
  - **Separate Admin-Only Notes:** Both Admins and Technicians can see all internal notes; there is no note tier visible only to Admins.

---

## 6. Security Concerns & Implementation Gaps Discovered

1. **Hardcoded Secrets in Configuration Files:**
   [appsettings.json](file:///c:/Users/patel/Desktop/HelpDesk/appsettings.json) currently contains real database credentials and a live Brevo API key (`ApiKey: "xkeysib-..."`).
   *Recommendation:* In production, move these to ASP.NET Core **User Secrets** (`dotnet user-secrets`) during development, and environment variables or Azure Key Vault in production. Never commit credentials to Git.
2. **Short Test Timers in Production Code:**
   As noted above, `AutoCloseAt` is set to 2 minutes and reminders to 1 minute. Before deployment, update these to `AddHours(72)` and `AddHours(24)`.
3. **No Database Transaction Boundary on Multipart Ticket Creation:**
   In [TicketService.CreateTicketAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L85), `_context.SaveChangesAsync()` is called *before* files are saved to disk and *before* `Attachments` records are inserted. If file saving throws an unhandled exception, a ticket row exists in PostgreSQL without its attachments. Wrapping the entire operation in `using var transaction = await _context.Database.BeginTransactionAsync()` would guarantee all-or-nothing atomicity.
4. **Shared Internal Note Visibility:**
   If an Admin intends to write a note private from the assigned Technician, they cannot; any user in the `Technician` role assigned to that ticket can read all internal notes.

---

## 7. Ten Practical Questions You Can Now Answer

### Q1: How does the application prevent an End User from accessing the Admin Dashboard?
**Answer:** The [AdminController](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AdminController.cs#L14) is decorated with `[Authorize(Roles = DbSeeder.RoleAdmin)]`. When an End User attempts to navigate to `/Admin/Dashboard`, ASP.NET Core's authorization middleware inspects their authentication cookie claims, sees that they lack the `Admin` role, and redirects them to `/Account/AccessDenied`.

### Q2: How does the ticket numbering sequence work, and where is it stored?
**Answer:** It uses a native PostgreSQL sequence named `"TicketNumberSequence"` created in [ApplicationDbContext.cs line 31](file:///c:/Users/patel/Desktop/HelpDesk/Data/ApplicationDbContext.cs#L31). [TicketService.GenerateTicketNumberAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L36) executes `SELECT nextval('"TicketNumberSequence"')` and formats the returned integer into `HD-0001`.

### Q3: Where are uploaded files physically stored, and can someone download them by guessing the URL?
**Answer:** Files are stored on disk in the physical `Uploads/` folder at the project root ([FileStorageService.cs line 23](file:///c:/Users/patel/Desktop/HelpDesk/Services/FileStorageService.cs#L23)). Because this folder is outside `wwwroot`, Kestrel's static file handler will **not** serve it. Files can only be downloaded via [AttachmentsController.Download](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AttachmentsController.cs#L32), which verifies that the caller is the ticket creator, assigned technician, or an administrator before streaming the file.

### Q4: Does this application use SignalR for live chat?
**Answer:** No. There are no SignalR hubs or dependencies. Discussion updates are fetched using standard AJAX `fetch()` requests on a 30-second timer loop (`setInterval(loadComments, 30000)`) in [Views/Shared/_CommentsPartial.cshtml line 185](file:///c:/Users/patel/Desktop/HelpDesk/Views/Shared/_CommentsPartial.cshtml#L185).

### Q5: How does the application guarantee that an End User cannot inspect private internal notes?
**Answer:** In [CommentsController.GetComments](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/CommentsController.cs#L89), the server checks `if (isEndUser) commentsQuery = commentsQuery.Where(c => !c.IsInternalNote);`. This filter is executed directly inside PostgreSQL during SQL query execution. Internal notes are never retrieved from the database or sent over HTTP to an End User.

### Q6: What happens if an email cannot be delivered through Brevo? Does the ticket creation fail?
**Answer:** No. The email sending logic in [TicketService.cs](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L173-L179) runs *after* the ticket has been saved to PostgreSQL and is enclosed in a `try/catch` block. If Brevo fails or the API key is invalid, the error is logged as a warning, and the user's ticket creation still succeeds.

### Q7: How does the system prevent sending duplicate 24-hour reminder emails?
**Answer:** The `Tickets` table contains a nullable timestamp column named `ReminderSentAt`. When the background worker sends a reminder, it immediately sets `ticket.ReminderSentAt = DateTime.UtcNow` and saves it. The worker's query explicitly includes `t.ReminderSentAt == null`, so the ticket is never selected twice ([TicketAutoCloseWorker.cs line 128](file:///c:/Users/patel/Desktop/HelpDesk/BackgroundServices/TicketAutoCloseWorker.cs#L128)).

### Q8: What prevents an account from being brute-forced by guessing passwords?
**Answer:** [Program.cs lines 41-44](file:///c:/Users/patel/Desktop/HelpDesk/Program.cs#L41-L44) configures ASP.NET Core Identity lockout policies: `MaxFailedAccessAttempts = 5` and `DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15)`. In [AccountController.cs line 70](file:///c:/Users/patel/Desktop/HelpDesk/Controllers/AccountController.cs#L70), `PasswordSignInAsync` is called with `lockoutOnFailure: true`. After 5 consecutive invalid passwords, the account is locked for 15 minutes.

### Q9: What happens when an End User rejects a technician's proposed resolution?
**Answer:** In [TicketService.RejectFixAsync](file:///c:/Users/patel/Desktop/HelpDesk/Services/TicketService.cs#L414), the ticket status is reverted from `PendingResolution` back to `InProgress`, the auto-close and reminder timers (`AutoCloseAt`, `ReminderSentAt`) are reset to `null`, the user's feedback is automatically saved as a public comment prefixed with `"[Fix Rejected]:"`, and `TechHasUnread` is set to `true` to notify the technician.

### Q10: How does the application track historical changes to a ticket?
**Answer:** Through the **`TicketLogs`** table ([Models/TicketLog.cs](file:///c:/Users/patel/Desktop/HelpDesk/Models/TicketLog.cs)). Every time a ticket is created, assigned, reassigned, resolved, confirmed, rejected, or auto-closed, an audit row is created recording `TicketId`, `ChangedByUserId`, `Action`, `OldValue`, `NewValue`, and `Timestamp`. Administrators can inspect this full timeline at `/Admin/AuditTrail/{id}`.
