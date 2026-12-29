using AngleSharp;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Viewer.Components.ShiftEntityForm;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.TypeAuth.Core;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListTests : ShiftBlazorTestContext
{
    [Fact]
    public void ShouldRenderComponent()
    {
        Render<ShiftListTestLocalData>();
    }

    [Fact]
    public void ShouldThrowExceptionIfActionAndValueAreNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
        {
            Render<ShiftList<SampleDTO>>();
        });
    }

    [Fact]
    public void ShouldShowErrorSnackbarWhenBadUrl()
    {
        var cut = Render<ShiftListTestHttpError>();

        cut.WaitForAssertion(() =>
            Assert.Equal(Severity.Error, cut.FindComponent<MudAlert>().Instance.Severity));
    }

    [Fact]
    public void ShouldRenderRowsPerPageCorrectly()
    {
        var cut = Render<ShiftListTestLocalData>();

        var grid = cut.FindComponent<MudDataGrid<User>>();

        cut.WaitForAssertion(() =>
        {
            var rows = grid.FindAll(".mud-table-body .mud-table-row");
            Assert.Equal(grid.Instance.RowsPerPage, rows.Count());
        });
    }

    [Fact]
    public void ShouldRenderTitleCorrectly()
    {
        //get a random string
        var title = Guid.NewGuid().ToString();

        var cut = Render<ShiftListTestLocalData>(parameters => parameters
            .Add(p => p.Title, title)
        );

        Assert.Contains(title, cut.Markup);
        //TODO: check page title?
    }

    [Fact]
    public void ShouldRenderPagingByDefault()
    {
        var cut = Render<ShiftListTest1>();
        var grid = cut.FindComponent<ShiftList<User>>();
        Assert.True(cut.HasComponent<MudDataGridPager<User>>());
        Assert.False(grid.Instance.DisablePagination);
    }

    [Fact]
    public void ShouldBeAbleToSetDataGridPageSize()
    {
        var pageSize = 22;

        var cut = Render<ShiftListTest2>(parameters => parameters
            .Add(p => p.PageSize, pageSize)
        );

        var grid = cut.FindComponent<MudDataGrid<User>>();
        Assert.Equal(pageSize, grid.Instance.RowsPerPage);
    }

    /// <summary>
    /// The ID column is on by default (it doubles as the open-item button when a ComponentType is
    /// set) and goes away only when ShowIDColumn is switched off.
    /// </summary>
    [Fact]
    public void ShouldShowIDColumnByDefault()
    {
        var comp = Render<ShiftListTest1>();

        var comp2 = Render<ShiftListTest2>(parameters => parameters
            .Add(p => p.ShowIDColumn, false)
        );

        var cols1 = comp.FindComponent<MudDataGrid<User>>().Instance.RenderedColumns;
        var cols2 = comp2.FindComponent<MudDataGrid<User>>().Instance.RenderedColumns;

        Assert.NotNull(cols1.FirstOrDefault(x => x.PropertyName == nameof(User.ID)));
        Assert.Null(cols2.FirstOrDefault(x => x.PropertyName == nameof(User.ID)));
    }

    [Fact]
    public void ShouldNotRenderActionColumn()
    {
        // Should not render Actions column when ComponentType is not set
        var comp = Render<ShiftListTest1>();
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        var cols = grid.RenderedColumns.Where(x => x.Title == "Actions");
        Assert.Empty(cols);
    }

    [Fact]
    public void ShouldRenderOrHideActionColumn2()
    {
        // The Actions column is opt-in: it renders when a ComponentType is set AND
        // DisableActionColumn (true by default, the ID column opens the item) is switched off.
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableActionColumn, false)
        );
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        var cols = grid.RenderedColumns.Where(x => x.Title == "Actions");
        Assert.Single(cols);
    }

    [Fact]
    public void ShouldRenderOrHideActionColumn3()
    {
        // Should not render Actions column when DisableActionColumn is true
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableActionColumn, true)
        );
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;
        var cols = grid.RenderedColumns.Where(x => x.Title == "Actions");
        Assert.Empty(cols);
    }

    [Fact]
    public void ShouldNotRenderExportButton()
    {
        var comp = Render<ShiftListTest1>();

        var tooltip = comp.FindComponents<MudTooltip>().FirstOrDefault(x => x.Instance.Text.Contains("Export"));
        Assert.Null(tooltip);
    }

    /// <summary>
    /// Export is gated by TypeAuth's DataGridExport action. The test context registers TypeAuth
    /// without granting anything (see ShouldNotRenderExportButtonWithoutAccess), so this covers
    /// the other side: an app that does not use TypeAuth at all gets the button whenever
    /// EnableExport is set.
    /// </summary>
    [Fact]
    public void ShouldRenderExportButton()
    {
        Services.RemoveAll<ITypeAuthService>();

        Assert.Contains(OpenMoreMenu(), x => x.Contains("Export"));
    }

    [Fact]
    public void ShouldNotRenderExportButtonWithoutAccess()
    {
        var items = OpenMoreMenu();

        Assert.NotEmpty(items);
        Assert.DoesNotContain(items, x => x.Contains("Export"));
    }

    private List<string> OpenMoreMenu()
    {
        var popovers = Render<MudPopoverProvider>();
        var comp = Render<ShiftListTestExport>();

        comp.Find(".menu-items .shift-list-more button").Click();

        popovers.WaitForAssertion(() => Assert.NotEmpty(popovers.FindAll(".mud-menu-item")));
        return popovers.FindAll(".mud-menu-item").Select(x => x.TextContent).ToList();
    }

    [Fact]
    public void ShouldAddNativeTitleToEveryCell()
    {
        var users = User.GenerateData(20, 20, false);
        var cut = Render<ShiftListTestExtendedColumns>(parameters => parameters
            .Add(p => p.Users, users)
        );

        // Every PropertyColumnExtended cell carries its full text as a native HTML title
        // (browser tooltip), unconditionally — not only when the cell truncates.
        cut.WaitForAssertion(() =>
        {
            var titledSpans = cut.FindAll(".mud-table-body .mud-table-cell span[title]");
            Assert.NotEmpty(titledSpans);
            Assert.Contains(titledSpans, x => x.GetAttribute("title") == users[0].Name);
        });
    }

    [Fact]
    public void ShouldEnableVirtualizationAndKeepPaging()
    {
        var comp = Render<ShiftListTestVirtualization>(parameters => parameters.Add(p => p.EnableVirtualization, true));

        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        // Virtualization is render-only: it virtualizes the current page's rows and must not disable paging.
        Assert.True(grid.Virtualize);
        Assert.True(comp.HasComponent<MudDataGridPager<User>>(), "MudDataGridPager not found");
    }

    [Fact]
    public void ShouldAutoVirtualizeAtLargePageSizes()
    {
        // Large pages must virtualize even without the explicit flag — hundreds of full rows freeze
        // the UI on load and lag every layout change. A viewport-height fallback is applied because
        // virtualization requires a fixed height.
        var comp = Render<ShiftListTest2>(parameters => parameters
            .Add(p => p.PageSize, 100)
        );

        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;
        Assert.True(grid.Virtualize);
        Assert.False(string.IsNullOrEmpty(grid.Height));
    }

    [Fact]
    public void ShouldNotAutoVirtualizeAtSmallPageSizes()
    {
        var comp = Render<ShiftListTest2>(parameters => parameters
            .Add(p => p.PageSize, 25)
        );

        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;
        Assert.False(grid.Virtualize);
        Assert.True(string.IsNullOrEmpty(grid.Height));
    }

    [Fact]
    public void ShouldNotRenderAddButton()
    {
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableAdd, true)
        );

        var instance = comp.FindComponent<ShiftList<User>>().Instance;

        Assert.False(instance.RenderAddButton);

        var tooltips = comp.FindComponents<MudTooltip>();

        Assert.Null(tooltips.FirstOrDefault(x => x.Instance.Text.Equals("Add")));
    }

    [Fact]
    public void ShouldDisableDataGridPaging()
    {
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisablePagination, true)
        );

        Assert.False(comp.HasComponent<MudDataGridPager<User>>(), "Found MudDataGridPager");
    }

    [Fact]
    public void ShouldDisableDataGridSorting()
    {
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableSorting, true)
        );
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        Assert.Equal(SortMode.None, grid.SortMode);
    }

    [Fact]
    public void ShouldDisableDataGridMultiSorting()
    {
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableMultiSorting, true)
        );
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        Assert.Equal(SortMode.Single, grid.SortMode);
    }

    [Fact]
    public void ShouldDisableDataGridFilters()
    {
        var comp = Render<ShiftListTestDisableFeatures>(parameters => parameters
            .Add(p => p.DisableFilters, true)
        );
        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        Assert.False(grid.Filterable);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShouldOnlySelectRowsWhenSelectionIsEnabled(bool enabled)
    {
        var comp = Render<ShiftList<User>>(parameters => parameters
            .Add(p => p.Values, User.GenerateData(3, 3, false))
            .Add(p => p.EnableSelection, enabled)
        );

        Assert.Equal(enabled, comp.FindComponent<MudDataGrid<User>>().Instance.MultiSelection);
        Assert.Equal(enabled, comp.FindAll("input[type=checkbox]").Count > 0);
    }

    [Fact]
    public void ShouldAddColumnsToDataGrid()
    {
        var comp = Render<ShiftListTestCustomColumns>();

        var titles = comp.FindComponent<MudDataGrid<User>>().Instance.RenderedColumns.Select(x => x.Title);

        Assert.Contains("Email Providor", titles);
    }

    [Fact]
    public void ShouldAddElementsToToolbar()
    {
        var text = Guid.NewGuid();

        var comp = Render<ShiftListTestCustomToolbar>(parameters => parameters
            .Add(p => p.ToolbarStartTemplate, $"<span>{text}</span>")
        );

        var toolbar = comp.Find(".shift-toolbar-header");

        Assert.Contains($"<span>{text}</span>", toolbar.ToHtml());
    }

    [Fact]
    public void ShouldAddTheFilterOfThePageToTheRequest()
    {
        var comp = Render<ShiftListTestFilteredResult>();
        var list = comp.FindComponent<ShiftList<User>>().Instance;

        comp.WaitForAssertion(() => Assert.Contains("contains(Email,'yahoo.com')", Filter(list)));
    }

    private static string Filter(ShiftList<User> list) => Uri.UnescapeDataString(list.CurrentUri?.Query ?? "");

    [Fact]
    public void ShouldSetDataGridHeight()
    {
        var height = "300px";
        var comp = Render<ShiftListTestVirtualization>(parameters => parameters
            .Add(p => p.EnableVirtualization, true)
            .Add(p => p.Height, height)
        );

        var grid = comp.FindComponent<MudDataGrid<User>>().Instance;

        // Not the bare "300px" any more: the find bar is laid out outside the grid's height box, so
        // the list deducts it from what it hands MudBlazor and stays the size the programmer asked
        // for overall. Set DisableFind and the value passes through untouched — see
        // ShiftListFindTests.ShouldLeaveTheGridHeightAloneWithoutAFindBar.
        Assert.Equal($"calc({height} - var(--shift-list-find-bar-height))", grid.Height);
    }

    [Fact]
    public void ShouldEmbededInsideForm()
    {
        // The viewer component is a ShiftEntityForm with a ShiftList in its body; the form's own
        // cascading values are what mark the list as embedded, no outer form is needed.
        MockHttp.When(HttpMethod.Get, BaseUrl + "/User/1")
            .RespondJson(new ShiftEntityResponse<User> { Entity = new User { ID = "1", Name = "Sample" } });

        var comp = Render<ShiftEntityFormTestWithList>();

        comp.WaitForAssertion(() => Assert.True(comp.FindComponent<ShiftList<User>>().Instance.IsEmbed));
    }

    private async Task<ShiftList<User>> FilterDeleted(params bool?[] choices)
    {
        var comp = Render<ShiftListTestFilteredResult>();
        var list = comp.FindComponent<ShiftList<User>>();
        list.WaitForState(() => list.Instance.CurrentUri != null);

        foreach (var choice in choices)
            await list.InvokeAsync(() => list.Instance.FilterDeleted(choice));

        return list.Instance;
    }

    [Theory]
    [InlineData(false, "IsDeleted eq false")]
    [InlineData(true, "IsDeleted eq true")]
    [InlineData(null, "IsDeleted eq true or IsDeleted eq false")]
    public async Task ShouldCreateCorrectDeleteQuery(bool? deleted, string filter)
    {
        var list = await FilterDeleted(deleted);

        Assert.Contains($"({filter})", Filter(list));
    }

    // Only the last choice counts, however many times the user changes it.
    [Fact]
    public async Task ShouldNotStackDeleteFilters()
    {
        var list = await FilterDeleted(false, true, true, null, false);

        Assert.Equal(2, Filter(list).Split("IsDeleted").Length);
        Assert.Contains("IsDeleted eq false", Filter(list));
    }

    [Fact]
    public async Task ShouldCombineDeleteFiltersButKeepOriginal()
    {
        var list = await FilterDeleted(true);

        Assert.Contains("contains(Email,'yahoo.com')", Filter(list));
        Assert.Contains(" and ", Filter(list));
        Assert.Contains("IsDeleted eq true", Filter(list));
    }

    [Fact]
    public void ShouldOfferThePageSizesOfTheApp()
    {
        IRenderedComponent<ShiftList<User>> List(int? pageSize, params int[] sizes) => Render<ShiftList<User>>(parameters => parameters
            .Add(p => p.Values, User.GenerateData(3, 3, false))
            .Add(p => p.PageSizeOptions, sizes)
            .Add(p => p.PageSize, pageSize)
        );

        Assert.Equal([20, 40], List(null, 40, 20).Instance.PageSizes);
        Assert.Equal(20, List(null, 40, 20).Instance.SelectedPageSize);
        Assert.Equal([20, 25, 40], List(25, 40, 20).Instance.PageSizes);
        Assert.Equal(25, List(25, 40, 20).Instance.SelectedPageSize);
        Assert.Equal([5, 10, 50, 100, 250, 500, 1000], List(null).Instance.PageSizes);
    }

    [Fact]
    public void ShouldKeepTheAppsOwnColumnWithTheTitleActions()
    {
        var comp = Render<ShiftList<User>>(parameters => parameters
            .Add(p => p.Values, User.GenerateData(3, 3, false))
            .Add(p => p.DisableActionColumn, true)
            .Add(p => p.ChildContent, _ => builder =>
            {
                builder.OpenComponent<TemplateColumn<User>>(0);
                builder.AddAttribute(1, nameof(TemplateColumn<User>.Title), "Actions");
                builder.CloseComponent();
            })
        );
        comp.Render(parameters => parameters.Add(p => p.DisableActionColumn, true));

        Assert.Contains(comp.FindComponent<MudDataGrid<User>>().Instance.RenderedColumns, x => x.Title == "Actions");
    }
}
