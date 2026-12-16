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

    for (var cell of leftCells) {
        css.push(`#${gridId} .mud-table-container .mud-table-row .mud-table-cell.sticky-left:nth-child(${cell.cellIndex + 1}) { left: ${offset}px}`);
        var cellWidth = cell.getBoundingClientRect().width;
        offset += cellWidth;
    }

    offset = 0;
    for (var cell of rightCells.reverse()) {
        css.push(`#${gridId} .mud-table-container .mud-table-row .mud-table-cell.sticky-right:nth-child(${cell.cellIndex + 1}) { right: ${offset}px}`);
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

// The focused button of a form leaves the page after Save or Cancel. Without a new place for the focus, the
// keyboard starts again at the top of the page. Goes to Edit, or to the first header button that can be used.
// Does nothing when the user is already somewhere else, for example in a message that opened after the save.
window.focusFormHeader = function (formId) {
    const active = document.activeElement;
    if (active && active !== document.body && !active.closest("[inert]")) return;

    const form = document.getElementById(formId);
    if (!form) return;

    const canFocus = (button) => !button.disabled && getComputedStyle(button).visibility !== "hidden" && button.getClientRects().length > 0;
    const buttons = [...form.querySelectorAll("button.shift-form-edit"), ...form.querySelectorAll(".shift-toolbar-header button")];
    buttons.find(canFocus)?.focus({ preventScroll: true });
};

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

// The Back button while a form has unsaved changes.
// Blazor first goes back to the entry that the user left, then asks, and leaves again only after a yes. It counts the
// steps with a number that it keeps in its own history entries. Entries that others add, for example the address of
// a dialog, do not have the right number. Blazor then goes 0 steps, which reloads the page, or too many.
// So every entry gets a number here too, and the count of Blazor is corrected.
(function () {
    const go = history.go.bind(history);
    const entryNumber = () => history.state?._shiftEntry;

    let current = entryNumber() ?? 0;
    let left = current;
    let lastEvent;
    let wayOut;
    let isReturning = false;
    let arrival;

    const changeEntry = (method, isNew) => {
        const original = history[method].bind(history);

        history[method] = function (state, title, url) {
            const number = isNew ? (current ?? left ?? 0) + 1 : current;
            const canHoldNumber = state == null || Object.getPrototypeOf(state) === Object.prototype;

            original(canHoldNumber ? { ...state, _shiftEntry: number } : state, title, url);
            current = number;
        };
    };

    changeEntry("pushState", true);
    changeEntry("replaceState", false);

    if (entryNumber() === undefined) history.replaceState(history.state, "");

    // Blazor and this script both listen, and either can be the first to hear about a step.
    const noteStep = (e) => {
        if (e === lastEvent) return;

        lastEvent = e;
        left = current;
        current = entryNumber();

        if (isReturning) arrival = e;
        isReturning = false;
    };

    window.addEventListener("popstate", noteStep);

    history.go = function (steps) {
        const e = window.event?.type === "popstate" ? window.event : undefined;
        if (e) noteStep(e);

        // The user made a step, and Blazor goes back to the entry that the user left.
        if (e && e !== arrival) {
            wayOut = undefined;

            if (left !== undefined && current !== undefined && left !== current) {
                const realSteps = left - current;
                wayOut = { blazorSteps: -steps, realSteps: -realSteps };
                isReturning = true;
                return go(realSteps);
            }
        }
        // The user may leave, so Blazor makes the step again. Without a question this is still the event of the return.
        else if (wayOut && wayOut.blazorSteps === steps) {
            const { realSteps } = wayOut;
            wayOut = undefined;
            return go(realSteps);
        }

        return go(steps);
    };
})();

window.addEventListener("keydown", handleKeydown);
window.addEventListener("keyup", releaseAltKey);
window.addEventListener("blur", releaseAltKey);
window.addEventListener("resize", responsiveFix);

// Prevent browser auto-translation.
// Browser translation tools (e.g. Google Translate) modify the DOM directly, which conflicts
// with frameworks that manage their own DOM (Blazor, React, etc.). This can cause rendering
// errors, broken event handlers, and hydration mismatches.
document.documentElement.setAttribute('translate', 'no');
if (!document.head.querySelector('meta[name="google"][content="notranslate"]')) {
    document.head.insertAdjacentHTML('beforeend', '<meta name="google" content="notranslate">');
}