// QoraHub admin: small helpers called from the pages (no libraries).
window.qorahub = {
    // 1.9 R-SHOP-19-13: the phone bar «К оплате» leads to the bill.
    scrollToId: function (id) {
        var el = document.getElementById(id);
        if (el) el.scrollIntoView({ block: "start", behavior: "smooth" });
    },
    // R-SHOP-PRESET: after a ready product is picked the cursor goes after the name — the size or taste is typed next.
    focusEnd: function (id) {
        var input = document.getElementById(id);
        if (!input) return;
        input.focus();
        var end = input.value.length;
        try { input.setSelectionRange(end, end); } catch (e) { }
    },
    // R-ADMIN-DESIGN (0.22): a guest pressed «Позвать администратора» — two short tones, made by the browser (no sound file).
    callSound: function () {
        try {
            var Ctx = window.AudioContext || window.webkitAudioContext;
            if (!Ctx) return;
            var ctx = window.qorahub._ctx || (window.qorahub._ctx = new Ctx());
            if (ctx.state === "suspended") ctx.resume();
            [0, 0.28].forEach(function (at, i) {
                var o = ctx.createOscillator(), g = ctx.createGain();
                o.type = "sine";
                o.frequency.value = i === 0 ? 880 : 1175;
                g.gain.setValueAtTime(0.0001, ctx.currentTime + at);
                g.gain.exponentialRampToValueAtTime(0.25, ctx.currentTime + at + 0.02);
                g.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + at + 0.24);
                o.connect(g); g.connect(ctx.destination);
                o.start(ctx.currentTime + at); o.stop(ctx.currentTime + at + 0.26);
            });
        } catch (e) { /* no sound on this browser */ }
    },
    // Stage 1: print the receipt on the page (only .receipt-print is printed, see app.css @media print).
    printReceipt: function () { setTimeout(function () { window.print(); }, 50); },
    // Stage 1: put the cursor back into the till's search box after a sale.
    focus: function (selector) { var el = document.querySelector(selector); if (el) { el.focus(); if (el.select) el.select(); } },
    // 0.26: «Скачать Excel» — the file made by the server is saved by the browser.
    download: function (name, base64, type) {
        var bin = atob(base64), bytes = new Uint8Array(bin.length);
        for (var i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
        var url = URL.createObjectURL(new Blob([bytes], { type: type || "application/octet-stream" }));
        var a = document.createElement("a");
        a.href = url; a.download = name; document.body.appendChild(a); a.click();
        setTimeout(function () { URL.revokeObjectURL(url); a.remove(); }, 1000);
    },
    // 0.71 R-SHOP-BARCODE: a USB barcode scanner works as a keyboard — it types the code very fast and presses Enter.
    // A fast run of keys ended by Enter is a scan: it goes to the page (BarcodeScanner), not into a field or a button.
    // The keys are read by their place (e.code), so the code comes out the same with the Russian or Uzbek layout on.
    scanner: {
        _ref: null, _on: false, _buf: "", _typed: "", _start: 0, _last: 0,
        attach: function (ref) {
            var s = window.qorahub.scanner;
            s._ref = ref;
            if (!s._on) { window.addEventListener("keydown", s._key, true); s._on = true; }
        },
        detach: function (ref) {
            var s = window.qorahub.scanner;
            if (s._ref === ref) s._ref = null;
        },
        _char: function (e) {
            var m = /^(?:Digit|Numpad)(\d)$/.exec(e.code || "");
            if (m) return m[1];
            m = /^Key([A-Z])$/.exec(e.code || "");
            if (m) return e.shiftKey ? m[1] : m[1].toLowerCase();
            if (e.code === "Minus" || e.code === "NumpadSubtract") return "-";
            if (e.code === "Period" || e.code === "NumpadDecimal") return ".";
            return e.key && e.key.length === 1 && e.key !== " " ? e.key : null;
        },
        _key: function (e) {
            var s = window.qorahub.scanner;
            if (!s._ref || e.ctrlKey || e.altKey || e.metaKey) return;
            var now = performance.now();
            if (e.key === "Enter") {
                var code = s._buf, typed = s._typed;
                var fast = code.length >= 3 && now - s._last < 100 && s._last - s._start <= (code.length - 1) * 40;
                s._buf = s._typed = "";
                if (!fast) return;
                e.preventDefault();
                e.stopPropagation();
                var t = e.target;
                if (t && (t.tagName === "INPUT" || t.tagName === "TEXTAREA") && typed && t.value.slice(-typed.length) === typed) {
                    t.value = t.value.slice(0, t.value.length - typed.length);
                    t.dispatchEvent(new Event("input", { bubbles: true }));
                }
                s._ref.invokeMethodAsync("Scanned", code).catch(function () { });
                return;
            }
            var ch = s._char(e);
            if (ch === null) return;
            if (now - s._last > 60) { s._buf = ""; s._typed = ""; s._start = now; }
            s._buf += ch;
            s._typed += e.key;
            s._last = now;
        }
    },
    // The PIN pad on the sign-in page (the page is a plain form: the digits go into the PIN field).
    pin: function (key) {
        var input = document.querySelector("input.input-pin");
        if (!input) return;
        if (key === "back") input.value = input.value.slice(0, -1);
        else if (input.value.length < 6) input.value += key;
        var dots = document.querySelectorAll(".pin-dots span");
        dots.forEach(function (d, i) { d.classList.toggle("on", i < input.value.length); });
    },
    // R-THEME (0.26): «тёмная / светлая» — on the page now and remembered by this browser for the next page load
    theme: function (t) {
        try { localStorage.setItem("qorahub.theme", t === "light" ? "light" : "dark"); } catch (e) { }
        if (t === "light") document.documentElement.setAttribute("data-theme", "light");
        else document.documentElement.removeAttribute("data-theme");
    },
    // R-PC-SCREEN (0.26): the PC's screen — the browser reloads the picture by itself and, while control is on, sends the mouse
    // and the keys over the picture back to the page (x / y as 0..1 of the picture).
    screen: {
        start: function (img, box, url, page) {
            var s = window.qorahub.screen;
            s.stop();
            s._img = img; s._box = box; s._page = page; s._on = true; s._control = false; s._lastMove = 0;
            var next = function () {
                if (!s._on || s._img !== img) return;
                var probe = new Image();
                probe.onload = function () { if (s._on && s._img === img) { img.src = probe.src; } setTimeout(next, 500); };
                probe.onerror = function () { setTimeout(next, 1000); };
                probe.src = url + "?n=" + Date.now();
            };
            next();
            var pos = function (e) {
                var r = img.getBoundingClientRect();
                return { x: Math.min(1, Math.max(0, (e.clientX - r.left) / r.width)), y: Math.min(1, Math.max(0, (e.clientY - r.top) / r.height)) };
            };
            var btn = function (e) { return e.button === 2 ? "right" : e.button === 1 ? "middle" : "left"; };
            var send = function (kind, e, extra) {
                if (!s._control) return;
                var p = e && e.clientX !== undefined ? pos(e) : { x: 0, y: 0 };
                extra = extra || {};
                page.invokeMethodAsync("Input", kind, p.x, p.y, extra.button || null, extra.key || 0, !!extra.down, extra.delta || 0).catch(function () { });
            };
            s._handlers = {
                mousemove: function (e) { var t = Date.now(); if (t - s._lastMove < 80) return; s._lastMove = t; send("move", e); },
                mousedown: function (e) { if (!s._control) return; e.preventDefault(); box.focus(); send("down", e, { button: btn(e) }); },
                mouseup: function (e) { if (!s._control) return; e.preventDefault(); send("up", e, { button: btn(e) }); },
                contextmenu: function (e) { if (s._control) e.preventDefault(); },
                wheel: function (e) { if (!s._control) return; e.preventDefault(); send("wheel", e, { delta: e.deltaY > 0 ? -120 : 120 }); },
                keydown: function (e) { if (!s._control) return; e.preventDefault(); send("key", null, { key: e.keyCode, down: true }); },
                keyup: function (e) { if (!s._control) return; e.preventDefault(); send("key", null, { key: e.keyCode, down: false }); }
            };
            ["mousemove", "mousedown", "mouseup", "contextmenu"].forEach(function (n) { img.addEventListener(n, s._handlers[n]); });
            img.addEventListener("wheel", s._handlers.wheel, { passive: false });
            box.addEventListener("keydown", s._handlers.keydown);
            box.addEventListener("keyup", s._handlers.keyup);
        },
        control: function (on) {
            var s = window.qorahub.screen;
            s._control = !!on;
            if (on && s._box) s._box.focus();
        },
        stop: function () {
            var s = window.qorahub.screen;
            s._on = false; s._control = false;
            if (s._img && s._handlers) {
                ["mousemove", "mousedown", "mouseup", "contextmenu", "wheel"].forEach(function (n) { s._img.removeEventListener(n, s._handlers[n]); });
                s._box.removeEventListener("keydown", s._handlers.keydown);
                s._box.removeEventListener("keyup", s._handlers.keyup);
            }
            s._img = null; s._box = null; s._page = null; s._handlers = null;
        }
    }
};
// Browsers allow sound only after the person clicked the page once: prepare it on the first click.
document.addEventListener("click", function () {
    try {
        var Ctx = window.AudioContext || window.webkitAudioContext;
        if (Ctx && !window.qorahub._ctx) window.qorahub._ctx = new Ctx();
        if (window.qorahub._ctx && window.qorahub._ctx.state === "suspended") window.qorahub._ctx.resume();
    } catch (e) { }
}, { once: false, passive: true });
document.addEventListener("input", function (e) {
    if (e.target && e.target.classList && e.target.classList.contains("input-pin")) window.qorahub.pin("");
});

