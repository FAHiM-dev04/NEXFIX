# NEXFIX — Repair Shop Management System

**NEXFIX** is a multi-tenant web application built on **ASP.NET Core MVC (.NET 10)** and **PostgreSQL** for managing computer, laptop, and mobile device repair centers. It handles end-to-end shop operations—from ticket intake, diagnostics, and technician assignment to **payment-gated delivery** and **SSLCommerz** online billing.

---

## Key Features

### Operations & Workflow
- **Multi-Tenant & Role-Based Access Control** — Custom cookie authentication and scoped company data isolation across `SuperAdmin`, `Admin`, `Manager`, `Technician`, and `Receptionist` roles.
- **Customer & Device Registry** — Fast lookup, registration, editing, and service-history details for customers and their devices (serial numbers, IMEI, hardware models).
- **Repair Job Pipeline** — Full ticket tracking (`Pending`, `InProgress`, `WaitingForParts`, `Completed`, `Delivered`, `Cancelled`) with priority badges (`Normal`, `High`, `Urgent`), technician assignment, and slide-over quick-view inspection.
- **Strict Payment-Before-Delivery Gate** — Completed repair jobs must settle their full invoice balance (`TotalPaid >= FinalCost`) before `CompleteDelivery` can release the device and mark it `Delivered`.
- **Delivery Queue Console** — Live filterable queue (`All Completed`, `Ready for Delivery`, `Payment Due`) showing remaining balances, payment status pills, and direct `Pay` / `Deliver` actions.

### Billing, Payments & Receipts
- **SSLCommerz Payment Gateway Integration** — Supports Cards (Visa, Mastercard, Amex), Mobile Banking (bKash, Nagad, Rocket), and Internet Banking using SSLCommerz v4 Session Creation (`/gwprocess/v4/api.php`), HMAC-SHA256 callback verification, IPN handling, and server-side Transaction Validation (`/validator/api/validationserverAPI.php`).
- **Manual Counter Settlements** — Record Cash, bKash, Nagad, Bank Transfer, and Card payments with transaction references and notes.
- **Printable Official Payment Receipts** — Standalone Obsidian/Daylight-compatible receipt view (`Payment/Receipt`) featuring company branding, itemized customer/device details, and A4 `@media print` styling.
- **Expense Tracking & Reports** — Operational expense logs and multi-format report exports (**PDF** via `QuestPDF` and **Excel** via `ClosedXML`).

### Design System & UX
- **Obsidian Dark & Daylight Mode** — Persistent `data-theme` switcher (`localStorage`) with unified contrast tokens across all dashboards, Tabulator data grids, entry forms, details views, and navigation controls.
- **Unified Dashboard Layout** — Custom NEXFIX folded-`N` SVG brand mark, fixed collapsible icon sidebar, and `Ctrl+K` quick command palette.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend** | ASP.NET Core MVC (`.NET 10.0`), C# |
| **Database & ORM** | PostgreSQL, Entity Framework Core `10.0`, `Npgsql.EntityFrameworkCore.PostgreSQL` |
| **Payments** | SSLCommerz Gateway v4 API (`HttpClient`, `IOptions`, `IMemoryCache`) |
| **UI & Tables** | Bootstrap 5, Bootstrap Icons, `Tabulator.js`, `Plus Jakarta Sans` & `JetBrains Mono` |
| **Exports** | `QuestPDF` (PDF), `ClosedXML` (Excel) |

---

## Getting Started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/)

### 1. Configure Database Connection
Set `ConnectionStrings:DefaultConnection` using .NET User Secrets (recommended) or `appsettings.Development.json`:

```powershell
cd D:\NEXFIX\NEXFIX
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=nexfix_db;Username=postgres;Password=YOUR_PASSWORD"
```

### 2. Apply Database Migrations
```powershell
dotnet ef database update
```

### 3. Configure SSLCommerz (Optional / Sandbox Ready)
[appsettings.json](appsettings.json) comes pre-configured with SSLCommerz's public sandbox credentials (`testbox` / `qwerty`, `IsSandbox: true`) for local demo testing:

```json
"SSLCommerz": {
  "StoreId": "testbox",
  "StorePassword": "qwerty",
  "IsSandbox": true,
  "Currency": "BDT"
}
```

> **Production Note:** Never commit live store credentials to Git. Register your merchant credentials at the [SSLCommerz Developer Portal](https://developer.sslcommerz.com/registration/) and set them via User Secrets or environment variables (`SSLCommerz__StoreId`, `SSLCommerz__StorePassword`, `SSLCommerz__IsSandbox=false`).

### 4. Run the Application
```powershell
dotnet run
```

---

## Project Structure

```text
NEXFIX/
├── Controllers/       # MVC & Tabulator JSON controllers (Admin, Manager, Payment, RepairJob, etc.)
├── Data/              # EF Core ApplicationDbContext
├── Migrations/        # PostgreSQL schema migrations
├── Models/            # Domain entities & SslCommerzOptions
├── Services/          # ExportService, ISslCommerzService, SslCommerzService
├── ViewModels/        # Typed view models for forms, queues, and dashboards
├── Views/             # Razor views (unified Obsidian/Daylight UI & printable Receipt)
└── wwwroot/           # Static assets, SVG logo, nexfix-theme.css, nexfix-overrides.css, site.js
```

---

## Repository Status
Active development — built and verified on `.NET 10`.
