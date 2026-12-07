// Infinite scroll fill demo: counts the rows a grid has drawn (real rows and placeholders) and
// whether they reach the bottom of the grid's scrolling area.
export function measure(hostSelector) {
    const host = document.querySelector(hostSelector);
    const body = host && host.querySelector('.cloudgrid-body');
    if (!body)
        return null;

    const rows = body.querySelectorAll('.cloudgrid-row:not(._placeholder)');
    const placeholders = body.querySelectorAll('.cloudgrid-row._placeholder').length;
    const area = host.querySelector('.cloudgrid-table');
    const last = rows.length ? rows[rows.length - 1] : null;
    const filled = !!(last && area && last.getBoundingClientRect().bottom >= area.getBoundingClientRect().bottom - 1);

    return { drawn: rows.length, placeholders, filled };
}
