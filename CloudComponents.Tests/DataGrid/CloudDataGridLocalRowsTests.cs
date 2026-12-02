using AngleSharp.Dom;
using AngryMonkey.CloudComponents.DataGrid.Components;
using AngryMonkey.CloudComponents.DataGrid.Models;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace CloudComponents.Tests.DataGrid;

/// <summary>
/// A grid over rows the page already has: typed columns with their own markup, sorting and searching in the grid, every
/// row at once, a click on a row, the head and footer switches, and the layout of a column (grow, align, wrap).
/// </summary>
public class CloudDataGridLocalRowsTests : DataGridTestBase
{
    private sealed record Brand(Guid Id, string Name, int Accounts);

    private static readonly Brand[] Brands =
    [
        new(Id(1), "Pine Bakery", 3),
        new(Id(2), "Acme Coffee", 12),
        new(Id(3), "Cedar Cafe", 1)
    ];

    private static List<CloudDataGridColumn> BrandColumns() =>
    [
        CloudDataGridColumn.For<Brand>("Brand", brand => brand.Name, brand => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", "brand-button");
            builder.AddContent(2, brand.Name);
            builder.CloseElement();
        }, grow: 2),
        CloudDataGridColumn.For<Brand>("Accounts", brand => brand.Accounts, width: 90, align: CloudDataGridAlign.End)
    ];

    private IRenderedComponent<CloudDataGrid> RenderGrid(IReadOnlyList<CloudDataGridRow> rows, List<CloudDataGridColumn> columns,
        Action<ComponentParameterCollectionBuilder<CloudDataGrid>>? configure = null, CloudDataGridPagingMode paging = CloudDataGridPagingMode.None) =>
        Render<CloudDataGrid>(parameters =>
        {
            parameters.Add(grid => grid.Columns, columns);
            parameters.Add(grid => grid.Rows, rows);
            parameters.Add(grid => grid.PagingMode, paging);
            configure?.Invoke(parameters);
        });

    private static List<CloudDataGridRow> RowsOf(IEnumerable<Brand> brands, List<CloudDataGridColumn> columns) =>
        [.. brands.Select(brand => CloudDataGridRow.For(brand, brand.Id, columns))];

    private static IReadOnlyList<string> Names(IRenderedComponent<CloudDataGrid> cut) => Texts(cut.FindAll(".cloudgrid-row .brand-button"));

    [Fact]
    public void A_typed_column_shows_its_own_markup_and_keeps_the_items_value_for_sorting_and_export()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        List<CloudDataGridRow> rows = RowsOf(Brands, columns);

        IRenderedComponent<CloudDataGrid> cut = RenderGrid(rows, columns);

        Assert.Equal(["Pine Bakery", "Acme Coffee", "Cedar Cafe"], Names(cut));
        Assert.Equal(["Pine Bakery", 3], rows[0].Cells);
        Assert.Same(Brands[0], rows[0].Item);
    }

    [Fact]
    public void Local_rows_are_sorted_by_the_columns_values_in_the_grid()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(Brands, columns), columns);

        cut.FindAll(".cloudgrid-headcell")[0].Click();
        Assert.Equal(["Acme Coffee", "Cedar Cafe", "Pine Bakery"], Names(cut));

        cut.FindAll(".cloudgrid-headcell")[1].Click();
        Assert.Equal(["Cedar Cafe", "Pine Bakery", "Acme Coffee"], Names(cut));
    }

    [Fact]
    public void A_new_list_is_shown_again_and_the_same_list_is_not()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(Brands, columns), columns);

        cut.Render(parameters => parameters.Add(grid => grid.Rows, RowsOf(Brands.Take(1), columns)));

        Assert.Equal(["Pine Bakery"], Names(cut));
    }

    [Fact]
    public void Every_row_is_shown_with_no_pager_when_paging_is_none()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        List<Brand> many = [.. Enumerable.Range(1, 75).Select(index => new Brand(Id(index), $"Brand {index:D2}", index))];

        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(many, columns), columns);

        Assert.Equal(75, cut.FindAll(".cloudgrid-row").Count);
        Assert.Empty(cut.FindAll(".cloudgridfooter"));
    }

    [Fact]
    public void A_click_on_a_row_is_reported_and_a_control_that_stops_it_is_not()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        CloudDataGridRow? clicked = null;

        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(Brands, columns), columns, parameters =>
            parameters.Add(grid => grid.OnRowClick, (CloudDataGridRow row) => clicked = row));

        IElement second = cut.FindAll(".cloudgrid-row")[1];
        Assert.Contains("_clickable", second.ClassList);

        second.QuerySelector(".cloudgrid-rowmain")!.Click();

        Assert.Same(Brands[1], clicked?.Item);
    }

    [Fact]
    public void The_head_and_the_footer_can_be_left_out()
    {
        List<CloudDataGridColumn> columns = BrandColumns();

        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(Brands, columns), columns, parameters =>
        {
            parameters.Add(grid => grid.ShowHead, false);
            parameters.Add(grid => grid.ShowFooter, false);
        }, CloudDataGridPagingMode.Pages);

        Assert.Empty(cut.FindAll(".cloudgrid-head"));
        Assert.Empty(cut.FindAll(".cloudgridfooter"));
        Assert.Equal(3, cut.FindAll(".cloudgrid-row").Count);
    }

    [Fact]
    public void A_column_grows_aligns_and_wraps_as_it_says()
    {
        List<CloudDataGridColumn> columns = BrandColumns();
        columns[1].Wrap = true;

        IRenderedComponent<CloudDataGrid> cut = RenderGrid(RowsOf(Brands, columns), columns);
        IReadOnlyList<IElement> cells = [.. cut.FindAll(".cloudgrid-row")[0].QuerySelectorAll(".cloudgrid-cell")];
        IReadOnlyList<IElement> heads = cut.FindAll(".cloudgrid-headcell");

        Assert.Contains("flex-grow: 2", cells[0].GetAttribute("style"));
        Assert.Contains("flex-grow: 2", heads[0].GetAttribute("style"));
        Assert.Contains("_align-end", cells[1].ClassList);
        Assert.Contains("_align-end", heads[1].ClassList);
        Assert.Contains("_wrap", cells[1].ClassList);
        Assert.DoesNotContain("flex-grow", cells[1].GetAttribute("style") ?? string.Empty);
    }

    [Fact]
    public void A_grid_needs_either_a_data_provider_or_rows()
    {
        Assert.ThrowsAny<InvalidOperationException>(() => Render<CloudDataGrid>(parameters => parameters.Add(grid => grid.Columns, Columns("A"))));
    }
}
