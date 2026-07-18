(() => {
    const bootstrapJson = document.getElementById("dashboard-bootstrap");
    if (!bootstrapJson || typeof Chart === "undefined" || typeof signalR === "undefined") {
        return;
    }

    const state = JSON.parse(bootstrapJson.textContent || "{}");
    const charts = new Map();
    const dashboardRoot = document.querySelector(".dashboard-page");
    const activityFeed = document.querySelector("[data-dashboard-activity-feed]");
    const onlineCountElements = document.querySelectorAll("[data-online-user-count], [data-dashboard-online-user-count]");
    const connectionDots = document.querySelectorAll("[data-dashboard-connection-dot]");
    const fontFamily = getComputedStyle(document.body).fontFamily;
    const theme = getComputedStyle(document.documentElement);
    const chartText = theme.getPropertyValue("--sp-text").trim() || "#334155";
    const chartMuted = theme.getPropertyValue("--sp-muted").trim() || "#64748b";
    const chartBorder = theme.getPropertyValue("--sp-border").trim() || "rgba(148, 163, 184, 0.18)";
    const chartSurface = theme.getPropertyValue("--sp-surface").trim() || "#ffffff";
    const chartPrimary = theme.getPropertyValue("--sp-primary").trim() || "#1d4ed8";
    const chartSuccess = theme.getPropertyValue("--sp-success").trim() || "#0f766e";
    const chartWarning = theme.getPropertyValue("--sp-warning").trim() || "#f59e0b";
    const palette = [
        chartPrimary,
        chartSuccess,
        chartWarning,
        "#7c3aed",
        "#db2777",
        "#2563eb",
        "#14b8a6",
        "#d97706",
        "#16a34a",
        "#475569"
    ];

    Chart.defaults.font.family = fontFamily;
    Chart.defaults.color = chartMuted;
    Chart.defaults.borderColor = chartBorder;
    Chart.defaults.animation.duration = 700;

    const commonOptions = {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
            legend: {
                position: "top",
                align: "start",
                labels: {
                    color: chartText,
                    usePointStyle: true,
                    boxWidth: 8,
                    boxHeight: 8,
                    padding: 18
                }
            },
            tooltip: {
                backgroundColor: chartSurface,
                titleColor: chartText,
                bodyColor: chartText,
                borderColor: chartBorder,
                borderWidth: 1,
                padding: 12,
                cornerRadius: 12,
                displayColors: true,
                usePointStyle: true,
                callbacks: {
                    label: function(context) {
                        const dataset = context.dataset;
                        const chartMeta = context.chart.$spChartMeta || {};
                        const valueFormat = dataset.$spValueFormat || "number";
                        const currencyCode = chartMeta.currencyCode || "TRY";
                        const parsed = typeof context.parsed === "object"
                            ? (context.parsed.y ?? context.parsed.x ?? 0)
                            : context.parsed;
                        const value = Number(parsed || 0);

                        if (valueFormat === "currency") {
                            return `${dataset.label}: ${new Intl.NumberFormat("tr-TR", { style: "currency", currency: currencyCode, maximumFractionDigits: 2 }).format(value)}`;
                        }

                        return `${dataset.label}: ${new Intl.NumberFormat("tr-TR").format(value)}`;
                    }
                }
            }
        },
        scales: {
            x: {
                ticks: { color: chartMuted, maxRotation: 0 },
                grid: { color: "rgba(148, 163, 184, 0.12)" }
            },
            y: {
                beginAtZero: true,
                ticks: { color: chartMuted },
                grid: { color: "rgba(148, 163, 184, 0.12)" }
            }
        }
    };

    function buildDataset(dataset, index) {
        const borderColor = dataset.borderColors || dataset.borderColor || palette[index % palette.length];
        const backgroundColor = dataset.backgroundColors || dataset.backgroundColor || borderColor;

        return {
            label: dataset.label,
            data: dataset.data || [],
            borderColor,
            backgroundColor,
            borderWidth: dataset.borderWidth ?? 2,
            fill: dataset.fill ?? false,
            tension: dataset.tension ?? 0.35,
            yAxisID: dataset.yAxisId || undefined,
            borderRadius: dataset.borderRadius ?? 12,
            $spValueFormat: dataset.valueFormat || "number"
        };
    }

    function buildConfig(chart) {
        const datasets = (chart.datasets || []).map((dataset, index) => buildDataset(dataset, index));
        const isDoughnutLike = chart.type === "doughnut" || chart.type === "pie";
        const hasRightAxis = datasets.some(x => x.yAxisID === "y1");

        const config = {
            type: chart.type,
            data: {
                labels: chart.labels || [],
                datasets
            },
            options: {
                ...commonOptions,
                indexAxis: chart.horizontal ? "y" : "x",
                plugins: {
                    ...commonOptions.plugins,
                    legend: {
                        ...commonOptions.plugins.legend,
                        display: chart.showLegend !== false
                    }
                }
            }
        };

        if (hasRightAxis) {
            config.options.scales = {
                ...commonOptions.scales,
                y1: {
                    beginAtZero: true,
                    position: "right",
                    ticks: { color: chartMuted },
                    grid: { display: false }
                }
            };
        }

        if (isDoughnutLike) {
            delete config.options.scales;
        }

        return config;
    }

    function formatValue(value, kind, currencyCode) {
        if (kind === "currency") {
            return new Intl.NumberFormat("tr-TR", {
                style: "currency",
                currency: currencyCode || "TRY",
                maximumFractionDigits: 2
            }).format(Number(value || 0));
        }

        if (kind === "text") {
            return String(value ?? "");
        }

        return new Intl.NumberFormat("tr-TR").format(Number(value || 0));
    }

    function updateKpi(delta) {
        if (!delta || !delta.key) {
            return;
        }

        const card = document.querySelector(`[data-stat-key="${CSS.escape(delta.key)}"]`);
        if (!card) {
            return;
        }

        const valueElement = card.querySelector(".stat-card-value");
        const kind = card.dataset.statKind || delta.valueKind || "number";
        const currencyCode = card.dataset.statCurrency || delta.currencyCode || "TRY";

        if (kind === "text") {
            const textValue = delta.textValue ?? valueElement?.textContent ?? "";
            if (valueElement) {
                valueElement.textContent = textValue;
            }
            card.dataset.statValue = textValue;
            return;
        }

        const currentRaw = Number(card.dataset.statValue || 0);
        const nextRaw = currentRaw + Number(delta.delta || 0);
        card.dataset.statValue = String(nextRaw);
        if (valueElement) {
            valueElement.textContent = formatValue(nextRaw, kind, currencyCode);
        }
    }

    function updateChart(delta) {
        if (!delta || !delta.chartKey) {
            return;
        }

        const chart = charts.get(delta.chartKey);
        if (!chart) {
            return;
        }

        const labels = chart.data.labels || [];
        let labelIndex = labels.findIndex(x => x === delta.label);
        if (labelIndex < 0) {
            labels.push(delta.label);
            labelIndex = labels.length - 1;
            chart.data.datasets.forEach(dataset => {
                dataset.data.push(0);
            });
        }

        (delta.seriesDeltas || []).forEach(seriesDelta => {
            const dataset = chart.data.datasets.find(x => x.label === seriesDelta.seriesLabel);
            if (!dataset) {
                return;
            }

            const current = Number(dataset.data[labelIndex] || 0);
            dataset.data[labelIndex] = current + Number(seriesDelta.delta || 0);
        });

        chart.update();
    }

    function buildActivityElement(activity) {
        const article = document.createElement("article");
        article.className = "activity-item dashboard-activity-item";
        article.dataset.activityItem = "true";

        const timestamp = activity.timestampUtc ? new Date(activity.timestampUtc) : null;
        const timeText = timestamp && !Number.isNaN(timestamp.getTime())
            ? timestamp.toLocaleTimeString("tr-TR", { hour: "2-digit", minute: "2-digit" })
            : "";

        article.innerHTML = `
            <div class="activity-icon dashboard-activity-icon">
                <i class="${activity.icon || "bi bi-broadcast"}"></i>
            </div>
            <div class="activity-body dashboard-activity-body">
                <div class="activity-meta dashboard-activity-meta">
                    <strong>${activity.userName || "System"}</strong>
                    <span>${activity.role || "-"}</span>
                    <time>${timeText}</time>
                </div>
                <h4>${activity.title || ""}</h4>
                <p>${activity.description || ""}</p>
            </div>
            <div class="activity-actions">
                <span class="text-muted small">Canli</span>
            </div>`;

        return article;
    }

    function updateActivityFeed(activities) {
        if (!activityFeed || !Array.isArray(activities) || activities.length === 0) {
            return;
        }

        const emptyState = activityFeed.querySelector(".sp-empty-state");
        if (emptyState) {
            emptyState.remove();
        }

        activities.slice().reverse().forEach(activity => {
            const element = buildActivityElement(activity);
            activityFeed.prepend(element);
        });

        while (activityFeed.querySelectorAll("[data-activity-item]").length > 20) {
            activityFeed.lastElementChild?.remove();
        }
    }

    function updatePresence(count) {
        if (typeof count !== "number" || count < 0) {
            return;
        }

        onlineCountElements.forEach(element => {
            element.textContent = new Intl.NumberFormat("tr-TR").format(count);
        });

        connectionDots.forEach(dot => {
            dot.classList.remove("dashboard-status-offline", "dashboard-status-reconnecting", "dashboard-status-online");
            dot.classList.add("dashboard-status-online");
        });
    }

    function setConnectionState(stateName) {
        connectionDots.forEach(dot => {
            dot.classList.remove("dashboard-status-offline", "dashboard-status-reconnecting", "dashboard-status-online");
            dot.classList.add(`dashboard-status-${stateName}`);
        });
    }

    function showToast(toast) {
        if (!toast || !toast.message) {
            return;
        }

        const container = document.querySelector(".sp-toast-stack");
        if (!container) {
            return;
        }

        const item = document.createElement("div");
        item.className = `toast align-items-center border-0 sp-toast sp-toast-${toast.variant || "info"}`;
        item.setAttribute("role", "status");
        item.setAttribute("aria-live", "polite");
        item.setAttribute("aria-atomic", "true");
        item.setAttribute("data-bs-autohide", "true");
        item.setAttribute("data-bs-delay", "3500");
        item.innerHTML = `
            <div class="d-flex">
                <div class="toast-body">
                    <i class="bi bi-bell-fill"></i>
                    <strong class="me-1">${toast.title || "StockPilot"}</strong>
                    <span>${toast.message}</span>
                </div>
                <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Kapat"></button>
            </div>`;

        container.appendChild(item);
        bootstrap.Toast.getOrCreateInstance(item).show();
    }

    function applyUpdate(update) {
        if (!update) {
            return;
        }

        (update.kpiDeltas || []).forEach(updateKpi);
        (update.chartDeltas || []).forEach(updateChart);
        updateActivityFeed(update.activities || []);

        if (typeof update.onlineUsersCount === "number") {
            updatePresence(update.onlineUsersCount);
        }

        if (update.toast) {
            showToast(update.toast);
        }
    }

    state.charts = state.charts || [];
    if (typeof state.onlineUsersCount === "number") {
        updatePresence(state.onlineUsersCount);
    }
    state.charts.forEach(chart => {
        const canvas = document.getElementById(`chart-${chart.key}`);
        if (!canvas || !chart.hasData) {
            return;
        }

        canvas.$spChartMeta = { currencyCode: chart.currencyCode || state.currencyCode || "TRY" };
        charts.set(chart.key, new Chart(canvas, buildConfig(chart)));
    });

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/dashboard")
        .withAutomaticReconnect()
        .build();

    connection.on("dashboard-update", applyUpdate);

    connection.onreconnecting(() => setConnectionState("reconnecting"));
    connection.onreconnected(() => setConnectionState("online"));
    connection.onclose(() => setConnectionState("offline"));

    connection.start()
        .then(() => setConnectionState("online"))
        .catch((error) => {
            console.warn("Dashboard hub baglantisi baslatilamadi.", error);
            setConnectionState("offline");
        });

    window.addEventListener("load", () => {
        document.querySelectorAll("[data-chart-skeleton]").forEach(skeleton => skeleton.classList.add("is-hidden"));
    });

    document.querySelectorAll("[data-dashboard-online-pill]").forEach((pill) => {
        pill.addEventListener("click", () => {
            const statusText = pill.querySelector("small");
            if (statusText) {
                statusText.textContent = connection.state === "Connected" ? "Bagli" : "Baglaniyor";
            }
        });
    });
})();
