window.quizaluAudio = (() => {
    let ctx = null;

    function getContext() {
        if (!ctx) {
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (AudioCtx) {
                ctx = new AudioCtx();
            }
        }
        if (ctx && ctx.state === "suspended") {
            ctx.resume().catch(() => {});
        }
        return ctx;
    }

    function playHintClick() {
        const audio = getContext();
        if (!audio) return;
        const now = audio.currentTime;

        const osc = audio.createOscillator();
        const gain = audio.createGain();
        osc.type = "sine";
        osc.frequency.setValueAtTime(580, now);
        osc.frequency.exponentialRampToValueAtTime(290, now + 0.065);

        gain.gain.setValueAtTime(0.0001, now);
        gain.gain.linearRampToValueAtTime(0.075, now + 0.008);
        gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.075);

        osc.connect(gain);
        gain.connect(audio.destination);
        osc.start(now);
        osc.stop(now + 0.08);
    }

    function playCorrectChord() {
        const audio = getContext();
        if (!audio) return;
        const now = audio.currentTime;
        const notes = [523.25, 659.25, 783.99]; // C5, E5, G5

        notes.forEach((freq, i) => {
            const osc = audio.createOscillator();
            const gain = audio.createGain();
            osc.type = "triangle";
            osc.frequency.setValueAtTime(freq, now + i * 0.045);

            gain.gain.setValueAtTime(0.0001, now + i * 0.045);
            gain.gain.linearRampToValueAtTime(0.06, now + i * 0.045 + 0.02);
            gain.gain.exponentialRampToValueAtTime(0.0001, now + i * 0.045 + 0.55);

            osc.connect(gain);
            gain.connect(audio.destination);
            osc.start(now + i * 0.045);
            osc.stop(now + i * 0.045 + 0.58);
        });
    }

    return {
        playHintClick,
        playCorrectChord
    };
})();

window.quizaluUi = {
    copyText: async (text) => {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            const ta = document.createElement("textarea");
            ta.value = text;
            ta.style.position = "fixed";
            ta.style.opacity = "0";
            document.body.appendChild(ta);
            ta.select();
            const ok = document.execCommand("copy");
            document.body.removeChild(ta);
            return ok;
        }
    },
    scrollToBottom: (elementId) => {
        const el = document.getElementById(elementId);
        if (el) {
            el.scrollTop = el.scrollHeight;
        }
    },
    focusElement: (elementId, desktopOnly) => {
        if (desktopOnly && window.innerWidth <= 820) return;
        const el = document.getElementById(elementId);
        if (el) {
            el.focus();
            const len = el.value ? el.value.length : 0;
            try { el.setSelectionRange(len, len); } catch { }
        }
    },
    bindMobileInputFocus: (inputId, layoutSelector) => {
        const input = document.getElementById(inputId);
        const layout = document.querySelector(layoutSelector);
        if (!input || !layout || input.dataset.mobileBound === "1") return;
        input.dataset.mobileBound = "1";

        const updateHeight = () => {
            const h = window.visualViewport ? window.visualViewport.height : window.innerHeight;
            document.documentElement.style.setProperty("--app-height", `${Math.round(h)}px`);
        };
        updateHeight();

        if (window.visualViewport) {
            window.visualViewport.addEventListener("resize", updateHeight);
        }
        window.addEventListener("resize", updateHeight);

        input.addEventListener("focus", () => {
            layout.classList.add("mobile-input-focused");
            updateHeight();
        });

        input.addEventListener("blur", () => {
            layout.classList.remove("mobile-input-focused");
            updateHeight();
        });

        const leftPane = layout.querySelector(".game-left");
        if (leftPane) {
            leftPane.addEventListener("pointerdown", () => {
                if (window.innerWidth <= 820 && document.activeElement === input) {
                    input.blur();
                }
            });
        }
    },
    bindMinecraftSlashKeys: (elementId) => {
        const el = document.getElementById(elementId);
        if (!el || el.dataset.mcBound === "1") return;
        el.dataset.mcBound = "1";
        el.addEventListener("keydown", (e) => {
            const hasPopup = !!document.querySelector(".slash-popup");
            if (!hasPopup) return;
            if (e.key === "Tab" || e.key === "ArrowUp" || e.key === "ArrowDown") {
                e.preventDefault();
            }
        });
    }
};

window.quizaluTheme = (() => {
    const STORAGE_KEY = "quizalu_theme";

    function apply(theme) {
        if (theme === "dark") {
            document.documentElement.setAttribute("data-theme", "dark");
        } else {
            document.documentElement.removeAttribute("data-theme");
        }
    }

    function detectInitial() {
        const saved = localStorage.getItem(STORAGE_KEY);
        if (saved === "dark" || saved === "light") {
            apply(saved);
            return saved;
        }
        const tgScheme = window.Telegram && window.Telegram.WebApp && window.Telegram.WebApp.colorScheme;
        if (tgScheme === "dark" || tgScheme === "light") {
            apply(tgScheme);
            return tgScheme;
        }
        const prefersDark = window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
        const initial = prefersDark ? "dark" : "light";
        apply(initial);
        return initial;
    }

    function toggle() {
        const current = document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light";
        const next = current === "dark" ? "light" : "dark";
        localStorage.setItem(STORAGE_KEY, next);
        apply(next);
        return next;
    }

    function getCurrent() {
        return document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light";
    }

    detectInitial();
    return { toggle, getCurrent };
})();
