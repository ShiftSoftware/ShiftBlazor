using Bogus;
using ShiftSoftware.ShiftEntity.Model.Dtos;
using System.ComponentModel;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

// One row of the density list page. It has as many columns as a wide dashboard list,
// so the page shows how many rows and columns fit at each density level.
public class DensityRow : ShiftEntityListDTO
{
    public override string? ID { get; set; }
    public string? Vin { get; set; }
    public string? Customer { get; set; }
    public string? Phone { get; set; }
    public string? Branch { get; set; }
    public string? Model { get; set; }
    public DensityRowStatus Status { get; set; }
    public DateTime DeliveryDate { get; set; }
    public int Mileage { get; set; }
    public bool Warranty { get; set; }
    public List<string> Tags { get; set; } = [];

    // The same seed gives the same rows every time, so two density levels can be compared row by row.
    public static List<DensityRow> Generate(int count)
    {
        var tags = new[] { "VIP", "Fleet", "Follow-up", "Recall", "New customer" };

        var rows = new Faker<DensityRow>()
            .UseSeed(7)
            .RuleFor(x => x.ID, f => f.Random.Replace("#####"))
            .RuleFor(x => x.Vin, f => f.Vehicle.Vin())
            .RuleFor(x => x.Customer, f => f.Name.FullName())
            .RuleFor(x => x.Phone, f => f.Phone.PhoneNumber("07## ### ####"))
            .RuleFor(x => x.Branch, f => f.PickRandom("Erbil", "Baghdad", "Basra", "Sulaymaniyah", "Duhok"))
            .RuleFor(x => x.Model, f => f.Vehicle.Model())
            .RuleFor(x => x.Status, f => f.PickRandom<DensityRowStatus>())
            .RuleFor(x => x.DeliveryDate, f => f.Date.Past(2))
            .RuleFor(x => x.Mileage, f => f.Random.Int(0, 250_000))
            .RuleFor(x => x.Warranty, f => f.Random.Bool())
            .RuleFor(x => x.Tags, f => f.PickRandom(tags, f.Random.Int(0, 4)).ToList())
            .Generate(count);

        // Rows 2 to 4 have names in Arabic, Kurdish and Russian, so the page shows those scripts in both directions.
        string[] names = ["علي حسن محمد", "ئاراس محەمەد کەریم", "Анна Сергеевна Иванова"];
        for (var i = 0; i < names.Length && i + 1 < rows.Count; i++)
            rows[i + 1].Customer = names[i];

        return rows;
    }
}

public enum DensityRowStatus
{
    [Description("New")]
    New = 1,
    [Description("In service")]
    InService,
    [Description("Waiting for parts")]
    WaitingForParts,
    [Description("Delivered")]
    Delivered,
}
