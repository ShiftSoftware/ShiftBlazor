using System.Net;
using System.Net.Http.Json;
using ShiftSoftware.ShiftEntity.Model.FileExplorer.Dtos;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

/// <summary>
/// Answers the file explorer's list request for the density demo page, so the page needs no server and no storage
/// account. It answers only requests to <see cref="Host"/>, a made-up address (".invalid" names never exist on the
/// internet), and passes every other request on unchanged.
/// </summary>
public sealed class DensityFileExplorerHandler : DelegatingHandler
{
    public const string Host = "https://density-demo.invalid";

    // Before Items: static fields are set in the order they are written, and Items uses this one.
    private static readonly string[] Extensions = [".pdf", ".xlsx", ".docx", ".png", ".zip"];

    // 300 items: enough to scroll, so the grid's virtual scrolling has to count rows. Folders first, as a real
    // storage listing returns them; the files have several types, so the rows show several icons.
    private static readonly List<FileExplorerItemDTO> Items = Enumerable.Range(1, 300).Select(i => i <= 20
        ? new FileExplorerItemDTO { Name = $"Folder {i:000}", Path = $"Folder {i:000}/", IsFile = false }
        : new FileExplorerItemDTO
        {
            Name = $"Document {i:000}{Extensions[i % Extensions.Length]}",
            Path = $"Document {i:000}{Extensions[i % Extensions.Length]}",
            IsFile = true,
            Size = 1_000L * i * i,
            DateModified = new DateTime(2026, 12, 1, 9, 0, 0).AddHours(-i),
        }).ToList();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri?.GetLeftPart(UriPartial.Path) != $"{Host}/FileExplorer/list")
            return await base.SendAsync(request, cancellationToken);

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new FileExplorerResponseDTO { Path = "", Items = Items }),
        };
    }
}
