const getHeaders = () => ({
    cookie: document.cookie,
    "Content-Type": "application/json",
    authorization: "Bearer " + JSON.parse(localStorage.token).Token,
});
   
window.tableExport = (payload, dotNetObjectRef) => {
    const worker = new Worker(
        "_content/ShiftSoftware.ShiftBlazor/workers/table-export.js"
    )

    worker.onmessage = (e) => {

        if (e.data.messageType === "export ended") {
            const { isSuccess, message, csvURL, fileName, alertTitle } = e.data

            if (isSuccess) {
                window.downloadFileFromUrl(fileName, csvURL)
                setTimeout(() => URL.revokeObjectURL(csvURL), 1000)
            }

            dotNetObjectRef.invokeMethodAsync("OnExportProcessed", isSuccess, message, payload.name, alertTitle)

            worker.terminate()
        } else if (e.data.messageType === "export processing"){
            dotNetObjectRef.invokeMethodAsync("OnExportProcessing", payload.name)
        }
    }

    worker.postMessage({
        payload, headers: getHeaders(), origin: `${window.location.origin}/api` })
}

window.getQueryParam = function(key) {
    const urlParams = new URLSearchParams(window.location.search);
    return urlParams.get(key);
}

window.updateQueryParams = function (newParams) {
    const url = new URL(window.location);
    Object.entries(newParams).forEach(([key, value]) => {
        if (value) {
            url.searchParams.set(key, value);
        } else {
            url.searchParams.delete(key);
        }
    });
    history.pushState({}, '', url);
}

// Puts the density level on <html> as data-shift-density, which density.css reads. Comfortable removes the
// attribute, so no density rule applies. Touch screens (a coarse main pointer) always get Comfortable, because the
// tighter levels make targets too small for fingers. Returns the level the page shows.
window.shiftSetDensity = function (level) {
    const shown = level !== 'comfortable' && window.matchMedia('(pointer: coarse)').matches ? 'comfortable' : level;

    if (shown === 'comfortable')
        document.documentElement.removeAttribute('data-shift-density');
    else
        document.documentElement.setAttribute('data-shift-density', shown);

    return shown;
};

window.getWindowDimensions = function () {
    return {
        width: window.innerWidth,
        height: window.innerHeight,
    };
};

// Scrolls the active ImageViewer thumbnail (by index) into view within its strip.
window.shiftScrollIntoView = function (container, index) {
    try {
        const thumbs = container && container.querySelectorAll ? container.querySelectorAll(".siv-thumb") : null;
        const el = thumbs ? thumbs[index] : null;
        if (el) {
            el.scrollIntoView({ behavior: "smooth", block: "nearest", inline: "center" });
        }
    } catch { /* no-op */ }
};

window.handleKeydown = function (e) {
    // The shortcuts belong to the page behind the message, and Escape would close its form.
    if (document.querySelector("dialog.shift-session-ended")) return;

    if (e.altKey || (e.code != null && e.code.includes("Alt"))) {
        e.preventDefault();
        document.body.classList.add("show-keys");
    }

    if ((e.altKey && (e.code != null && !e.code.includes("Alt"))) || e.code == "Escape") {
        DotNet.invokeMethod('ShiftSoftware.ShiftBlazor', 'SendKeys', [e.code]);
    }
}

window.releaseAltKey = function (e) {
    if (e.type === "blur" || e.code.includes("Alt")) {
        document.body.classList.remove("show-keys");
    }
}

// A modal dialog is above everything on the page, and the browser makes the page behind it unusable.
window.showSessionEnded = function (dialog) {
    window.beforeSessionEnded = document.activeElement;
    const show = () => {
        dialog.removeAttribute("open");
        dialog.showModal();
        // Not on a button: the user can be typing, and the next Enter or Space would press it.
        dialog.focus();
    };
    dialog.tabIndex = -1;
    dialog.style.outline = "none";
    dialog.addEventListener("cancel", (e) => e.preventDefault());
    // A second press of Escape closes a dialog in some browsers, whatever the page says.
    dialog.addEventListener("close", () => dialog.isConnected && show());
    show();
}

// The user goes on where they were typing. The browser does this only for a dialog that is closed, not for one that is removed.
window.afterSessionEnded = function () {
    if (window.beforeSessionEnded?.isConnected) window.beforeSessionEnded.focus();
    window.beforeSessionEnded = null;
}

