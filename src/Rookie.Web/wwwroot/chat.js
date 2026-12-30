// The few things that need the browser. Everything else is C#.
window.rookie = (() => {
    const themeKey = "rookie-theme";

    // With nothing saved, the page follows the system setting.
    const saved = localStorage.getItem(themeKey);
    if (saved) {
        document.documentElement.dataset.theme = saved;
    }

    // The same width as the phone layout in the stylesheets.
    const isPhone = () => matchMedia("(max-width: 40rem)").matches;

    // A phone always starts on a new chat, also after it reloads a tab left in the background.
    // This runs before Blazor reads the address.
    if (isPhone()) {
        history.replaceState(null, "", document.baseURI);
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

        // Enter sends; Shift+Enter adds a line. Phone keyboards have no Shift+Enter,
        // so there Enter adds a line and the Send button sends.
        initInput(textarea, component) {
            textarea.addEventListener("input", () => resize(textarea));
            textarea.addEventListener("keydown", event => {
                if (event.key === "Enter" && !event.shiftKey && !event.isComposing && !isPhone()) {
                    event.preventDefault();
                    component.invokeMethodAsync("SubmitAsync");
                }
            });
            // On a phone, selecting the box would open the keyboard over half the screen.
            if (!isPhone()) {
                textarea.focus();
            }
        },

        // Returns what was typed and empties the box.
        takeInput(textarea) {
            const text = textarea.value;
            textarea.value = "";
            resize(textarea);
            if (!isPhone()) {
                textarea.focus();
            }
            return text;
        },

        // Puts back a message that could not be sent, unless something new was typed meanwhile.
        restoreInput(textarea, text) {
            if (!textarea.value) {
                textarea.value = text;
                resize(textarea);
            }
        },

        // Keeps the newest text in view unless the user has scrolled up.
        follow(container, force) {
            if (!container.dataset.watched) {
                container.dataset.watched = "true";
                container.addEventListener("scroll", () => {
                    const fromBottom = container.scrollHeight - container.scrollTop - container.clientHeight;
                    container.dataset.follow = fromBottom < 60;
                });

                // The input bar grows with its text. Keep the newest message above it,
                // and match the height of the scroll bar's fade.
                const footer = container.querySelector(".footer");
                new ResizeObserver(() => {
                    container.parentElement.style.setProperty("--input-height", `${footer.offsetHeight}px`);
                    if (container.dataset.follow !== "false") {
                        container.scrollTop = container.scrollHeight;
                    }
                }).observe(footer);
            }

            if (force || container.dataset.follow !== "false") {
                container.scrollTop = container.scrollHeight;
                container.dataset.follow = "true";
            }
        }
    };
})();