// 0.33 (phone): a tap on a menu item closes the drawer (the page changes without a reload).
document.addEventListener("click", function (e) {
    if (e.target.closest && e.target.closest(".sidebar .nav-item")) {
        var t = document.getElementById("nav-toggle");
        if (t) t.checked = false;
    }
});

// R-THEME fix (0.34.1): a menu click (Blazor's enhanced navigation) copies the <html> tag from the server's page, which knows
// nothing of the browser's theme, and so dropped the light theme. Put it back at once, before the page is drawn.
new MutationObserver(function () {
    var light = false;
    try { light = localStorage.getItem("qorahub.theme") === "light"; } catch (e) { }
    if (light && document.documentElement.getAttribute("data-theme") !== "light") document.documentElement.setAttribute("data-theme", "light");
}).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });

// 0.42 (owner 2026-10-20): the menu. Groups fold with ⌄ and «☰» hides the whole menu on a wide screen
// (on a phone «☰» opens it over the page, as before). Kept in cookies so the server draws the next page the same way.
(function () {
    var year = 60 * 60 * 24 * 365;
    function setCookie(name, value) { document.cookie = name + "=" + encodeURIComponent(value) + ";path=/;max-age=" + year + ";samesite=lax"; }
    document.addEventListener("toggle", function (e) {
        var d = e.target;
        if (!d.classList || !d.classList.contains("nav-group")) return;
        var folded = [];
        document.querySelectorAll("details.nav-group").forEach(function (g) { if (!g.open) folded.push(g.getAttribute("data-group")); });
        setCookie("qh.nav", folded.join(","));
    }, true);
    document.addEventListener("click", function (e) {
        var burger = e.target.closest && e.target.closest(".nav-burger");
        if (!burger || window.matchMedia("(max-width: 860px)").matches) return;
        e.preventDefault();
        var app = document.querySelector(".app");
        if (!app) return;
        var hidden = app.classList.toggle("sidebar-hidden");
        setCookie("qh.sidebar", hidden ? "hidden" : "shown");
    }, true);
})();