window.SetAsSortable = function (id, counter = 0) {
    // Wait for Sortable to be loaded
    if (typeof window["Sortable"] != "function") {
        if (counter < 10) {
            setTimeout(() => SetAsSortable(id, ++counter), 1000);
        }
        return;
    }

    let addButtonClass = ".add-file";
    let element = document.getElementById(id);
    let grid = element.querySelector(".mud-grid");

    if (element && grid.children[0].getAttribute("draggable") == null) {
        new Sortable(grid, {
            animation: 150,
            filter: addButtonClass,
            dataIdAttr: "data-guid",
            onMove: function (e) {
                if (element.classList.contains("readonly") || e.related.classList.contains(addButtonClass.slice(1))) {
                    return false;
                }
            },
            onEnd: function (e) {
                let order = [...grid.querySelectorAll(`.mud-grid-item:not(${addButtonClass})`)].map(x => x.dataset.guid);
                DotNet.invokeMethod("ShiftSoftware.ShiftBlazor", "ReorderGrid", { Key: id, Value: order });
            }
        });
    }
}

window.fixStickyColumn = function (gridId) {

    var grid = document.getElementById(gridId);
    if (!grid) return;
    var headRow = grid.querySelector(".mud-table-container .mud-table-head .mud-table-row");
    if (!headRow) return;

    // A grid inside a display:none container (inactive kept-alive tab, collapsed panel) measures
    // 0-width cells; writing those offsets would pin every sticky column to 0. Skip and keep the
    // previously computed CSS — the grid is re-measured when it renders visibly again.
    if (headRow.getBoundingClientRect().width === 0) return;

    var leftCells = [...headRow.getElementsByClassName("sticky-left")];
    var rightCells = [...headRow.getElementsByClassName("sticky-right")];
    var offset = 0;
    var css = [];

    // "sticky-left" columns are the first columns of the row, and "sticky-right" the last ones. The offsets use
    // inline-start and inline-end, which follow the reading direction: in a right-to-left page the first columns
    // are on the right, so they must stick to the right edge. MudBlazor sets "left: 0" on sticky-left cells and
    // "right: 0" on sticky-right cells, so each rule also clears the other side; otherwise a right-to-left cell
    // would be held at both edges. In a left-to-right page these rules are the same as "left" and "right".
    for (var cell of leftCells) {
        css.push(`#${gridId} .mud-table-container .mud-table-row .mud-table-cell.sticky-left:nth-child(${cell.cellIndex + 1}) { inset-inline-start: ${offset}px; inset-inline-end: auto}`);
        var cellWidth = cell.getBoundingClientRect().width;
        offset += cellWidth;
    }

    offset = 0;
    for (var cell of rightCells.reverse()) {
        css.push(`#${gridId} .mud-table-container .mud-table-row .mud-table-cell.sticky-right:nth-child(${cell.cellIndex + 1}) { inset-inline-end: ${offset}px; inset-inline-start: auto}`);
        var cellWidth = cell.getBoundingClientRect().width;
        offset += cellWidth;
    }

    // The style element lives in <head>, NOT inside the grid: appending a <style> into the grid
    // invalidates styles for the whole grid subtree and forces a recalculation on every call.
    var cssId = "css-" + gridId;
    document.getElementById(cssId)?.remove();

    // Styles for disposed grids used to be removed with the grid's DOM; in <head> they linger, so
    // garbage-collect any whose grid no longer exists.
    document.querySelectorAll('head > style[id^="css-Grid-"]').forEach(function (s) {
        if (!document.getElementById(s.id.substring(4))) s.remove();
    });

    var style = document.createElement("style");
    style.id = cssId;
    style.textContent = css.join(" ");

    document.head.appendChild(style);
}

window.fixAllStickyColumns = function () {
    document.querySelectorAll("[id^='Grid-']").forEach(x => fixStickyColumn(x.id));
}

window.scrollToFirstError = function (id) {
    var form = document.getElementById(id);
    var element = form?.getElementsByClassName("mud-input-error")[0];
    element?.scrollIntoView();
}

window.setDropZone = function (UploaderId, dropZoneSelector) {

    let input = document.querySelector(`${UploaderId} [id^="Input"]`);
    let dropZone = document.querySelector(dropZoneSelector ?? UploaderId);

    input.addEventListener("drop", () => endDrop(input, dropZone));
    input.addEventListener("dragleave", () => endDrop(input, dropZone));
    input.addEventListener("dragend", () => endDrop(input, dropZone));
    input.addEventListener("mouseleave", () => endDrop(input, dropZone));
    dropZone.addEventListener("dragenter", () => startDrop(input, dropZone));

    if (dropZone.style.position === "static" || dropZone.style.position === "") {
        dropZone.style.position = "relative";
    }

    if (dropZoneSelector != null) {
        dropZone.appendChild(input);
    }
};

