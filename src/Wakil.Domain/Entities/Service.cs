namespace Wakil.Domain.Entities;

// A priced service the business offers. The agent answers price questions from this
// catalog (not from document search), so the answer is always correct in both languages
// and changes when the business edits the catalog in the dashboard.
public class Service
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public decimal PriceEgp { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
