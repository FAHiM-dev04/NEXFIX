// NEXFIX 2026 App Shell: Theme Switcher, Sidebar Rail State, and Command Palette

(function () {
    const THEME_KEY = "nexfix_theme";
    const SIDEBAR_KEY = "nexfix_sidebar_expanded";

    // Apply saved theme immediately
    const savedTheme = localStorage.getItem(THEME_KEY) || "dark";
    document.documentElement.setAttribute("data-theme", savedTheme);

    document.addEventListener("DOMContentLoaded", function () {
        const body = document.body;

        // Restore desktop sidebar state
        if (localStorage.getItem(SIDEBAR_KEY) === "true" && window.innerWidth >= 992) {
            body.classList.add("nf-sidebar-expanded");
        }

        // Theme toggle button
        const themeToggle = document.getElementById("nfThemeToggle");
        const updateThemeIcon = (theme) => {
            if (!themeToggle) return;
            const icon = themeToggle.querySelector("i");
            if (icon) {
                icon.className = theme === "dark" ? "bi bi-sun" : "bi bi-moon-stars";
            }
            themeToggle.setAttribute("title", theme === "dark" ? "Switch to Light Mode" : "Switch to Dark Mode");
        };

        updateThemeIcon(document.documentElement.getAttribute("data-theme") || "dark");

        if (themeToggle) {
            themeToggle.addEventListener("click", function () {
                const current = document.documentElement.getAttribute("data-theme") || "dark";
                const next = current === "dark" ? "light" : "dark";
                document.documentElement.setAttribute("data-theme", next);
                localStorage.setItem(THEME_KEY, next);
                updateThemeIcon(next);
                window.dispatchEvent(new CustomEvent("nexfix:themechange", { detail: { theme: next } }));
            });
        }

        // Sidebar collapse/expand toggle
        const sidebarToggle = document.getElementById("nfSidebarToggle");
        const sidebarBackdrop = document.getElementById("nfSidebarBackdrop");

        if (sidebarToggle) {
            sidebarToggle.addEventListener("click", function () {
                if (window.innerWidth < 992) {
                    body.classList.toggle("nf-mobile-nav-open");
                } else {
                    body.classList.toggle("nf-sidebar-expanded");
                    localStorage.setItem(SIDEBAR_KEY, body.classList.contains("nf-sidebar-expanded"));
                }
            });
        }

        if (sidebarBackdrop) {
            sidebarBackdrop.addEventListener("click", function () {
                body.classList.remove("nf-mobile-nav-open");
            });
        }

        // Command Palette (Ctrl+K / Cmd+K)
        const cmdModalEl = document.getElementById("nfCommandPaletteModal");
        const cmdTrigger = document.getElementById("nfCommandTrigger");
        const cmdInput = document.getElementById("nfCommandInput");
        const cmdItems = Array.from(document.querySelectorAll(".nf-cmd-item"));

        let cmdModal = null;
        if (cmdModalEl && typeof bootstrap !== "undefined") {
            cmdModal = new bootstrap.Modal(cmdModalEl);
        }

        function openCommandPalette() {
            if (!cmdModal) return;
            if (cmdInput) {
                cmdInput.value = "";
                filterCommands("");
            }
            cmdModal.show();
        }

        function filterCommands(term) {
            const q = term.trim().toLowerCase();
            cmdItems.forEach((item) => {
                const text = (item.dataset.search || item.textContent || "").toLowerCase();
                item.style.display = !q || text.includes(q) ? "flex" : "none";
            });
        }

        if (cmdTrigger) {
            cmdTrigger.addEventListener("click", openCommandPalette);
        }

        if (cmdModalEl) {
            cmdModalEl.addEventListener("shown.bs.modal", function () {
                if (cmdInput) cmdInput.focus();
            });
        }

        if (cmdInput) {
            cmdInput.addEventListener("input", function () {
                filterCommands(cmdInput.value);
            });

            cmdInput.addEventListener("keydown", function (e) {
                if (e.key === "Enter") {
                    const firstVisible = cmdItems.find((el) => el.style.display !== "none");
                    if (firstVisible) {
                        window.location.href = firstVisible.getAttribute("href");
                    }
                }
            });
        }

        document.addEventListener("keydown", function (e) {
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
                e.preventDefault();
                openCommandPalette();
            }
        });
    });
})();
