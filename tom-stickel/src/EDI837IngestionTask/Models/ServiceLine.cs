namespace EDI837IngestionTask.Models;

public class ServiceLine
{
    public int Id { get; set; }
    
    public string ProcedureCode { get; set; } = string.Empty;
    public decimal ChargeAmount { get; set; }
    public DateTime ServiceDate { get; set; }
    public int LineNumber { get; set; }
    
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
}