function endDrop(input, dropZone) {
    input.style.display = "none";
    dropZone.classList.remove("drop-area-active");
}

function startDrop(input, dropZone) {
    input.style.display = "block";
    dropZone.classList.add("drop-area-active");
}

window.openInput = function (id, dirUpload) {
    var input = document.getElementById(id);

    if (dirUpload) {
        input.setAttribute("webkitdirectory", "");
    }
    else {
        input.removeAttribute("webkitdirectory");
    }

    input?.click();
}

window.getFileList = (inputFile) => {
    const fileList = [];

    for (let i = 0; i < inputFile.files.length; i++) {
        fileList.push(inputFile.files[i].webkitRelativePath);
    }

    return fileList;
};

window.downloadFileFromStream = async (fileName, contentStreamReference) => {
    const arrayBuffer = await contentStreamReference.arrayBuffer();
    const blob = new Blob([arrayBuffer]);
    const url = URL.createObjectURL(blob);
    window.downloadFileFromUrl(fileName, url);
    URL.revokeObjectURL(url);
}

window.downloadFileFromUrl = function (fileName, url) {
    const anchorElement = document.createElement('a');
    anchorElement.href = url;
    anchorElement.download = fileName ?? '';
    anchorElement.target = "_blank";
    anchorElement.click();
    anchorElement.remove();
}

window.getCursorPosition = function (inputId) {
    const input = document.getElementById(inputId);
    if (input && input.selectionStart !== undefined) {
        return [input.selectionStart, input.selectionEnd];
    }

    return [-1, -1]; // Return -1 if the input is not found or selectionStart is not supported
}

window.GetFocusableElementCount = function (element)
{
    return getTabbableElements(element).length;
}

function resizeMenuItems() {
    var menus = document.getElementsByClassName("menu-items-container");
    var offset = 5;

    for (var i = 0; i < menus.length; i++) {
        var menu = menus[i];
        var parent = menu.parentElement;
        var parentStyles = window.getComputedStyle(parent);
        var parentInnerWidth = parent.offsetWidth - parseFloat(parentStyles.paddingLeft) - parseFloat(parentStyles.paddingRight);
        var siblings = Array.from(parent.children).filter(x => x !== menu && !x.classList.contains("flex-grow-1"));
        var siblingsWidth = siblings.reduce((total, sib) => total + (sib.offsetWidth ?? sib.clientWidth), 0);

        var itemsContainer = menu.getElementsByClassName("menu-items")[0];
        var dropdown = menu.getElementsByClassName("menu-dropdown")[0];


        if (siblingsWidth + itemsContainer.offsetWidth + offset >= parentInnerWidth) {
            itemsContainer.classList.add("hide");
            dropdown.classList.remove("hide");
        } else {
            itemsContainer.classList.remove("hide");
            dropdown.classList.add("hide");
        }
    }
}

window.registerSlideDownEvent = function (element, dotNetObj) {
    element.ontransitionend = () => dotNetObj.invokeMethodAsync("TransitionEndHandler");
    element.children[0].ontransitionend = (e) => e.stopPropagation();
    }

window.removeSlideDownEvent = function (element) {
    element.ontransitionend = null;
    element.children[0].ontransitionend = null;
}

function responsiveFix() {
    fixAllStickyColumns();
    resizeMenuItems();
}

window.addEventListener("keydown", handleKeydown);
window.addEventListener("keyup", releaseAltKey);
window.addEventListener("blur", releaseAltKey);
window.addEventListener("resize", responsiveFix);

// With its Back button, the browser can show a page again exactly as the user left it. A page that was left for the sign-in
// page would then say "Redirecting" for ever, so it loads again.
window.addEventListener("pageshow", (e) => {
    if (e.persisted && document.getElementById("shift-redirecting")) location.reload();
});

// Prevent browser auto-translation.
// Browser translation tools (e.g. Google Translate) modify the DOM directly, which conflicts
// with frameworks that manage their own DOM (Blazor, React, etc.). This can cause rendering
// errors, broken event handlers, and hydration mismatches.
document.documentElement.setAttribute('translate', 'no');
if (!document.head.querySelector('meta[name="google"][content="notranslate"]')) {
    document.head.insertAdjacentHTML('beforeend', '<meta name="google" content="notranslate">');
}