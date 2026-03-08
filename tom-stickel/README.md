# EDI 837 Ingestion - Tom Stickel

A .NET 8 console application that parses HIPAA 5010 837 Professional (837P) EDI files using EdiFabric, extracts healthcare claim data, and stores it in SQL Server Express with full duplicate detection.

## Features

- ✅ **EDI 837P Parsing** - Uses EdiFabric library to parse complex EDI file structures
- ✅ **Dynamic Data Extraction** - Extracts Provider, Patient, Claim, and Service Line data from EDI segments
- ✅ **Duplicate Detection** - Prevents re-insertion of existing claims by checking claim numbers
- ✅ **Provider Reuse** - Reuses existing provider records across multiple claims (normalization)
- ✅ **Entity Framework Core** - Database-first approach with migrations
- ✅ **Dependency Injection** - Modern .NET architecture pattern
- ✅ **Environment Variables** - Configuration via `.env` file (no hardcoded secrets)
- ✅ **Unit Tests** - XUnit test coverage with InMemory database

## Project Structure

```
tom-stickel/
├── src/
│   └── EDI837IngestionTask/
│       ├── Data/
│       │   └── Edi837Context.cs          # EF Core DbContext
│       ├── Models/
│       │   ├── Provider.cs               # Provider entity
│       │   ├── Patient.cs                # Patient entity
│       │   ├── Claim.cs                  # Claim entity
│       │   └── ServiceLine.cs            # Service line entity
│       ├── Services/
│       │   └── EdiParserService.cs       # EDI parsing logic
│       ├── Migrations/                   # EF Core migrations
│       ├── Program.cs                    # Main entry point
│       ├── .env.sample                   # Environment variable template
│       └── EDI837IngestionTask.csproj    # Project file
├── tests/
│   └── EDI837IngestionTaskTests/
│       ├── UnitTest1.cs                  # Unit tests
│       └── EDI837IngestionTaskTests.csproj
├── samples/
│   └── ClaimPayment.edi                  # Sample 837P EDI file
├── EDI837IngestionTask.sln               # Solution file
└── README.md                             # This file
```

## Prerequisites

