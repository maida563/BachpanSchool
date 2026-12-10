BACHPAN SCHOOL - Integrated Application (Students | Teachers | Examination | Budget)
===================================================================================

BachpanSchool.slnx                Open this in Visual Studio 2022 (17.13+) / 2026
BachpanSchool/                    The single ASP.NET Core MVC (.NET 10) project
  Areas/Students/                 Student module   (from Bachpan_School_Project)
  Areas/Teachers/                 Teacher module   (from schoolmanagement)
  Areas/Examination/              Examination module (from Bachpan_School)
  Areas/Budget/                   Budget module    (NEW)
  Controllers/AccountController   Login + portal shared by all modules
  Data/SchoolDbContext.cs         Shared database-first context
  Models/                         Shared scaffolded models
Database/
  01_BachpanSchool_Database.sql   Run on a NEW empty database
  02_Upgrade_Existing_Database.sql Run instead of 01 if you already have data
  03_Optional_Uniform_Items.sql   Optional starter uniform items

Version 2 (30 Nov 2026)
- All four modules use the Examination layout and navbar ("Back to Options")
- Portal buttons are red with no icons (original design)
- Examination: Assessment History page
- Students: attendance Start/End date filter, "Late" removed, subjects per class,
  Academic Setup checklist on the dashboard, guided Fee Increase & Session page,
  unpaid purchases saved as dues, Paid/Unpaid buttons, only Paid/Unpaid/Overdue
- Teachers: Father / Husband Name, CNIC and phone format checks
- Budget: total school budget first, allocations limited to it, teacher salaries
  and student fees connected automatically
- Red star on every compulsory field
DATABASE: existing database -> run Database/02_Upgrade_Existing_Database.sql again
(it adds the version 2 changes and is safe to run more than once).

Version 3 (2 Dec 2026)
- Navy blue footer on every page
- Examination: Dashboard (Exams / Assessment pages with filters), Create Assessment
  for All Classes or one class, Assessment History shows assessments only,
  subject total marks editable from Edit
- Students: 5 setup steps, subject on/off per class, CNIC/B-Form search, new
  admission gets this month's fee + annual fund, purchase column + View in Fee
  Overview, fee status fixed, paid fees show as PAYMENT in history,
  "Send Notification" (WhatsApp) page, Academic Setup links only on the dashboard
- Teachers: assignment shows only the chosen class's sections and subjects
- Budget: Total Budget = money already there + fees + store sales + other funds;
  allocations removed; spending (salaries too) blocked with "Insufficient amount"
- Only the Admin can add/edit/delete attendance, marks, payroll, student charges
  and teacher details
DATABASE: existing database -> run Database/02_Upgrade_Existing_Database.sql again.
WHATSAPP: to send automatically, fill "WhatsApp": AccessToken + PhoneNumberId in
appsettings.json (Meta WhatsApp Business Cloud API). Left empty, each message opens
in WhatsApp (click-to-chat) for the Admin to send.

Quick start
1. pgAdmin: create database "bachpan_school", run Database/01_BachpanSchool_Database.sql
2. Open BachpanSchool.slnx, set your postgres password in appsettings.json
3. F5. Login: admin@bcp2620 / bc26admin

See the step-by-step Visual Studio guide for details.