// 0.45 R-ADMIN-LIVE: the hall timers tick every second in the browser; the server sends fresh numbers every 10 seconds.
// [data-until] counts down to that moment (unix ms), [data-since] counts up from it; the bar under a card follows [data-from]…[data-until].
(function () {
    function clock(ms) {
        if (ms < 0) ms = 0;
        var t = Math.floor(ms / 1000), h = Math.floor(t / 3600), m = Math.floor(t / 60) % 60, s = t % 60;
        return h + ":" + (m < 10 ? "0" : "") + m + ":" + (s < 10 ? "0" : "") + s;
    }
    // 1.18.5 R-CLOCK-VIEW: the server's clock is the one that bills, so the tiles count by it, not by the phone's own clock.
    // Each render stamps the server's time in [data-server-now]; a fresh stamp read here gives server − browser.
    // A stamp is never newer than the moment it is read, so the largest of the last few readings is the closest one.
    var samples = [], skew = 0;
    function sync(t) {
        document.querySelectorAll("[data-server-now]").forEach(function (el) {
            var v = el.getAttribute("data-server-now");
            if (!v || el.qhStamp === v) return;
            el.qhStamp = v;
            samples.push(+v - t);
            if (samples.length > 6) samples.shift();
            skew = Math.max.apply(null, samples);
        });
    }
    setInterval(function () {
        var t = Date.now();
        sync(t);
        var now = t + skew;
        document.querySelectorAll("[data-until]").forEach(function (el) {
            var until = +el.getAttribute("data-until");
            if (el.hasAttribute("data-from")) {
                var from = +el.getAttribute("data-from");
                el.style.width = Math.max(0, Math.min(100, (until - now) * 100 / Math.max(1, until - from))) + "%";
            } else el.textContent = clock(until - now);
        });
        document.querySelectorAll("[data-since]").forEach(function (el) { el.textContent = clock(now - +el.getAttribute("data-since")); });
    }, 1000);
})();

