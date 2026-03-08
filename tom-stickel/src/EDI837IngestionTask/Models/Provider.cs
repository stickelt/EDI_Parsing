namespace EDI837IngestionTask.Models;

public class Provider
{
    public int Id { get; set; }
    
    public string Name { get; set; } = string.Empty;
    public string NpiNumber { get; set; } = string.Empty;
    
    public string StreetAddress { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    
    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}
