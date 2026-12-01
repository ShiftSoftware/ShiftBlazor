// The filter panel's own script, loaded by FilterPanel.razor.cs with the package version in its address
// ("filterPanel.js?v=<version>"), so after an update a browser can never keep using an old copy. (main.js is loaded by
// each app under one fixed name, so an old copy of it can stay in a browser's cache.)

// The saved filters stay on one line. Whole chips only: the ones that don't fit are hidden from the end and "+N" says
// how many; .NET (FilterPanel.SavedRowFitted) is told the count so "+N" can list them. It runs again whenever the row's
// width changes, and FilterPanel calls it again when a saved filter is added or deleted.
export function fitSavedRow(row, dotNetRef) {
    if (!row) return;
    row._shiftFitRef = dotNetRef;
    row._shiftFit ??= () => {
        if (!row.isConnected) return;
        const items = [...row.querySelectorAll(":scope > .filter-saved-item")];
        const more = row.querySelector(":scope > .filter-saved-more");
        const text = more?.querySelector(".filter-saved-more-text");
        items.forEach(x => x.hidden = false);
        if (more) more.hidden = true;
        let n = 0;
        while (row.scrollWidth > row.clientWidth + 1 && n < items.length) {
            items[items.length - 1 - n].hidden = true;
            n++;
            if (more) {
                more.hidden = false;
                if (text) text.textContent = "+" + n;
            }
        }
        if (row._shiftHidden !== n) {
            row._shiftHidden = n;
            row._shiftFitRef?.invokeMethodAsync("SavedRowFitted", n).catch(() => { /* the panel is gone */ });
        }
    };
    if (!row._shiftObserver) {
        row._shiftObserver = new ResizeObserver(() => row._shiftFit());
        row._shiftObserver.observe(row);
    }
    row._shiftFit();
}

// Puts the cursor in a field of a menu once the menu is on screen (MudBlazor draws menus a moment later, elsewhere in
// the page). onTouch: also on touch screens, where the keyboard that opens can cover the menu.
export function focusWhenShown(selector, onTouch) {
    if (!onTouch && window.matchMedia("(hover: none) and (pointer: coarse)").matches) return;
    let tries = 0;
    const tryFocus = () => {
        const el = document.querySelector(selector);
        if (el) { el.focus({ preventScroll: true }); return; }
        if (++tries < 30) requestAnimationFrame(tryFocus);
    };
    tryFocus();
}

// The filters shown while the panel is hidden (FilterSummary.razor): as many whole ones as fit; the next one shortened
// when at least 110 px of it fits; the rest become "+N", whose tooltip lists them. Runs again when the row's width changes.
export function fitSummaryRow(row) {
    if (!row) return;
    row._shiftFit ??= () => {
        if (!row.isConnected) return;
        const items = [...row.querySelectorAll(":scope > .filter-summary-item")];
        const more = row.querySelector(":scope > .filter-summary-more");
        const overflows = () => row.scrollWidth > row.clientWidth + 1;
        const setMore = hidden => {
            if (!more) return;
            more.hidden = !hidden.length;
            more.textContent = "+" + hidden.length;
            more.setAttribute("aria-label", hidden.length + " more filters. Show filters");
            more.title = hidden.map(x => x.querySelector(".filter-summary-main")?.title ?? "").join(" · ");
        };
        items.forEach(x => { x.hidden = false; x.classList.remove("squeeze"); });
        setMore([]);
        const hidden = [];
        while (overflows() && hidden.length < items.length) {
            const x = items[items.length - 1 - hidden.length];
            x.hidden = true;
            hidden.unshift(x);
            setMore(hidden);
        }
        if (hidden.length) {
            const x = hidden[0];
            x.hidden = false;
            x.classList.add("squeeze");
            setMore(hidden.slice(1));
            if (overflows() || x.querySelector(".filter-summary-main").offsetWidth < 110) {
                x.hidden = true;
                x.classList.remove("squeeze");
                setMore(hidden);
            }
        }
        // Never only "+N": the first one shortened, then "+N".
        if (items.length && items.every(x => x.hidden)) {
            items[0].hidden = false;
            items[0].classList.add("squeeze");
            setMore(items.slice(1));
        }
    };
    if (!row._shiftObserver) {
        row._shiftObserver = new ResizeObserver(() => row._shiftFit());
        row._shiftObserver.observe(row);
    }
    row._shiftFit();
}

export function unfitSummaryRow(row) {
    row?._shiftObserver?.disconnect();
    if (row) row._shiftObserver = null;
}

// Stops watching the row (the panel is going away).
export function unfitSavedRow(row) {
    row?._shiftObserver?.disconnect();
    if (row) {
        row._shiftObserver = null;
        row._shiftFitRef = null;
    }
}
