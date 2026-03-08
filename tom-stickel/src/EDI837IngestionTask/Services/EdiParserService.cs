using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Framework.Readers;
using EdiFabric.Templates.Hipaa5010;
using EdiFabric.Core.Model.Edi;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EDI837IngestionTask.Data;
using EDI837IngestionTask.Models;

namespace EDI837IngestionTask.Services;

public class EdiParserService
{
    private readonly Edi837Context _context;

    public EdiParserService(Edi837Context context)
    {
        _context = context;
    }

    public void ParseAndSaveEdiFile(string filePath)
    {
        var serialKey = Environment.GetEnvironmentVariable("EDIFABRIC_SERIAL_KEY");
        if (string.IsNullOrWhiteSpace(serialKey))
        {
            throw new InvalidOperationException("EDIFABRIC_SERIAL_KEY not set in .env file. Get a trial key from https://www.edifabric.com/trial.html");
        }
        
        EdiFabric.SerialKey.Set(serialKey);
        
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"EDI file not found: {filePath}");
        }

        using var stream = File.OpenRead(filePath);
        ParseStream(stream);

        Console.WriteLine("EDI file parsed and data saved successfully.");
    }

    public async Task ParseAndSaveEdiFileAsync(Stream stream)
    {
        var serialKey = Environment.GetEnvironmentVariable("EDIFABRIC_SERIAL_KEY");
        if (string.IsNullOrWhiteSpace(serialKey))
        {
            throw new InvalidOperationException("EDIFABRIC_SERIAL_KEY not set in .env file. Get a trial key from https://www.edifabric.com/trial.html");
        }
        
        EdiFabric.SerialKey.Set(serialKey);
        
        await Task.Run(() => ParseStream(stream));

        Console.WriteLine("EDI file parsed and data saved successfully.");
    }

    private void ParseStream(Stream stream)
    {
        using var reader = new X12Reader(stream, "EdiFabric.Templates.Hipaa");

        while (reader.Read())
        {
            var item = reader.Item;
            if (item == null) continue;

            if (item is TS837P claim837)
            {
                if (ValidateClaim(claim837))
                {
                    ProcessClaim(claim837);
                }
            }
        }
    }

    private void ProcessClaim(TS837P claim837)
    {
        Console.WriteLine("\nProcessing 837P claim...");

        // Provider NPI is segment code NM1*85 , 9th field  
        // e.g  NM1*85*2*BEN KILDARE SERVICE*****XX*9876543210~   
        // NM1 is segment ID, 85 is the Field 01 Entity Code (85 = Billing Provider), 
        // Field 02 is the Entity Type  ( 2 = Organazation) , Field 03 is the Provider Name,
        // Field 09 is the NPI number (9876543210 in example)

        var providerNpi = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.NM1_BillingProviderName?.ResponseContactIdentifier_09)
            .FirstOrDefault(npi => !string.IsNullOrWhiteSpace(npi));

        var providerName = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.NM1_BillingProviderName?.ResponseContactLastorOrganizationName_03)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));

        var providerAddress = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.N3_BillingProviderAddress?.ResponseContactAddressLine_01)
            .FirstOrDefault(addr => !string.IsNullOrWhiteSpace(addr));

        var providerCity = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.N4_BillingProviderCity_State_ZIPCode?.AdditionalPatientInformationContactCityName_01)
            .FirstOrDefault(city => !string.IsNullOrWhiteSpace(city));

        var providerState = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.N4_BillingProviderCity_State_ZIPCode?.AdditionalPatientInformationContactStateCode_02)
            .FirstOrDefault(state => !string.IsNullOrWhiteSpace(state));

        var providerZip = claim837.Loop2000A?
            .Select(a => a.AllNM1?.Loop2010AA?.N4_BillingProviderCity_State_ZIPCode?.AdditionalPatientInformationContactPostalZoneorZIPCode_03)
            .FirstOrDefault(zip => !string.IsNullOrWhiteSpace(zip));

        if (string.IsNullOrWhiteSpace(providerNpi))
        {
            Console.WriteLine("Skipping - No provider NPI found in EDI file");
            return;
        }

        var subscriberLoop = claim837.Loop2000A?.FirstOrDefault()?.Loop2000B?.FirstOrDefault();
        var subscriberName = subscriberLoop?.AllNM1?.Loop2010BA?.NM1_SubscriberName;
        
        var patientLoop = subscriberLoop?.Loop2000C?.FirstOrDefault();
        var claimInfo = patientLoop?.Loop2300?.FirstOrDefault();
        if (claimInfo == null)
        {
            Console.WriteLine("Skipping - No claim information found in EDI file");
            return;
        }

        var claimNumber = claimInfo.CLM_ClaimInformation?.PatientControlNumber_01;
        var claimAmount = claimInfo.CLM_ClaimInformation?.TotalClaimChargeAmount_02;

        if (string.IsNullOrWhiteSpace(claimNumber))
        {
            Console.WriteLine("Skipping - No claim number found");
            return;
        }

        var existingClaim = _context.Claims
            .FirstOrDefault(c => c.ClaimNumber == claimNumber);

        if (existingClaim != null)
        {
            Console.WriteLine($"Duplicate detected - Claim #{claimNumber} already exists in database");
            Console.WriteLine("Skipping to prevent duplicate insertion");
            return;
        }

        var existingProvider = _context.Providers
            .FirstOrDefault(p => p.NpiNumber == providerNpi);

        Provider provider;
        if (existingProvider != null)
        {
            Console.WriteLine($"Provider with NPI {providerNpi} already exists - reusing existing record");
            provider = existingProvider;
        }
        else
        {
            provider = new Provider
            {
                Name = providerName ?? "Unknown Provider",
                NpiNumber = providerNpi,
                StreetAddress = providerAddress ?? "",
                City = providerCity ?? "",
                State = providerState ?? "",
                ZipCode = providerZip ?? ""
            };
            _context.Providers.Add(provider);
        }

        var patient = new Patient
        {
            FirstName = subscriberName?.ResponseContactFirstName_04 ?? "Unknown",
            LastName = subscriberName?.ResponseContactLastorOrganizationName_03 ?? "Patient",
            DateOfBirth = DateTime.MinValue,
            Gender = "U",
            StreetAddress = "",
            City = "",
            State = "",
            ZipCode = ""
        };
        _context.Patients.Add(patient);

        var claim = new Claim
        {
            ClaimNumber = claimNumber,
            TotalChargeAmount = decimal.TryParse(claimAmount, out var amount) ? amount : 0,
            ServiceDate = DateTime.Now,
            Provider = provider,
            Patient = patient
        };

        if (claimInfo.Loop2400 != null && claimInfo.Loop2400.Count > 0)
        {
            int lineNumber = 1;
            foreach (var svcLine in claimInfo.Loop2400)
            {
                var sv1 = svcLine.SV1_ProfessionalService;

                var procedureCode = sv1?.CompositeMedicalProcedureIdentifier_01?.ProcedureCode_02 ?? "Unknown";
                var lineAmount = sv1?.LineItemChargeAmount_02;

                var serviceLine = new ServiceLine
                {
                    ProcedureCode = procedureCode,
                    ChargeAmount = decimal.TryParse(lineAmount, out var svcAmt) ? svcAmt : 0,
                    ServiceDate = DateTime.Now,
                    LineNumber = lineNumber++,
                    Claim = claim
                };
                claim.ServiceLines.Add(serviceLine);
            }
        }

        _context.Claims.Add(claim);
        _context.SaveChanges();

        Console.WriteLine($"Extracted from EDI: Provider: {provider.Name} (NPI: {provider.NpiNumber})");
        Console.WriteLine($"Extracted from EDI: Patient: {patient.FirstName} {patient.LastName} (DOB: {patient.DateOfBirth:MM/dd/yyyy})");
        Console.WriteLine($"Extracted from EDI: Claim #{claim.ClaimNumber} - Total: ${claim.TotalChargeAmount}");
        Console.WriteLine($"Extracted from EDI: {claim.ServiceLines.Count} service lines");
        Console.WriteLine("All data committed to database");
    }

    private DateTime? ParseDate(string dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString)) return null;
        
        if (dateString.Length == 8 && DateTime.TryParseExact(dateString, "yyyyMMdd", null, 
            System.Globalization.DateTimeStyles.None, out var date))
        {
            return date;
        }
        
        return null;
    }

    private bool ValidateClaim(TS837P claim837)
    {
        Console.WriteLine("Running SNIP validation (Basic)...");
        
        // Phase 3: SNIP Validation - Basic implementation
        // In production, use EdiFabric's full validation suite
        
        // Basic validation checks
        bool hasErrors = false;
        var validationErrors = new List<string>();
        
        // Check required segments exist
        if (claim837.Loop2000A == null || !claim837.Loop2000A.Any())
        {
            validationErrors.Add("Missing Provider Loop (2000A) - Required by SNIP");
            hasErrors = true;
        }
        
        if (claim837.ST == null)
        {
            validationErrors.Add("Missing Transaction Set Header (ST) - Required by SNIP");
            hasErrors = true;
        }
        
        if (claim837.BHT_BeginningOfHierarchicalTransaction == null)
        {
            validationErrors.Add("Missing BHT segment - Required by SNIP");
            hasErrors = true;
        }
        
        if (hasErrors)
        {
            Console.WriteLine("SNIP Validation FAILED:");
            foreach (var error in validationErrors)
            {
                Console.WriteLine($"  - {error}");
            }
            Console.WriteLine("Skipping invalid claim due to SNIP validation failures");
            return false;
        }
        
        Console.WriteLine("SNIP Validation PASSED - Required segments present");
        return true;
    }
}