// 0.74 R-PLACES-MULTI: «Игровые места» — select PCs like on the Windows desktop. Press the mouse on an empty spot of the hall
// ([data-band-area]) and drag: every tile the frame touches is selected. Ctrl/Shift + drag adds to the selection,
// Ctrl + click on a tile adds or removes one PC, a click on an empty spot or Esc clears the selection.
window.qorahub.band = {
    _ref: null, _on: false, _drag: null, _box: null,
    attach: function (ref) {
        var b = window.qorahub.band;
        b._ref = ref;
        if (b._on) return;
        document.addEventListener("mousedown", b._down, true);
        document.addEventListener("click", b._click, true);
        document.addEventListener("keydown", b._key);
        b._on = true;
    },
    detach: function (ref) {
        var b = window.qorahub.band;
        if (b._ref === ref) { b._ref = null; b._stop(); }
    },
    _area: function (el) { return el && el.closest ? el.closest("[data-band-area]") : null; },
    _empty: function (el) {
        return !el.closest(".place-card, button, a, input, select, textarea, label, summary, .menu, .menu-backdrop, .selection-bar, .modal-backdrop");
    },
    _down: function (e) {
        var b = window.qorahub.band;
        if (!b._ref || e.button !== 0 || !b._area(e.target) || !b._empty(e.target)) return;
        b._drag = { x: e.clientX, y: e.clientY, moved: false, add: e.ctrlKey || e.shiftKey || e.metaKey, area: b._area(e.target) };
        document.addEventListener("mousemove", b._move);
        document.addEventListener("mouseup", b._up);
        e.preventDefault(); // no text selection while dragging
    },
    _hits: function (r) {
        var b = window.qorahub.band, ids = [];
        b._drag.area.querySelectorAll(".place-card[data-place-id]").forEach(function (c) {
            var t = c.getBoundingClientRect();
            var hit = t.left < r.right && t.right > r.left && t.top < r.bottom && t.bottom > r.top;
            c.classList.toggle("band-hit", hit);
            if (hit) ids.push(c.getAttribute("data-place-id"));
        });
        return ids;
    },
    _rect: function (e) {
        var d = window.qorahub.band._drag;
        return { left: Math.min(d.x, e.clientX), top: Math.min(d.y, e.clientY), right: Math.max(d.x, e.clientX), bottom: Math.max(d.y, e.clientY) };
    },
    _move: function (e) {
        var b = window.qorahub.band, d = b._drag;
        if (!d) return;
        if (!d.moved && Math.abs(e.clientX - d.x) + Math.abs(e.clientY - d.y) < 6) return;
        d.moved = true;
        if (!b._box) { b._box = document.createElement("div"); b._box.className = "band-box"; document.body.appendChild(b._box); }
        var r = b._rect(e);
        b._box.style.left = r.left + "px"; b._box.style.top = r.top + "px";
        b._box.style.width = (r.right - r.left) + "px"; b._box.style.height = (r.bottom - r.top) + "px";
        b._hits(r);
    },
    _up: function (e) {
        var b = window.qorahub.band, d = b._drag;
        if (!d) return;
        var ids = d.moved ? b._hits(b._rect(e)) : [];
        b._stop();
        if (!b._ref) return;
        if (d.moved) b._ref.invokeMethodAsync("Band", ids, d.add);
        else if (!d.add) b._ref.invokeMethodAsync("Clear");
    },
    _stop: function () {
        var b = window.qorahub.band;
        document.removeEventListener("mousemove", b._move);
        document.removeEventListener("mouseup", b._up);
        if (b._box) { b._box.remove(); b._box = null; }
        document.querySelectorAll(".band-hit").forEach(function (c) { c.classList.remove("band-hit"); });
        b._drag = null;
    },
    _click: function (e) {
        var b = window.qorahub.band;
        if (!b._ref || !(e.ctrlKey || e.metaKey)) return;
        var card = e.target.closest && e.target.closest(".place-card[data-place-id]");
        if (!card || !b._area(card) || e.target.closest(".menu, .kebab, input")) return;
        e.preventDefault();
        e.stopPropagation();
        b._ref.invokeMethodAsync("Toggle", card.getAttribute("data-place-id"));
    },
    _key: function (e) {
        var b = window.qorahub.band;
        if (e.key !== "Escape" || !b._ref) return;
        // A window is open (the PC's window, «Назначить тариф», «Рассчитать»): Esc closes it; otherwise Esc clears the selection.
        var close = document.querySelectorAll(".modal-backdrop .modal-head .icon-btn");
        if (close.length > 0) close[close.length - 1].click();
        else b._ref.invokeMethodAsync("Clear");
    }
};

