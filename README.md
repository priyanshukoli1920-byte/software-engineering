# ANDtr Recall Review

Web application for ANDtr employees to search the FDA medical device safety and recall notices,
collect relevant notices into risk reviews, comment on them and share findings with customers.
Built for MOD003263 Software Engineering with C#, ASP.NET Core MVC and Entity Framework Core.

## Requirements

- .NET 10 SDK (Visual Studio 2026, or VS Code with the C# Dev Kit)
- On Windows: SQL Server Express LocalDB (installed with Visual Studio's "ASP.NET and web development" workload)
- On macOS or Linux: nothing extra, the app uses SQLite automatically

## Run the application

1. Open `ANDtrRecallReview.sln` in Visual Studio and press **F5**,
   or run `dotnet run --project src/ANDtrRecallReview` from this folder.
2. On first start the app creates the database, imports the 616 notices from
   `src/ANDtrRecallReview/Data/FDAdataset.xlsx` and adds the demo accounts below.
3. Open the address shown in the console (for example http://localhost:5002).

### Demo accounts

| Role     | Email                    | Password     |
|----------|--------------------------|--------------|
| Employee | jane.smith@andtr.com     | Employee123! |
| Employee | tom.brown@andtr.com      | Employee123! |
| Customer | priya@acmehealth.com     | Customer123! |
| Customer | sam@northwindclinics.com | Customer123! |

Jane already has one example review ("Cardioplegia delivery set review") shared with Priya.

### Choosing the database

`appsettings.json` → `Database:Provider`:

- `SqlServer` (default): LocalDB on Windows. On macOS/Linux the app switches to SQLite automatically.
- `Sqlite`: a local file `andtr-recalls.db`, no installation needed. Use this if LocalDB is not installed.

The database is created with `EnsureCreated()`. To start again with a fresh database, delete it
(SQLite: delete `andtr-recalls.db`; LocalDB: delete the `ANDtrRecallReview` database in SQL Server Object Explorer).

## Run the unit tests

```
dotnet test
```

31 xUnit tests check the Excel import (row count, date parsing, data cleaning) and the search
service (keyword search, filters, paging, smart search) against the real dataset.

## Project structure

| Folder | Contents | User stories |
|--------|----------|--------------|
| `Models/Entities.cs` | RecallNotice, ProductCode, Firm, User, RiskReview, ReviewItem, Comment, ReviewShare | all |
| `Data/` | AppDbContext (tables and relationships), XlsxReader + NoticeImporter (Excel import), DbInitializer (first-run setup) | all |
| `Services/` | NoticeSearchService (search, filters, sort, paging), SynonymMap (smart search) | 2, 3, 13, 14 |
| `Controllers/AccountController` | Login / logout with Employee and Customer roles | 1 |
| `Controllers/NoticesController` | Search page and notice details | 2, 3, 4, 13, 14 |
| `Controllers/RiskReviewsController` | Create, edit, delete reviews; add/remove notices; relevance; comments; printable report | 5, 6, 7, 8, 15 |
| `Controllers/SharesController` | Share a review with a customer / stop sharing | 9 |
| `Controllers/CustomerController` | Customer's shared reviews, notices, comments | 10, 11, 12 |
| `Views/` | Razor views for each controller; `Shared/_ReviewItem` is used by employee and customer pages | |
| `tests/` | xUnit tests | 2, 3, 14, data import |

## Access rules

- Employees: search all notices, manage only their own reviews, share them with customers.
- Customers: see only reviews shared with them, can comment but cannot edit; they cannot use the search page.
- All forms are protected against cross-site request forgery; passwords are stored as salted hashes.

## Data Source

U.S. Food and Drug Administration medical device recall data (`FDAdataset.xlsx`), provided with the case study.

