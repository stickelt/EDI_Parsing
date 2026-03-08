namespace EDI837IngestionTask.Models;

public class Claim
{
    public int Id { get; set; }
    
    public string ClaimNumber { get; set; } = string.Empty;
    public decimal TotalChargeAmount { get; set; }
    public DateTime ServiceDate { get; set; }
    
    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    
    public int ProviderId { get; set; }
    public Provider Provider { get; set; } = null!;
    
    public ICollection<ServiceLine> ServiceLines { get; set; } = new List<ServiceLine>();
}
