// The few things that need the browser. Everything else is C#.
window.rookie = (() => {
    const themeKey = "rookie-theme";

    // With nothing saved, the page follows the system setting.
    const saved = localStorage.getItem(themeKey);
    if (saved) {
        document.documentElement.dataset.theme = saved;
    }

    function resize(textarea) {
        textarea.style.height = "auto";
        textarea.style.height = `${textarea.scrollHeight}px`;
    }

    return {
        toggleTheme() {
            const root = document.documentElement;
            const current = root.dataset.theme
                ?? (matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light");
            const next = current === "dark" ? "light" : "dark";
            root.dataset.theme = next;
            localStorage.setItem(themeKey, next);
        },

        // For example "Dec 22", in the browser's own time zone and language.
        shortDate(iso) {
            return new Date(iso).toLocaleDateString(undefined, { month: "short", day: "numeric" });
        },

        // Enter sends; Shift+Enter adds a line.
        initInput(textarea, component) {
            textarea.addEventListener("input", () => resize(textarea));
            textarea.addEventListener("keydown", event => {
                if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
                    event.preventDefault();
                    component.invokeMethodAsync("SubmitAsync");
                }
            });
            textarea.focus();
        },

        // Returns what was typed and empties the box.
        takeInput(textarea) {
            const text = textarea.value;
            textarea.value = "";
            resize(textarea);
            textarea.focus();
            return text;
        },

        // Keeps the newest text in view unless the user has scrolled up.
        follow(container, force) {
            if (!container.dataset.watched) {
                container.dataset.watched = "true";
                container.addEventListener("scroll", () => {
                    const fromBottom = container.scrollHeight - container.scrollTop - container.clientHeight;
                    container.dataset.follow = fromBottom < 60;
                });
            }

            if (force || container.dataset.follow !== "false") {
                container.scrollTop = container.scrollHeight;
                container.dataset.follow = "true";
            }
        }
    };
})();
