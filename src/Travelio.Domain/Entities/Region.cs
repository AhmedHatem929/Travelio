namespace Travelio.Domain.Entities;

public class Region
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public bool IsActiveInMvp { get; set; } = true;

    public ICollection<Destination> Destinations { get; set; } = new List<Destination>();
    public ICollection<ActivityExperience> Activities { get; set; } = new List<ActivityExperience>();
    public ICollection<SouvenirShop> SouvenirShops { get; set; } = new List<SouvenirShop>();
    public ICollection<Provider> Providers { get; set; } = new List<Provider>();
}