// 0.93 R-ADMIN-EASY-2: short sounds made by the browser (no files). «call» — a guest calls, «soon» — 5 minutes left,
// «over» — the time is over, «offline» — a playing PC is gone. Switched off per browser («Звук: выкл» in the bell).
window.qorahub.soundOn = function () {
    try { return localStorage.getItem("qh-sound") !== "off"; } catch (e) { return true; }
};
window.qorahub.setSound = function (on) {
    try { localStorage.setItem("qh-sound", on ? "on" : "off"); } catch (e) { }
};
// 1.5 R-DASH-4: small per-browser choices (the dashboard hall «Крупно / Компактно»)
window.qorahub.pref = function (key) {
    try { return localStorage.getItem("qh-" + key); } catch (e) { return null; }
};
window.qorahub.setPref = function (key, value) {
    try { localStorage.setItem("qh-" + key, value); } catch (e) { }
};
window.qorahub.sound = function (kind) {
    if (!window.qorahub.soundOn()) return;
    if (kind === "call") { window.qorahub.callSound(); return; }
    var tones = { soon: [[660, 0, 0.18]], over: [[784, 0, 0.16], [523, 0.22, 0.3]], offline: [[392, 0, 0.18], [392, 0.26, 0.18], [330, 0.52, 0.3]] }[kind];
    if (!tones) return;
    try {
        var Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) return;
        var ctx = window.qorahub._ctx || (window.qorahub._ctx = new Ctx());
        if (ctx.state === "suspended") ctx.resume();
        tones.forEach(function (t) {
            var o = ctx.createOscillator(), g = ctx.createGain(), at = ctx.currentTime + t[1];
            o.type = kind === "offline" ? "triangle" : "sine";
            o.frequency.value = t[0];
            g.gain.setValueAtTime(0.0001, at);
            g.gain.exponentialRampToValueAtTime(0.22, at + 0.02);
            g.gain.exponentialRampToValueAtTime(0.0001, at + t[2]);
            o.connect(g); g.connect(ctx.destination);
            o.start(at); o.stop(at + t[2] + 0.02);
        });
    } catch (e) { /* no sound on this browser */ }
};

