using Bogus;
using Bogus.Bson;
using Bogus.DataSets;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.ShiftEntity.Model.Dtos;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors();

var app = builder.Build();

var usersList = User.GenerateData();
var revisionList = RevisionObj.GenerateData(12, 20);
var testItemList = TestItem.GenerateData(5, 10);
var formSamples = new Dictionary<string, FormSample>
{
    ["1"] = new() { ID = "1", Name = "Sara", City = "Erbil", Notes = "Acknowledge works on this record" },
    ["2"] = new() { ID = "2", Name = "Omar", City = "Baghdad", Notes = "Acknowledge always fails on this record" },
};
var acknowledged = new HashSet<string>();

app.MapGet("/", () => "Hello World!");

app.MapGet("/api/TestItem", () =>
{
    return new ODataDTO<TestItem>
    {
        Count = testItemList.Count,
        Value = testItemList,
    };
});

app.MapGet("/api/Users", ([FromQuery(Name = "$top")] int? top,
                          [FromQuery(Name = "$skip")] int? skip,
                          [FromQuery(Name = "$count")] bool? count,
                          [FromQuery(Name = "$filter")] string? filter) =>
{
    var value = usersList.AsEnumerable();
    var itemCount = usersList.Count;

    switch (filter)
    {
        case "IsDeleted eq true":
            value = value.Where(x => x.IsDeleted == true);
            break;
        case "IsDeleted eq true or IsDeleted eq false":
            break;
        default:
            value = value.Where(x => x.IsDeleted == false);
            break;
    }

    if (filter?.Contains("endswith(Email,'yahoo.com')") == true)
    {
        value = value.Where(x => x.Email.EndsWith("yahoo.com"));
    }

    itemCount = value.Count();
    if (skip != null) value = value.Skip(skip.Value);
    if (top != null) value = value.Take(top.Value);

    return new ODataDTO<User>
    {
        Count = itemCount,
        Value = value.ToList(),
    };
});

app.MapGet("/api/User/{id}", (string? id) =>
{
    User? user = null;
    if (!string.IsNullOrWhiteSpace(id))
    {
        user = usersList.Find(x => x.ID == id) ?? usersList.First();
    }
    return new ShiftEntityResponse<User> { Entity = user};
});

app.MapGet("/api/User/{id}/revisions", (string? id,
                                        [FromQuery(Name = "$top")] int? top,
                                        [FromQuery(Name = "$skip")] int? skip) =>
{
    var value = revisionList.AsEnumerable();
    var itemCount = revisionList.Count;

    if (skip != null) value = value.Skip(skip.Value);
    if (top != null) value = value.Take(top.Value);

    return new ODataDTO<RevisionObj>
    {
        Count = itemCount,
        Value = value.ToList(),
    };
});

app.MapGet("/odata/IdentityPublicUser", ([FromQuery(Name = "$filter")] string filter) =>
{
    var values = Regex.Matches(filter, "'([0-9]{4})'").Select(x => new SystemUser
    {
        ID = x.Groups[1].Value,
        Name = $"User {x.Groups[1].Value}",
    });

    return new ODataDTO<SystemUser>
    {
        Count = values.Count(),
        Value = values.ToList(),
    };
});

// The record of the viewer's "/form-fixes" page. Two names have a special meaning when they are saved:
// "message" is saved and answered with a message, "fail" is refused.
app.MapGet("/api/FormSample/{id}", (string id) =>
    formSamples.TryGetValue(id, out var item) ? Results.Ok(FormAnswer(item)) : Results.NotFound(FormAnswer(null, "This record does not exist")));

app.MapPost("/api/FormSample", async (FormSample item) =>
{
    await Task.Delay(500);
    item.ID = (formSamples.Count + 1).ToString();
    return SaveForm(item);
});

app.MapPut("/api/FormSample/{id}", async (string id, FormSample item) =>
{
    await Task.Delay(500);
    item.ID = id;
    return SaveForm(item);
});

app.MapDelete("/api/FormSample/{id}", async (string id) =>
{
    await Task.Delay(500);
    formSamples[id].IsDeleted = true;
    return FormAnswer(formSamples[id]);
});

app.MapGet("/api/FormSample/{id}/attention", (string id) => id is "1" or "2" && !acknowledged.Contains(id)
    ? new object[] { new { Source = "Test API", Category = "Check", Reason = "The city looks wrong", Severity = 1, RaisedAt = DateTimeOffset.UtcNow } }
    : []);

app.MapPost("/api/FormSample/{id}/attention/clear", (string id) =>
{
    if (id == "2")
        return Results.StatusCode(500);

    acknowledged.Add(id);
    return Results.Ok(new { });
});

IResult SaveForm(FormSample item)
{
    if (item.Name == "fail")
        return Results.BadRequest(FormAnswer(null, "The server refused this record"));

    formSamples[item.ID!] = item;
    return Results.Ok(FormAnswer(item, item.Name == "message" ? "Saved. Please also check the city" : null));
}

static ShiftEntityResponse<FormSample> FormAnswer(FormSample? item, string? message = null) => new()
{
    Entity = item,
    Message = message == null ? null : new Message { Title = message },
};

app.UseCors(x => x.WithOrigins("*").AllowAnyMethod().AllowAnyHeader());
app.Run();
