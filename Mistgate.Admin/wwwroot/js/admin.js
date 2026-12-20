// Light / dark theme of the admin panel: the choice is kept in localStorage (default: the system preference) and
// applied before the page is drawn. Any element with data-admin-theme-toggle switches it.
(function () {
    const storageKey = "mistgate-admin-theme";
    const root = document.documentElement;

    function preferred() {
        const stored = localStorage.getItem(storageKey);
        if (stored === "light" || stored === "dark") {
            return stored;
        }

        return window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
    }

    function apply(theme) {
        if (root.getAttribute("data-bs-theme") !== theme) {
            root.setAttribute("data-bs-theme", theme);
        }
    }

    apply(preferred());

    document.addEventListener("click", function (event) {
        if (!event.target.closest("[data-admin-theme-toggle]")) {
            return;
        }

        const next = root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";
        localStorage.setItem(storageKey, next);
        apply(next);
    });

    // Page updates may rewrite the attributes of <html>: keep the chosen theme.
    new MutationObserver(function () {
        apply(preferred());
    }).observe(root, { attributes: true, attributeFilter: ["data-bs-theme"] });
})();

// The viewer's time zone (IANA name), so the panel can show times in it.
window.mistgateAdmin = {
    timeZone: function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone || "";
    }
};