// 0.93 R-ADMIN-EASY-3: keys. F2 — the client search at the top. «Игровые места» ([data-hotkeys=places]), not in a field:
// type a place's number — its window opens; in the window Enter = the main button ([data-hotkey=primary]), Esc = close.
// «Магазин»: Enter outside a field = «Продать» ([data-hotkey=sell]).
(function () {
    var buf = "", timer = null;
    function typing(el) { return el && el.closest && el.closest("input, textarea, select, [contenteditable=true]"); }
    function click(el) { if (el && !el.disabled) { el.click(); return true; } return false; }
    function digitsOf(text) { var m = (text || "").match(/\d+/g); return m ? String(+m[m.length - 1]) : null; }
    // R-PLACES-KEYS (1.16.1, owner 25.11 item 2.07): the cards and the hall map («Карта зала») both — before, the map did nothing
    function openPlace(num) {
        var tiles = document.querySelectorAll("[data-test=place-tile], [data-test=hall-tile]");
        for (var i = 0; i < tiles.length; i++) {
            var name = tiles[i].querySelector(".place-name, .hall-name");
            if (name && digitsOf(name.textContent) === String(+num)) { click(tiles[i].querySelector(".place-body") || tiles[i]); return; }
        }
    }
    // the digit by the key's place too: NumLock off, another layout
    function digitOf(e) {
        if (/^\d$/.test(e.key)) return e.key;
        var m = /^(?:Digit|Numpad)(\d)$/.exec(e.code || "");
        return m && !e.shiftKey ? m[1] : null;
    }
    document.addEventListener("keydown", function (e) {
        if (e.defaultPrevented || e.ctrlKey || e.altKey || e.metaKey) return;
        if (e.key === "F2") {
            var search = document.querySelector(".topbar-search input");
            if (search) { e.preventDefault(); search.focus(); search.select(); }
            return;
        }
        var places = document.querySelector("[data-hotkeys=places]");
        var win = document.querySelector("[data-test=place-window]");
        if (places && win) {
            if (e.key === "Escape") { e.preventDefault(); click(win.querySelector("[data-test=place-window-close]")); return; }
            if (e.key === "Enter" && !typing(e.target) && !(e.target.closest && e.target.closest("button, a, summary"))) {
                if (click(win.querySelector("[data-hotkey=primary]"))) e.preventDefault();
            }
            return;
        }
        // 1.7 R-CASH-17-3: Esc closes the open window on every page (on «Игровые места» the band's own key handler does it)
        if (e.key === "Escape" && !(window.qorahub.band && window.qorahub.band._ref)) {
            var closers = document.querySelectorAll(".modal-backdrop .modal-head .icon-btn");
            if (closers.length > 0) { e.preventDefault(); closers[closers.length - 1].click(); return; }
        }
        var digit = digitOf(e);
        if (places && !typing(e.target) && !document.querySelector(".modal-backdrop") && digit !== null) {
            e.preventDefault();
            buf = (buf + digit).slice(-4);
            clearTimeout(timer);
            timer = setTimeout(function () { var n = buf; buf = ""; openPlace(n); }, 650);
            return;
        }
        if (e.key === "Enter" && !typing(e.target) && !(e.target.closest && e.target.closest("button, a, summary"))) {
            if (click(document.querySelector("[data-hotkey=sell]"))) e.preventDefault();
        }
    });
})();

