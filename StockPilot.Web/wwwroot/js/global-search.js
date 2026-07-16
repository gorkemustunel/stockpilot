(() => {
    const selectors = {
        trigger: "[data-command-palette-trigger='true']",
        topbarInput: "#dashboardSearch",
        modal: "#commandPaletteModal",
        input: "#commandPaletteInput",
        results: "#commandPaletteResults",
        status: "#commandPaletteStatus",
        loading: "#commandPaletteLoading"
    };

    const state = {
        modalInstance: null,
        abortController: null,
        debounceHandle: 0,
        activeIndex: -1,
        options: [],
        lastExecutedQuery: "",
        lastFocusedElement: null,
        quickActionsLoaded: false
    };

    function initCommandPalette() {
        const modalElement = document.querySelector(selectors.modal);
        const inputElement = document.querySelector(selectors.input);
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);
        const loadingElement = document.querySelector(selectors.loading);
        const topbarInput = document.querySelector(selectors.topbarInput);

        if (!modalElement || !inputElement || !resultsElement || !statusElement || !loadingElement || !topbarInput) {
            return;
        }

        state.modalInstance = bootstrap.Modal.getOrCreateInstance(modalElement);

        document.querySelectorAll(selectors.trigger).forEach((trigger) => {
            trigger.addEventListener("click", (event) => {
                event.preventDefault();
                openPalette("");
            });
        });

        topbarInput.addEventListener("focus", () => openPalette(""));
        topbarInput.addEventListener("keydown", (event) => {
            if (isShortcut(event)) {
                event.preventDefault();
                openPalette("");
                return;
            }

            if (isPrintableKey(event)) {
                event.preventDefault();
                openPalette(event.key);
            }
        });

        document.addEventListener("keydown", (event) => {
            if (!isShortcut(event)) {
                return;
            }

            event.preventDefault();
            openPalette(inputElement.value || "");
        });

        modalElement.addEventListener("shown.bs.modal", () => {
            inputElement.focus();
            inputElement.select();
        });

        modalElement.addEventListener("hidden.bs.modal", () => {
            abortPendingRequest();
            window.clearTimeout(state.debounceHandle);
            state.activeIndex = -1;
            state.options = [];
            inputElement.value = "";
            state.lastExecutedQuery = "";
            renderQuickActions([]);
            statusElement.textContent = "";

            if (state.lastFocusedElement instanceof HTMLElement) {
                state.lastFocusedElement.focus();
            }
        });

        inputElement.addEventListener("input", () => {
            const query = inputElement.value.trim();
            queueSearch(query);
        });

        inputElement.addEventListener("keydown", (event) => {
            if (event.key === "Escape") {
                event.preventDefault();
                state.modalInstance.hide();
                return;
            }

            if (event.key === "ArrowDown") {
                event.preventDefault();
                moveActiveOption(1);
                return;
            }

            if (event.key === "ArrowUp") {
                event.preventDefault();
                moveActiveOption(-1);
                return;
            }

            if (event.key === "Enter") {
                const activeOption = state.options[state.activeIndex];
                if (!activeOption) {
                    return;
                }

                event.preventDefault();
                const url = activeOption.dataset.url;
                if (url) {
                    window.location.assign(url);
                }
            }
        });

        resultsElement.addEventListener("mousemove", (event) => {
            const option = event.target.closest("[data-command-option='true']");
            if (!(option instanceof HTMLElement)) {
                return;
            }

            const index = Number.parseInt(option.dataset.index || "-1", 10);
            if (Number.isInteger(index) && index >= 0) {
                setActiveOption(index);
            }
        });

        resultsElement.addEventListener("click", (event) => {
            const option = event.target.closest("[data-command-option='true']");
            if (!(option instanceof HTMLElement)) {
                return;
            }

            const url = option.dataset.url;
            if (!url) {
                return;
            }

            window.location.assign(url);
        });

        queueSearch("");
    }

    function openPalette(initialQuery) {
        const inputElement = document.querySelector(selectors.input);
        if (!(inputElement instanceof HTMLInputElement) || !state.modalInstance) {
            return;
        }

        state.lastFocusedElement = document.activeElement;
        state.modalInstance.show();
        inputElement.value = initialQuery;
        queueSearch(initialQuery.trim(), true);
    }

    function queueSearch(query, immediate = false) {
        window.clearTimeout(state.debounceHandle);
        if (immediate) {
            performSearch(query);
            return;
        }

        state.debounceHandle = window.setTimeout(() => performSearch(query), 250);
    }

    async function performSearch(query) {
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);
        const loadingElement = document.querySelector(selectors.loading);

        if (!resultsElement || !statusElement || !loadingElement) {
            return;
        }

        abortPendingRequest();

        if (!query) {
            state.lastExecutedQuery = "";
            statusElement.textContent = "";
            await loadQuickActions();
            return;
        }

        if (query.length === 1) {
            state.lastExecutedQuery = "";
            renderEmptyResults("Aramak icin en az 2 karakter yazin.");
            statusElement.textContent = "";
            return;
        }

        if (query.length > 100) {
            state.lastExecutedQuery = "";
            renderEmptyResults("Arama sorgusu en fazla 100 karakter olabilir.");
            statusElement.textContent = "";
            return;
        }

        if (query === state.lastExecutedQuery) {
            return;
        }

        state.lastExecutedQuery = query;
        loadingElement.classList.remove("d-none");
        resultsElement.innerHTML = "";
        statusElement.textContent = "";
        state.abortController = new AbortController();

        try {
            const response = await fetch(`/GlobalSearch/Search?q=${encodeURIComponent(query)}`, {
                headers: { "X-Requested-With": "XMLHttpRequest" },
                signal: state.abortController.signal
            });

            if (!response.ok) {
                const errorPayload = await safeReadJson(response);
                throw new Error(errorPayload?.message || "Arama sirasinda bir hata olustu.");
            }

            const payload = await response.json();
            renderSearchResults(payload, query);
        } catch (error) {
            if (error?.name === "AbortError") {
                return;
            }

            renderEmptyResults("Arama sirasinda bir hata olustu.");
        } finally {
            loadingElement.classList.add("d-none");
        }
    }

    async function loadQuickActions() {
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);
        const loadingElement = document.querySelector(selectors.loading);

        if (!resultsElement || !statusElement || !loadingElement) {
            return;
        }

        loadingElement.classList.remove("d-none");
        resultsElement.innerHTML = "";
        statusElement.textContent = "";

        try {
            const response = await fetch("/GlobalSearch/QuickActions", {
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });

            if (!response.ok) {
                throw new Error("Quick actions yuklenemedi.");
            }

            const payload = await response.json();
            renderQuickActions(payload.quickActions || []);
            state.quickActionsLoaded = true;
        } catch {
            renderEmptyResults("Arama sirasinda bir hata olustu.");
        } finally {
            loadingElement.classList.add("d-none");
        }
    }

    function renderSearchResults(payload, query) {
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);

        if (!resultsElement || !statusElement) {
            return;
        }

        resultsElement.innerHTML = "";
        state.options = [];
        state.activeIndex = -1;

        const groups = Array.isArray(payload.groups) ? payload.groups : [];
        if (groups.length === 0) {
            renderEmptyResults("Sonuc bulunamadi.");
            return;
        }

        statusElement.textContent = `${payload.totalCount || 0} sonuc bulundu.`;

        groups.forEach((group) => {
            const section = document.createElement("section");
            section.className = "command-group";

            const header = document.createElement("div");
            header.className = "command-group-header";
            header.innerHTML = `<span><i class="${group.icon}"></i>${group.title}</span><small>${group.results.length}</small>`;
            section.appendChild(header);

            const list = document.createElement("div");
            list.className = "command-group-list";

            group.results.forEach((result) => {
                const option = buildOptionElement(result, query);
                list.appendChild(option);
                state.options.push(option);
            });

            section.appendChild(list);
            resultsElement.appendChild(section);
        });

        if (state.options.length > 0) {
            setActiveOption(0);
        }
    }

    function renderQuickActions(actions) {
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);

        if (!resultsElement || !statusElement) {
            return;
        }

        resultsElement.innerHTML = "";
        statusElement.textContent = "Quick actions";
        state.options = [];
        state.activeIndex = -1;

        if (!Array.isArray(actions) || actions.length === 0) {
            renderEmptyResults("Bu rol icin hizli islem bulunamadi.");
            return;
        }

        const section = document.createElement("section");
        section.className = "command-group";

        const header = document.createElement("div");
        header.className = "command-group-header";
        header.innerHTML = `<span><i class="bi bi-lightning-charge"></i>Quick Actions</span><small>${actions.length}</small>`;
        section.appendChild(header);

        const list = document.createElement("div");
        list.className = "command-group-list";

        actions.forEach((action) => {
            const option = buildQuickActionElement(action);
            list.appendChild(option);
            state.options.push(option);
        });

        section.appendChild(list);
        resultsElement.appendChild(section);

        if (state.options.length > 0) {
            setActiveOption(0);
        }
    }

    function renderEmptyResults(message) {
        const resultsElement = document.querySelector(selectors.results);
        const statusElement = document.querySelector(selectors.status);

        if (!resultsElement || !statusElement) {
            return;
        }

        state.options = [];
        state.activeIndex = -1;
        resultsElement.innerHTML = `
            <div class="command-empty-state">
                <i class="bi bi-search"></i>
                <strong>${escapeHtml(message)}</strong>
            </div>`;
        statusElement.textContent = "";
    }

    function buildOptionElement(result, query) {
        const option = document.createElement("button");
        option.type = "button";
        option.className = `command-option${result.url ? "" : " is-readonly"}`;
        option.setAttribute("role", "option");
        option.setAttribute("aria-selected", "false");
        option.dataset.commandOption = "true";
        option.dataset.url = result.url || "";

        const icon = document.createElement("span");
        icon.className = "command-option-icon";
        icon.innerHTML = `<i class="${result.icon}"></i>`;

        const body = document.createElement("span");
        body.className = "command-option-body";

        const title = document.createElement("strong");
        appendHighlightedText(title, result.title || "", query);

        const subtitle = document.createElement("span");
        subtitle.className = "command-option-subtitle";
        appendHighlightedText(subtitle, result.subtitle || "", query);

        body.appendChild(title);
        body.appendChild(subtitle);

        if (result.description) {
            const description = document.createElement("small");
            description.className = "command-option-description";
            appendHighlightedText(description, result.description, query);
            body.appendChild(description);
        }

        const meta = document.createElement("span");
        meta.className = "command-option-meta";

        if (result.badgeText) {
            const badge = document.createElement("span");
            badge.className = `badge-soft ${resolveBadgeClass(result.badgeVariant)}`;
            badge.textContent = result.badgeText;
            meta.appendChild(badge);
        }

        if (!result.url) {
            const readonlyLabel = document.createElement("span");
            readonlyLabel.className = "command-option-readonly";
            readonlyLabel.textContent = "Ozet";
            meta.appendChild(readonlyLabel);
        }

        option.appendChild(icon);
        option.appendChild(body);
        option.appendChild(meta);
        option.dataset.index = String(state.options.length);
        return option;
    }

    function buildQuickActionElement(action) {
        const option = document.createElement("button");
        option.type = "button";
        option.className = "command-option";
        option.setAttribute("role", "option");
        option.setAttribute("aria-selected", "false");
        option.dataset.commandOption = "true";
        option.dataset.url = action.url || "";

        const icon = document.createElement("span");
        icon.className = "command-option-icon";
        icon.innerHTML = `<i class="${action.icon}"></i>`;

        const body = document.createElement("span");
        body.className = "command-option-body";

        const title = document.createElement("strong");
        title.textContent = action.title || "";

        const subtitle = document.createElement("span");
        subtitle.className = "command-option-subtitle";
        subtitle.textContent = action.description || "";

        body.appendChild(title);
        body.appendChild(subtitle);

        const meta = document.createElement("span");
        meta.className = "command-option-meta";

        if (action.shortcut) {
            const shortcut = document.createElement("span");
            shortcut.className = "command-shortcut";
            shortcut.textContent = action.shortcut;
            meta.appendChild(shortcut);
        }

        option.appendChild(icon);
        option.appendChild(body);
        option.appendChild(meta);
        option.dataset.index = String(state.options.length);
        return option;
    }

    function appendHighlightedText(container, text, query) {
        container.textContent = "";
        const normalizedQuery = (query || "").trim();
        if (!normalizedQuery) {
            container.textContent = text;
            return;
        }

        const lowerText = text.toLocaleLowerCase("tr-TR");
        const lowerQuery = normalizedQuery.toLocaleLowerCase("tr-TR");
        let startIndex = 0;
        let matchIndex = lowerText.indexOf(lowerQuery, startIndex);

        if (matchIndex < 0) {
            container.textContent = text;
            return;
        }

        while (matchIndex >= 0) {
            if (matchIndex > startIndex) {
                container.appendChild(document.createTextNode(text.slice(startIndex, matchIndex)));
            }

            const highlight = document.createElement("mark");
            highlight.className = "command-highlight";
            highlight.textContent = text.slice(matchIndex, matchIndex + normalizedQuery.length);
            container.appendChild(highlight);

            startIndex = matchIndex + normalizedQuery.length;
            matchIndex = lowerText.indexOf(lowerQuery, startIndex);
        }

        if (startIndex < text.length) {
            container.appendChild(document.createTextNode(text.slice(startIndex)));
        }
    }

    function moveActiveOption(direction) {
        if (state.options.length === 0) {
            return;
        }

        const nextIndex = state.activeIndex < 0
            ? 0
            : (state.activeIndex + direction + state.options.length) % state.options.length;

        setActiveOption(nextIndex);
    }

    function setActiveOption(index) {
        state.activeIndex = index;
        state.options.forEach((option, optionIndex) => {
            const isActive = optionIndex === index;
            option.classList.toggle("is-active", isActive);
            option.setAttribute("aria-selected", isActive ? "true" : "false");
            option.dataset.index = String(optionIndex);
            if (isActive) {
                option.scrollIntoView({ block: "nearest" });
            }
        });
    }

    function abortPendingRequest() {
        if (state.abortController) {
            state.abortController.abort();
            state.abortController = null;
        }
    }

    function resolveBadgeClass(variant) {
        switch (variant) {
            case "success":
                return "badge-success";
            case "warning":
                return "badge-warning";
            case "danger":
                return "badge-danger";
            case "info":
                return "badge-blue";
            default:
                return "badge-neutral";
        }
    }

    function isShortcut(event) {
        return (event.ctrlKey || event.metaKey) && !event.shiftKey && !event.altKey && event.key.toLowerCase() === "k";
    }

    function isPrintableKey(event) {
        return !event.ctrlKey &&
            !event.metaKey &&
            !event.altKey &&
            event.key.length === 1 &&
            !event.key.match(/\s/);
    }

    async function safeReadJson(response) {
        try {
            return await response.json();
        } catch {
            return null;
        }
    }

    function escapeHtml(value) {
        return value
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll("\"", "&quot;")
            .replaceAll("'", "&#39;");
    }

    document.addEventListener("DOMContentLoaded", initCommandPalette);
})();
