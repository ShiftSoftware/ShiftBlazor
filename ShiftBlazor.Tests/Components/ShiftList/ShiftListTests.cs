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
using System.Linq.Expressions;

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

    //[Fact]
    //public void ShouldDisableDataGridSelection()
    //{
    //    var comp = Render<ShiftList<SampleDTO>>(parameters => parameters
    //        .Add(p => p.Action, "/Product")
    //        .Add(p => p.ComponentType, typeof(DummyComponent))
    //        .Add(p => p.DisablePagination, DisablePaging)
    //    );
    //    var grid = comp.FindComponent<SfGrid<SampleDTO>>().Instance;

    //    Assert.False(grid.AllowSelection);
    //}

    //[Fact]
    //public void ShouldAddColumnsToDataGrid()
    //{
    //    var headerText = "This is a header";
    //    var comp = Render<ShiftList<SampleDTO>>(parameters => parameters
    //        .Add(p => p.EntitySet, "/Product")
    //        .Add(p => p.ComponentType, typeof(DummyComponent))
    //        .Add<GridColumn>(p => p.ColumnTemplate, _params => _params.Add(x => x.HeaderText, headerText))
    //        .Add(p => p.DisablePagination, DisablePaging)
    //    );

    //    var grid = comp.FindComponent<SfGrid<SampleDTO>>().Instance;
    //    var customColumn = grid.Columns.FirstOrDefault(x => x.HeaderText.Equals(headerText));
    //    Assert.NotNull(customColumn);
    //}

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

    //[Fact]
    //public void ShouldAddWhereToFilter()
    //{
    //    Expression<Func<User, bool>> WhereFilter = (x) => x.Name.Contains("Be");
    //    var comp = Render<ShiftListTestFilteredResult>(parameters => parameters
    //        .Add(p => p.Where, WhereFilter)
    //    );
    //    var grid = comp.FindComponent<ShiftList<User>>().Instance;
    //    // $filter=contains(Name,'Be')
    //    Assert.Equal(WhereFilter, grid.Where);
    //    Assert.Contains("$filter=contains(Name,'Be')", grid.CurrentUri?.Query);
    //}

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

    //[Fact]
    //public void ShouldCreateCorrectDeleteQuery()
    //{
    //    var comp = Render<ShiftList<SampleDTO>>(parameters => parameters
    //        .Add(p => p.Action, "/Product")
    //        .Add(p => p.DisablePagination, DisablePaging)
    //    );

    //    var shiftList = comp.Instance;

    //    // Show only items that are not deleted
    //    var active = shiftList.CreateDeleteQuery(ShiftList<SampleDTO>.DeleteFilter.Active);
    //    Assert.Single(active.Queries.Where);
    //    var activeWhere = active.Queries.Where.First();
    //    Assert.Equal(nameof(ShiftEntityDTOBase.IsDeleted), activeWhere.Field);
    //    Assert.Equal("equal", activeWhere.Operator);
    //    Assert.False((bool)activeWhere.value);
    //    Assert.False(activeWhere.IsComplex);
    //    Assert.Null(activeWhere.predicates);
    //    Assert.Null(activeWhere.Condition);

    //    // Show only items that are deleted
    //    var deleted = shiftList.CreateDeleteQuery(ShiftList<SampleDTO>.DeleteFilter.Deleted);
    //    Assert.Single(deleted.Queries.Where);
    //    var deletedWhere = deleted.Queries.Where.First();
    //    Assert.Equal(nameof(ShiftEntityDTOBase.IsDeleted), deletedWhere.Field);
    //    Assert.Equal("equal", deletedWhere.Operator);
    //    Assert.True((bool)deletedWhere.value);
    //    Assert.False(activeWhere.IsComplex);
    //    Assert.Null(deletedWhere.predicates);
    //    Assert.Null(deletedWhere.Condition);

    //    // Show all items
    //    var all = shiftList.CreateDeleteQuery(ShiftList<SampleDTO>.DeleteFilter.All);
    //    Assert.Single(all.Queries.Where);
    //    var allWhereGrouping = all.Queries.Where.First();
    //    Assert.Null(allWhereGrouping.Field);
    //    Assert.Null(allWhereGrouping.Operator);
    //    Assert.Null(allWhereGrouping.value);
    //    Assert.True(allWhereGrouping.IsComplex);
    //    Assert.Equal("and", allWhereGrouping.Condition);
    //    Assert.Equal(2, allWhereGrouping.predicates.Count);

    //    // we have an extra always true filter to force syncfusion to create a correct grouped sql (1 or 1)
    //    var allExtraPredicate = allWhereGrouping.predicates.First();
    //    Assert.Equal("1", allExtraPredicate.Field);
    //    Assert.Equal("equal", allExtraPredicate.Operator);
    //    Assert.Equal(1, (int)allExtraPredicate.value);

    //    var allWheres = allWhereGrouping.predicates.ElementAt(1);
    //    Assert.Equal("or", allWheres.Condition);
    //    Assert.Null(allWheres.value);
    //    Assert.Equal(2, allWheres.predicates.Count);

    //    var allActive = allWheres.predicates.First();
    //    var allDeleted = allWheres.predicates.ElementAt(1);
    //    Assert.Equal(nameof(ShiftEntityDTOBase.IsDeleted), allActive.Field);
    //    Assert.Equal("equal", allActive.Operator);
    //    Assert.False((bool)allActive.value);
    //    Assert.Equal(nameof(ShiftEntityDTOBase.IsDeleted), allDeleted.Field);
    //    Assert.Equal("equal", allDeleted.Operator);
    //    Assert.True((bool)allDeleted.value);
    //}

    //// when filtering multiple times, it should add all of them to the query, only the current selected one
    //[Fact]
    //public void ShouldNotStackDeleteFilters()
    //{
    //    var comp = Render<ShiftList<SampleDTO>>(parameters => parameters
    //        .Add(p => p.Action, "/Product")
    //        .Add(p => p.DisablePagination, DisablePaging)
    //    );

    //    var shiftList = comp.Instance;

    //    _ = shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.Active);
    //    _ = shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.Deleted);
    //    _ = shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.Deleted);
    //    _ = shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.All);
    //    _ = shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.Active);

    //    Assert.Single(shiftList.GridQuery!.Queries.Where);
    //}

    //[Fact]
    //public async Task ShouldCombineDeleteFiltersButKeepOriginal()
    //{
    //    var originalQuery = new Query().Where(nameof(SampleDTO.Name), "equal", "Sample 1");

    //    var comp = Render<ShiftList<SampleDTO>>(parameters => parameters
    //        .Add(p => p.Action, "/Product")
    //        .Add(p => p.DisablePagination, DisablePaging)
    //        .Add(p => p.Query, originalQuery)
    //    );

    //    var shiftList = comp.Instance;

    //    await shiftList.FilterDeleted(ShiftList<SampleDTO>.DeleteFilter.Active);

    //    Assert.Single(shiftList.Query!.Queries.Where);
    //    var originalWhere = shiftList.Query!.Queries.Where.First();
    //    Assert.Equal(nameof(SampleDTO.Name), originalWhere.Field);
    //    Assert.Equal("equal", originalWhere.Operator);
    //    Assert.Equal("Sample 1", (string)originalWhere.value);

    //    Assert.Equal(2, shiftList.GridQuery!.Queries.Where.Count);
    //}
}
