using Microsoft.AspNetCore.Components;

namespace AngryMonkey.CloudComponents.DataGrid.Models;

/// <summary>
/// Defines a single column of a <c>CloudDataGrid</c>.
/// </summary>
public class CloudDataGridColumn
{
    /// <summary>Text displayed in the column header.</summary>
    public required string Label { get; set; }

    /// <summary>
    /// Optional stable identifier for the column, surfaced in sort callbacks
    /// (e.g. a field schema name). Falls back to <see cref="Label"/> when null.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// Initial column width in pixels. When <see cref="Resizable"/> is enabled the
    /// user can change the rendered width at runtime without affecting this value.
    /// </summary>
    public double Width { get; set; } = 100;

    /// <summary>Minimum width in pixels the column can be resized to.</summary>
    public double MinWidth { get; set; } = 60;

    /// <summary>Whether the user can sort the grid by clicking this column's header.</summary>
    public bool Sortable { get; set; } = true;

    /// <summary>Whether the user can resize this column by dragging its header edge.</summary>
    public bool Resizable { get; set; } = true;

    /// <summary>
    /// When true, cell values of this column are treated as image URLs and
    /// rendered as thumbnails instead of text.
    /// </summary>
    public bool IsImage { get; set; }

    /// <summary>Keeps the column visible at the left or right edge while scrolling horizontally.</summary>
    public CloudDataGridPinnedPosition Pinned { get; set; }

    /// <summary>CSS class applied to every body and column-footer cell in this column.</summary>
    public string? CssClass { get; set; }

    /// <summary>Inline CSS applied to every body and column-footer cell in this column.</summary>
    public string? Style { get; set; }

    /// <summary>CSS class applied only to this column's header cell.</summary>
    public string? HeaderCssClass { get; set; }

    /// <summary>Inline CSS applied only to this column's header cell.</summary>
    public string? HeaderStyle { get; set; }

    /// <summary>
    /// Optional Razor template for body cells. The context exposes the raw value, row,
    /// column and cell-level metadata, so a component can receive <c>context.Value</c>.
    /// </summary>
    public RenderFragment<CloudDataGridCellContext>? CellTemplate { get; set; }

    /// <summary>
    /// How much of the row's spare width this column takes, as <c>flex-grow</c>: 0 (the default) keeps
    /// <see cref="Width"/>; give the main column 1 so the grid fills its container like a table.
    /// </summary>
    public double Grow { get; set; }

    /// <summary>Where the header and cells of this column sit: numbers read best at the end.</summary>
    public CloudDataGridAlign Align { get; set; }

    /// <summary>Lets cell content wrap onto more lines instead of being cut with an ellipsis.</summary>
    public bool Wrap { get; set; }

    /// <summary>
    /// The value a row's item gives this column - what is sorted, searched and exported - when the column was
    /// made with <see cref="For{TItem}"/> and rows with <see cref="CloudDataGridRow.For{TItem}"/>.
    /// </summary>
    public Func<object?, object?>? ItemValue { get; set; }

    /// <summary>
    /// A column over items of <typeparamref name="TItem"/>: <paramref name="value"/> is what it sorts, searches and
    /// exports by, <paramref name="template"/> (optional) what each cell shows - any markup, buttons and inputs included.
    /// </summary>
    /// <example>
    /// <code>
    /// CloudDataGridColumn.For&lt;Brand&gt;("Brand", brand =&gt; brand.Name, brand =&gt; @&lt;strong&gt;@brand.Name&lt;/strong&gt;, grow: 1)
    /// </code>
    /// </example>
    public static CloudDataGridColumn For<TItem>(string label, Func<TItem, object?> value, RenderFragment<TItem>? template = null,
        double width = 120, double grow = 0, CloudDataGridAlign align = CloudDataGridAlign.Start, bool sortable = true, string? key = null)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new CloudDataGridColumn
        {
            Label = label,
            Key = key ?? label,
            Width = width,
            MinWidth = Math.Min(60, width),
            Grow = grow,
            Align = align,
            Sortable = sortable,
            ItemValue = item => item is TItem typed ? value(typed) : null,
            CellTemplate = template is null ? null : context => context.Row?.Item is TItem item ? template(item) : _ => { }
        };
    }
}

/// <summary>Where a column's header and cells sit.</summary>
public enum CloudDataGridAlign
{
    Start,
    Center,
    End
}