// R-SIMPLE-14 (0.94): the same way of saving everywhere. In a block with data-unsaved="text" a typed change shows the bar
// «Есть несохранённые изменения · Сохранить» at the bottom; «Сохранить» in the bar presses the «Сохранить» of the edited card.
// Leaving the page (a link, the menu, closing the tab) with unsaved changes asks first. data-unsaved-nobar: only the question.
(function () {
    var dirty = null; // { root, card }
    var bar = null;
    function saveButton(card, root, enabledOnly) {
        var scope = card || root;
        var list = scope ? scope.querySelectorAll("button.btn-primary, button[data-save]") : [];
        for (var i = list.length - 1; i >= 0; i--) if ((!enabledOnly || !list[i].disabled) && list[i].offsetParent !== null) return list[i];
        return null;
    }
    function hide() { dirty = null; if (bar) bar.hidden = true; }
    function show(root) {
        if (root.hasAttribute("data-unsaved-nobar")) return;
        if (!bar) {
            bar = document.createElement("div");
            bar.className = "unsaved-bar";
            bar.setAttribute("data-test", "unsaved-bar");
            bar.innerHTML = '<span class="dot dot-warn"></span><b></b><span class="grow"></span><button type="button" class="btn btn-primary btn-sm"></button>';
            bar.querySelector("button").addEventListener("click", function () {
                var b = dirty && saveButton(dirty.card, dirty.root, true);
                if (b) { b.scrollIntoView({ block: "center", behavior: "smooth" }); b.click(); }
                hide();
            });
            document.body.appendChild(bar);
        }
        bar.querySelector("b").textContent = root.getAttribute("data-unsaved");
        bar.querySelector("button").textContent = root.getAttribute("data-unsaved-save") || "OK";
        bar.hidden = false;
    }
    function onEdit(e) {
        var t = e.target;
        if (!t || !t.closest || t.type === "search") return;
        var root = t.closest("[data-unsaved]");
        if (!root) return;
        var card = t.closest(".card, section, .modal");
        if (card && !root.contains(card) || root.hasAttribute("data-unsaved-nobar")) card = null;
        if (!saveButton(card, root)) return; // saved at once (a switch with no «Сохранить») — nothing to remind about
        dirty = { root: root, card: card };
        show(root);
    }
    document.addEventListener("input", onEdit, true);
    document.addEventListener("change", onEdit, true);
    document.addEventListener("click", function (e) {
        var t = e.target && e.target.closest ? e.target : null;
        if (!t || !dirty) return;
        if (!document.body.contains(dirty.root)) { hide(); return; }
        // a save button of the edited block: the change is being saved
        var b = t.closest("button.btn-primary, button[data-save]");
        if (b && dirty.root.contains(b)) { hide(); return; }
        // leaving: a link, or a section switch of «Настройки»
        var away = t.closest("a[href]") || t.closest(".subnav button");
        if (away && !(bar && bar.contains(away))) {
            if (!window.confirm(dirty.root.getAttribute("data-unsaved-leave") || "?")) { e.preventDefault(); e.stopImmediatePropagation(); return; }
            hide();
        }
    }, true);
    window.addEventListener("beforeunload", function (e) {
        if (dirty && document.body.contains(dirty.root)) { e.preventDefault(); e.returnValue = ""; }
    });
})();

// 1.15.2 R-ONE-LOGIN-TABS: one browser = one sign-in. When another employee signs in in another tab of this browser,
// this tab says so plainly (it now works as that employee too) instead of quietly changing the name at the top.
(function () {
    var KEY = "qh-me";
    function marker() { return document.getElementById("qh-me"); }
    function remember() {
        var m = marker();
        if (!m) return;
        try { localStorage.setItem(KEY, JSON.stringify({ id: m.dataset.id, name: m.dataset.name, at: Date.now() })); } catch (e) { }
        var old = document.getElementById("qh-switched");
        if (old) old.remove();
    }
    function warn(name) {
        var m = marker();
        if (!m || document.getElementById("qh-switched")) return;
        var bar = document.createElement("div");
        bar.id = "qh-switched";
        bar.className = "one-login-bar";
        bar.setAttribute("role", "alert");
        bar.setAttribute("data-test", "one-login-switched");
        var text = document.createElement("span");
        text.textContent = (m.dataset.switched || "{0}").split("{0}").join(name || "?").split("{1}").join(m.dataset.name || "");
        var btn = document.createElement("button");
        btn.className = "btn btn-primary btn-sm";
        btn.textContent = m.dataset.reload || "↻";
        btn.onclick = function () { location.reload(); };
        bar.appendChild(text); bar.appendChild(btn);
        document.body.appendChild(bar);
    }
    window.addEventListener("storage", function (e) {
        if (e.key !== KEY || !e.newValue) return;
        var m = marker();
        if (!m) return;
        try {
            var other = JSON.parse(e.newValue);
            if (other && other.id && other.id !== m.dataset.id) warn(other.name);
        } catch (x) { }
    });
    document.addEventListener("DOMContentLoaded", remember);
    if (document.readyState !== "loading") remember();
    if (window.Blazor && Blazor.addEventListener) { try { Blazor.addEventListener("enhancedload", remember); } catch (e) { } }
})();
