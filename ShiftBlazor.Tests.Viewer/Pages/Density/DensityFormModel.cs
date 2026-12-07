using System.ComponentModel;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

// The sample form on the density form page has 14 fields, like the form the density plan measured.
public class DensityFormModel
{
    public string? Customer { get; set; } = "Samson Bailey";
    public string? Phone { get; set; } = "0750 143 0004";
    public string? Email { get; set; } = "samson@example.com";
    public string? Vin { get; set; } = "O1YUUDXG4VKS40180";
    public string? Branch { get; set; } = "Erbil";
    public string? Model { get; set; } = "Beetle";
    public DensityRowStatus Status { get; set; } = DensityRowStatus.InService;
    public int Mileage { get; set; } = 41_009;
    public DateTime? DeliveryDate { get; set; } = new DateTime(2026, 9, 17);
    public TimeSpan? DeliveryTime { get; set; } = new TimeSpan(10, 30, 0);
    public bool Warranty { get; set; } = true;
    public bool NotifyCustomer { get; set; }
    public DensityFormPriority Priority { get; set; } = DensityFormPriority.Normal;
    public string? Notes { get; set; } = "The customer asked for a call before the delivery.";
}

public enum DensityFormPriority
{
    [Description("Low")]
    Low,
    [Description("Normal")]
    Normal,
    [Description("High")]
    High,
}
