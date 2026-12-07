/**
 * CloudDataGrid — browser-side helpers loaded lazily via import().
 * Exposed as an ES module so the Razor class library can call
 * JSRuntime.InvokeVoidAsync after importing the module.
 */

export function downloadTextFile(fileName, content, contentType) {
    const blob = new Blob([content], { type: contentType || 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);
}

/**
 * Infinite scroll: keeps asking the grid for more rows while the last one shown ends above the bottom
 * of the visible area, so a tall grid fills up instead of waiting for a scroll that cannot happen.
 * Checks again whenever rows are added or the grid or its scrolling area changes size.
 */
const roomWatchers = new WeakMap();

function scrollArea(element) {
    for (let current = element; current; current = current.parentElement) {
        const overflow = getComputedStyle(current).overflowY;
        if (overflow === 'auto' || overflow === 'scroll' || overflow === 'overlay')
            return current;
    }
    return null;
}

function lastShown(body) {
    const rows = body.querySelectorAll('.cloudgrid-row:not(._placeholder)');
    return rows.length === 0 ? null : rows[rows.length - 1];
}

function hasRoom(body) {
    if (!body.isConnected || body.getClientRects().length === 0)
        return false;

    // Only placeholders drawn: the rows they stand for are still to be drawn.
    const last = lastShown(body);
    if (!last)
        return body.querySelector('.cloudgrid-row._placeholder') !== null;

    const area = scrollArea(body);
    const bounds = area ? area.getBoundingClientRect() : null;
    const top = Math.max(0, bounds ? bounds.top : 0);
    const bottom = Math.min(window.innerHeight, bounds ? bounds.bottom : window.innerHeight);
    const rowBottom = last.getBoundingClientRect().bottom;

    // The end of the rows is in view with empty space under it.
    return rowBottom >= top && rowBottom < bottom - 1;
}

export function watchRoom(body, grid) {
    if (!body || roomWatchers.has(body))
        return;

    let frame = 0;
    let busy = false;
    let again = false;

    const check = () => {
        frame = 0;
        if (busy) {
            again = true;
            return;
        }
        if (!hasRoom(body))
            return;

        busy = true;
        const last = lastShown(body);
        grid.invokeMethodAsync('FillAsync', last ? last.getAttribute('data-id') : null)
            .then(changed => {
                busy = false;
                if (changed || again)
                    schedule();
                again = false;
            })
            .catch(() => { busy = false; again = false; });
    };

    const schedule = () => {
        if (!frame)
            frame = requestAnimationFrame(check);
    };

    const mutations = new MutationObserver(schedule);
    mutations.observe(body, { childList: true, subtree: true });

    const sizes = new ResizeObserver(schedule);
    sizes.observe(body);
    const area = scrollArea(body);
    if (area && area !== body)
        sizes.observe(area);

    window.addEventListener('resize', schedule);
    roomWatchers.set(body, { mutations, sizes, schedule, cancel: () => frame && cancelAnimationFrame(frame) });
    schedule();
}

export function unwatchRoom(body) {
    const watcher = body && roomWatchers.get(body);
    if (!watcher)
        return;

    watcher.cancel();
    watcher.mutations.disconnect();
    watcher.sizes.disconnect();
    window.removeEventListener('resize', watcher.schedule);
    roomWatchers.delete(body);
}
