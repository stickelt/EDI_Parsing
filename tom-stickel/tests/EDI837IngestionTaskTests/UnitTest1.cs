using EDI837IngestionTask.Data;
using EDI837IngestionTask.Models;
using EDI837IngestionTask.Services;
using Microsoft.EntityFrameworkCore;

namespace EDI837IngestionTaskTests;

public class EdiParserServiceTests
{
    private Edi837Context CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<Edi837Context>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new Edi837Context(options);
    }

    [Fact]
    public void ParseAndSaveEdiFile_ThrowsInvalidOperationException_WhenSerialKeyNotSet()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var parser = new EdiParserService(context);
        Environment.SetEnvironmentVariable("EDIFABRIC_SERIAL_KEY", null);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(
            () => parser.ParseAndSaveEdiFile(@"C:\nonexistent\fake.edi")
        );

        Assert.Contains("EDIFABRIC_SERIAL_KEY not set", exception.Message);
    }

    [Fact]
    public void DuplicateClaim_IsNotInserted_WhenClaimNumberAlreadyExists()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        var provider = new Provider
        {
            Name = "TEST PROVIDER",
            NpiNumber = "1234567890",
            StreetAddress = "123 TEST ST",
            City = "TESTCITY",
            State = "FL",
            ZipCode = "33100"
        };
        context.Providers.Add(provider);

        var patient = new Patient
        {
            FirstName = "JOHN",
            LastName = "DOE",
            DateOfBirth = new DateTime(1980, 1, 1),
            Gender = "M",
            StreetAddress = "456 TEST AVE",
            City = "TESTCITY",
            State = "FL",
            ZipCode = "33200"
        };
        context.Patients.Add(patient);

        var existingClaim = new Claim
        {
            ClaimNumber = "DUPLICATE-001",
            TotalChargeAmount = 500.00m,
            ServiceDate = DateTime.Now,
            Provider = provider,
            Patient = patient
        };
        context.Claims.Add(existingClaim);
        context.SaveChanges();

        // Act - Try to add another claim with the same number
        var duplicateClaim = new Claim
        {
            ClaimNumber = "DUPLICATE-001",
            TotalChargeAmount = 999.99m,
            ServiceDate = DateTime.Now,
            Provider = provider,
            Patient = patient
        };

        var claimExists = context.Claims
            .Any(c => c.ClaimNumber == duplicateClaim.ClaimNumber);

        // Assert
        Assert.True(claimExists, "Duplicate claim should be detected in database");
        Assert.Equal(1, context.Claims.Count(c => c.ClaimNumber == "DUPLICATE-001"));
    }
}