- **.NET 8 SDK** - [Download here](https://dotnet.microsoft.com/download/dotnet/8.0)
- **SQL Server Express** - [Download here](https://www.microsoft.com/en-us/sql-server/sql-server-downloads)
- **EdiFabric Trial License** - [Get free trial key](https://www.edifabric.com/trial.html)

## Setup Instructions

### 1. Clone/Access the Repository

Navigate to the project directory:
```powershell
cd c:\dev\VA_Projects\tom-stickel
```

### 2. Configure Environment Variables

Copy the `.env.sample` file to `.env`:
```powershell
cd src\EDI837IngestionTask
copy .env.sample .env
```

Edit `.env` and update the values:
```ini
DATABASE_CONNECTION_STRING=Server=localhost\SQLEXPRESS;Database=EDI837_TomStickel;Trusted_Connection=True;TrustServerCertificate=True;
EDI_FILE_PATH=c:\dev\VA_Projects\tom-stickel\samples\ClaimPayment.edi
EDIFABRIC_SERIAL_KEY=YOUR_TRIAL_KEY_HERE
```

**Get your EdiFabric trial key:**
1. Visit https://www.edifabric.com/trial.html
2. Sign up for a free 14-day trial
3. Copy the serial key and paste it into your `.env` file

### 3. Restore NuGet Packages

```powershell
dotnet restore
```

### 4. Create the Database

Run Entity Framework migrations to create the database schema:

```powershell
cd src\EDI837IngestionTask
dotnet ef database update
```

This creates the `EDI837_TomStickel` database with 4 tables:
- `Providers` - Healthcare providers
- `Patients` - Patients/subscribers
- `Claims` - Insurance claims
- `ServiceLines` - Individual services within claims

### 5. Run the Application

```powershell
dotnet run
```

**Expected Output:**
```
EDI 837 Ingestion Task - Tom Stickel
Database: Database=EDI837_TomStickel
EDI File: c:\dev\VA_Projects\tom-stickel\samples\ClaimPayment.edi

Processing 837P claim...
✓ Extracted from EDI: Provider: BEN KILDARE SERVICE (NPI: 9876543210)
✓ Extracted from EDI: Patient: JANE SMITH (DOB: 01/01/0001)
✓ Extracted from EDI: Claim #26463774 - Total: $100
✓ Extracted from EDI: 4 service lines
✓ All data committed to database
EDI file parsed and data saved successfully.

✓ Processing complete
```

### 6. Run Tests

```powershell
cd tests\EDI837IngestionTaskTests
dotnet test
```

**Expected Output:**
```
Test summary: total: 2, failed: 0, succeeded: 2, skipped: 0
```

## Database Schema

### Providers Table
| Column | Type | Description |
|--------|------|-------------|
| Id | int | Primary key |
| Name | nvarchar(max) | Provider/facility name |
| NpiNumber | nvarchar(max) | National Provider Identifier |
| StreetAddress | nvarchar(max) | Street address |
| City | nvarchar(max) | City |
| State | nvarchar(max) | State code |
| ZipCode | nvarchar(max) | ZIP code |

### Patients Table
| Column | Type | Description |
|--------|------|-------------|
| Id | int | Primary key |
| FirstName | nvarchar(max) | First name |
| LastName | nvarchar(max) | Last name |
| DateOfBirth | datetime2 | Date of birth |
| Gender | nvarchar(max) | Gender code |
| StreetAddress | nvarchar(max) | Street address |
| City | nvarchar(max) | City |
| State | nvarchar(max) | State code |
| ZipCode | nvarchar(max) | ZIP code |

### Claims Table
| Column | Type | Description |
|--------|------|-------------|
| Id | int | Primary key |
| ClaimNumber | nvarchar(max) | Unique claim identifier |
| TotalChargeAmount | decimal(18,2) | Total claim amount |
| ServiceDate | datetime2 | Date of service |
| PatientId | int | Foreign key to Patients |
| ProviderId | int | Foreign key to Providers |

### ServiceLines Table
| Column | Type | Description |
|--------|------|-------------|
| Id | int | Primary key |
| ProcedureCode | nvarchar(max) | CPT/HCPCS code |
| ChargeAmount | decimal(18,2) | Line charge amount |
| ServiceDate | datetime2 | Service date |
| LineNumber | int | Line sequence number |
| ClaimId | int | Foreign key to Claims |

## How It Works

### 1. **EDI File Parsing**
The application uses EdiFabric's `X12Reader` to parse the EDI 837P file:
```csharp
using var reader = new X12Reader(stream, "EdiFabric.Templates.Hipaa");
while (reader.Read())
{
    if (reader.Item is TS837P claim837)
    {
        ProcessClaim(claim837);
    }
}
```

### 2. **Data Extraction**
EDI data is extracted from hierarchical loops following the HIPAA 5010 specification:

**Provider Data** (Loop 2000A):
```csharp
var providerNpi = claim837.Loop2000A?
    .Select(a => a.AllNM1?.Loop2010AA?.NM1_BillingProviderName?.ResponseContactIdentifier_09)
    .FirstOrDefault(npi => !string.IsNullOrWhiteSpace(npi));
```

**Claim Data** (Loop 2300):
```csharp
var claimNumber = claimInfo.CLM_ClaimInformation?.PatientControlNumber_01;
var claimAmount = claimInfo.CLM_ClaimInformation?.TotalClaimChargeAmount_02;
```

**Service Lines** (Loop 2400):
```csharp
foreach (var svcLine in claimInfo.Loop2400)
{
    var procedureCode = svcLine.SV1_ProfessionalService?.CompositeMedicalProcedureIdentifier_01?.ProcedureCode_02;
    var lineAmount = svcLine.SV1_ProfessionalService?.LineItemChargeAmount_02;
    // Create ServiceLine entity...
}
```

### 3. **Duplicate Detection**
Before inserting, the application checks if the claim already exists:
```csharp
var existingClaim = _context.Claims
    .FirstOrDefault(c => c.ClaimNumber == claimNumber);

if (existingClaim != null)
{
    Console.WriteLine($"Duplicate detected - Claim #{claimNumber} already exists");
    return; // Skip insertion
}
```

### 4. **Provider Reuse**
To avoid duplicate provider records:
```csharp
var existingProvider = _context.Providers
    .FirstOrDefault(p => p.NpiNumber == providerNpi);

if (existingProvider != null)
{
    provider = existingProvider; // Reuse existing
}
else
{
    provider = new Provider { /* new provider */ };
    _context.Providers.Add(provider);
}
```

### 5. **Database Transaction**
All data is saved in a single transaction:
```csharp
_context.Claims.Add(claim);      // Includes navigation properties
_context.SaveChanges();          // Commits everything at once
```

## Troubleshooting

### "EDIFABRIC_SERIAL_KEY not set"
- Make sure you copied `.env.sample` to `.env`
- Add your trial key from https://www.edifabric.com/trial.html
- Restart the application

### "The only version of EdiFabric you can use for the trial is 1076"
- Trial keys only work with EdiFabric version 10.7.6
- Check `EDI837IngestionTask.csproj` - should show:
  ```xml
  <PackageReference Include="EdiFabric" Version="10.7.6" />
  ```

### "EDI file not found"
- Check `EDI_FILE_PATH` in your `.env` file
- Make sure the path uses absolute path (e.g., `c:\dev\...`)
- Verify the sample file exists at `samples\ClaimPayment.edi`

### "Cannot open database" / SQL Server connection errors
- Verify SQL Server Express is installed and running
- Check your instance name (could be `SQLEXPRESS`, `MSSQLSERVER`, or custom)
- Update `DATABASE_CONNECTION_STRING` in `.env` with correct instance name

### Database Already Exists Error
Drop and recreate:
```powershell
dotnet ef database drop --force
dotnet ef database update
```

## Technologies Used

- **.NET 8** - Runtime framework
- **EdiFabric 10.7.6** - EDI parsing library
- **Entity Framework Core 9.0** - ORM and database management
- **SQL Server Express** - Database engine
- **DotNetEnv** - Environment variable management
- **XUnit** - Unit testing framework

## Phase 1 Deliverables ✅

- [x] Working C# console application
- [x] EDI 837P file parsing with EdiFabric
- [x] Database schema with migrations
- [x] Data extraction and storage
- [x] Duplicate detection logic
- [x] Sample 837 test file
- [x] Unit test coverage (2 tests)
- [x] **Bonus:** Dependency Injection
- [x] **Bonus:** Environment variable configuration
- [x] README with setup instructions

## Phase 2: S3 Integration ✅ Implemented

The application now supports reading EDI files from AWS S3 buckets with full async processing.

### Features

- **AWS S3 Integration** - Read EDI files from S3 buckets instead of local disk
- **Moto Mock Testing** - Test S3 integration locally without AWS account
- **Async Processing** - Non-blocking file download and parsing
- **Dual Mode** - Switch between local files and S3 via environment variable

### Configuration

Set `USE_S3=true` in your `.env` file to enable S3 mode:

```ini
USE_S3=true
S3_BUCKET_NAME=edi-files-test
S3_FILE_KEY=ClaimPayment.edi
AWS_ACCESS_KEY_ID=testing
AWS_SECRET_ACCESS_KEY=testing
AWS_SERVICE_URL=http://localhost:5000
AWS_REGION=us-east-1
```

### Testing with Moto

See [docs/moto-s3-setup.md](docs/moto-s3-setup.md) for complete setup instructions.

**Quick Start:**

1. Install moto: `pip install moto[server]`
2. Start moto server: `moto_server s3 -p 5000`
3. Upload test file using Python script (see docs)
4. Set `USE_S3=true` in `.env`
5. Run application: `dotnet run`

The application will read from the local moto S3 server instead of the file system!

### Architecture

```
┌─────────────────┐
│  S3 Bucket      │ ← EDI files stored in cloud
│  (or Moto)      │
└────────┬────────┘
         │ HTTPS/HTTP
         ↓
┌─────────────────┐
│   S3Service     │ ← Downloads files asynchronously
│  (AWS SDK)      │
└────────┬────────┘
         │
         ↓
┌─────────────────┐
│ EdiParserService│ ← Parses stream async
│  (EdiFabric)    │
└────────┬────────┘
         │
         ↓
┌─────────────────┐
│  SQL Server     │
└─────────────────┘
```

---

## Phase 3: SNIP Validation ✅ Implemented

The application now validates EDI files against SNIP (Strategic National Implementation Process) standards before processing.

### What is SNIP?

SNIP is the industry standard for validating EDI healthcare transactions. It ensures:
- Required segments are present
- Data types are correct
- Relationships between segments are valid
- Codes are from approved code sets

### Current Implementation

Basic validation checking for required EDI segments:

```csharp
private bool ValidateClaim(TS837P claim837)
{
    // Check required segments
    - Loop2000A (Provider) exists
    - ST (Transaction Set Header) exists  
    - BHT (Beginning of Hierarchical Transaction) exists
    
    // If any missing, reject the claim
}
```

### Console Output

**Valid EDI File:**
```
Running SNIP validation (Basic)...
✓ SNIP Validation PASSED - Required segments present
Processing 837P claim...
```

**Invalid EDI File:**
```
Running SNIP validation (Basic)...
⚠ SNIP Validation FAILED:
  - Missing Provider Loop (2000A) - Required by SNIP
  - Missing BHT segment - Required by SNIP
⚠ Skipping invalid claim due to SNIP validation failures
```

### Future Enhancement

For production, implement full EdiFabric validation:
- All 7 SNIP levels
- Code set validation
- Date logic validation
- Balancing validation
- Implementation guide compliance

See: https://support.edifabric.com/hc/en-us/articles/360000361352

---

## All Phases Complete ✅

| Phase | Status | Description |
|-------|--------|-------------|
| **Phase 1** | ✅ Complete | Core EDI parsing, database storage, unit tests |
| **Phase 2** | ✅ Complete | S3 integration with moto testing |
| **Phase 3** | ✅ Complete | SNIP validation for data quality |

## Author

**Tom Stickel**  
EDI 837 Ingestion POC - 2025

## License

Internal VA project - Not for public distribution
