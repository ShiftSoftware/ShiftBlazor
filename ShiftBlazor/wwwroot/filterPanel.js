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

// A menu has closed (the Saved menu, an operator menu). If the cursor was in it, it is now nowhere (on <body>): put it
// back on the button that opened the menu, so Escape and the keyboard carry on from there. A click elsewhere has put the
// cursor there instead, and it stays. selector: the button inside el, when el is only its wrapper.
export function refocusIfLost(el, selector) {
    const target = selector ? el?.querySelector(selector) : el;
    let tries = 0;
    const check = () => {
        const active = document.activeElement;
        // MudBlazor takes the closed menu out of the page a moment later: until then the cursor is still in it.
        if (active && active !== document.body && active.closest(".mud-popover") && ++tries < 20) {
            requestAnimationFrame(check);
            return;
        }
        if (target?.isConnected && (!active || active === document.body))
            target.focus({ preventScroll: true });
    };
    requestAnimationFrame(check);
}

// The filters shown while the panel is hidden (FilterSummary.razor): as many whole ones as fit; the next one shortened
// when at least 110 px of it fits; the rest become "+N", whose tooltip lists them. When none fits whole, the first one
// shortened if 48 px of its words fit, else only "+N". Runs again when the row's width changes.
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
        // Rather than only "+N": the first one shortened, then "+N". But only when the start of its words still shows
        // (48 px); on a phone with several filters it could shrink to a few pixels, its × left under "+N", which then
        // took every click meant for it. Then only "+N", which opens the panel.
        if (items.length && items.every(x => x.hidden)) {
            const x = items[0];
            x.hidden = false;
            x.classList.add("squeeze");
            setMore(items.slice(1));
            if (overflows() || x.querySelector(".filter-summary-main").offsetWidth < 48) {
                x.hidden = true;
                x.classList.remove("squeeze");
                setMore(items);
            }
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

// A popup (the date filter's calendar) that would stick out of the screen is moved back inside, 8 px from the edge.
// MudBlazor places it (centered under its box); this only adds a sideways shift, measured again each time it opens.
// MudBlazor first draws a new popup far off screen and moves it into place a moment later, so this waits until the popup
// is on screen and has stayed in the same place for two frames before measuring it.
export function keepOnScreen(selector) {
    const edge = 8;
    let tries = 0, last = null, reset = false;
    const fit = () => {
        const el = document.querySelector(selector);
        if (el && !reset) {
            el.style.marginLeft = "0px";   // measure where MudBlazor puts it, without an earlier shift
            reset = true;
        }
        const room = document.documentElement.clientWidth;
        const r = el?.getBoundingClientRect();
        const placed = r && r.width > 0 && r.right > 0 && r.left < room;
        if (!placed || last === null || Math.abs(r.left - last) > 0.5) {
            last = placed ? r.left : null;
            if (++tries < 60) requestAnimationFrame(fit);
            return;
        }
        let shift = 0;
        if (r.right > room - edge) shift = room - edge - r.right;
        if (r.left + shift < edge) shift = edge - r.left;
        if (shift !== 0) el.style.marginLeft = shift + "px";
    };
    requestAnimationFrame(fit);
}

// Stops watching the row (the panel is going away).
export function unfitSavedRow(row) {
    row?._shiftObserver?.disconnect();
    if (row) {
        row._shiftObserver = null;
        row._shiftFitRef = null;
    }
}
