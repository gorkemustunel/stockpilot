(() => {
    function initToasts() {
        document.querySelectorAll(".toast").forEach((toastElement) => {
            bootstrap.Toast.getOrCreateInstance(toastElement).show();
        });

        document.querySelectorAll(".admin-alert").forEach((alertElement) => {
            if (alertElement.dataset.toastified === "true") {
                return;
            }

            const icon = alertElement.querySelector("i")?.className ?? "bi bi-info-circle-fill";
            const message = alertElement.querySelector("span")?.textContent?.trim();
            if (!message) {
                return;
            }

            const container = document.querySelector(".sp-toast-stack");
            if (!container) {
                return;
            }

            const toast = document.createElement("div");
            toast.className = `toast align-items-center border-0 sp-toast ${alertElement.classList.contains("alert-danger") ? "sp-toast-danger" : alertElement.classList.contains("alert-success") ? "sp-toast-success" : "sp-toast-info"}`;
            toast.setAttribute("role", "status");
            toast.setAttribute("aria-live", "polite");
            toast.setAttribute("aria-atomic", "true");
            toast.setAttribute("data-bs-delay", "3500");
            toast.innerHTML = `
                <div class="d-flex">
                    <div class="toast-body">
                        <i class="${icon}"></i>
                        <span>${message}</span>
                    </div>
                    <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Kapat"></button>
                </div>`;

            container.appendChild(toast);
            bootstrap.Toast.getOrCreateInstance(toast).show();
            alertElement.dataset.toastified = "true";
            alertElement.classList.add("sp-alert-fallback");
        });
    }

    function initLoadingStates() {
        document.querySelectorAll("form").forEach((form) => {
            if (form.dataset.loadingBound === "true") {
                return;
            }

            form.dataset.loadingBound = "true";
            form.addEventListener("submit", () => {
                const submitButtons = form.querySelectorAll('button[type="submit"], input[type="submit"]');
                submitButtons.forEach((button) => {
                    if (button.dataset.loadingApplied === "true") {
                        return;
                    }

                    button.dataset.loadingApplied = "true";
                    button.disabled = true;

                    const loadingText = button.getAttribute("data-loading-text");
                    if (button.tagName === "BUTTON") {
                        button.dataset.originalHtml = button.innerHTML;
                        button.innerHTML = `<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span><span>${loadingText || "Kaydediliyor..."}</span>`;
                    } else if (loadingText) {
                        button.dataset.originalValue = button.value;
                        button.value = loadingText;
                    }
                });
            });
        });
    }

    function initAuthDemoToggle() {
        document.querySelectorAll("[data-demo-toggle]").forEach((button) => {
            button.addEventListener("click", () => {
                const targetId = button.getAttribute("data-demo-toggle");
                const panel = document.getElementById(targetId);
                if (!panel) {
                    return;
                }

                panel.classList.toggle("is-open");
                const isOpen = panel.classList.contains("is-open");
                button.setAttribute("aria-expanded", isOpen ? "true" : "false");
            });
        });
    }

    function initNotificationHub() {
        const shell = document.querySelector("[data-notification-shell]");
        if (!shell || typeof signalR === "undefined") {
            return;
        }

        const connection = new signalR.HubConnectionBuilder()
            .withUrl("/hubs/notifications")
            .withAutomaticReconnect()
            .build();

        connection.on("notification-refresh", () => {
            window.location.reload();
        });

        connection.start().catch((error) => {
            console.warn("Notification hub baglantisi baslatilamadi.", error);
        });
    }

    document.addEventListener("DOMContentLoaded", () => {
        initToasts();
        initLoadingStates();
        initAuthDemoToggle();
        initNotificationHub();
    });
})();
