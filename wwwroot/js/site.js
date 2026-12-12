// Kitchen Management System - shared client-side script
// Sidebar, dropdowns, calendar, toasts, modal, HTMX partial-navigation helpers.

(function () {
    'use strict';

    // ---------- Lucide icons ----------
    function renderIcons() {
        if (window.lucide && lucide.createIcons) {
            lucide.createIcons();
        } else {
            // Script failed to load (offline etc.) - hide icon placeholders
            // so the layout never shows empty colored boxes.
            document.body.classList.add('no-lucide');
        }
    }

    // ---------- Sidebar (mobile) ----------
    const sidebar = document.getElementById('sidebar');
    const overlay = document.getElementById('sidebarOverlay');
    const toggle = document.getElementById('sidebarToggle');

    function setSidebar(open) {
        if (!sidebar) return;
        sidebar.classList.toggle('open', open);
        if (overlay) overlay.classList.toggle('show', open);
    }
    if (toggle) toggle.addEventListener('click', () => setSidebar(!sidebar.classList.contains('open')));
    if (overlay) overlay.addEventListener('click', () => setSidebar(false));

    // ---------- Dropdowns (generic: .dropdown with [data-dropdown-toggle]) ----------
    document.addEventListener('click', (e) => {
        const btn = e.target.closest('[data-dropdown-toggle]');
        if (btn) {
            const wrap = btn.closest('.dropdown');
            if (!wrap) return;
            e.stopPropagation();
            const wasOpen = wrap.classList.contains('open');
            document.querySelectorAll('.dropdown.open').forEach(d => d.classList.remove('open'));
            if (!wasOpen) wrap.classList.add('open');
            return;
        }
        document.querySelectorAll('.dropdown.open').forEach(d => {
            if (!d.contains(e.target)) d.classList.remove('open');
        });
    });

    // ---------- Calendar ----------
    function initCalendar() {
        const calGrid = document.getElementById('calGrid');
        const calTitle = document.getElementById('calTitle');
        if (!calGrid || calGrid.dataset.kmInit === '1') return;
        calGrid.dataset.kmInit = '1';

        let orderDates = new Set();
        function refreshOrderDates() {
            orderDates = new Set();
            // Re-query every time: #km-dash-data is replaced on each HTMX swap.
            const el = document.getElementById('km-dash-data');
            if (el) {
                try {
                    const data = JSON.parse(el.textContent);
                    orderDates = new Set(data.orderDates || []);
                } catch (err) { /* ignore bad JSON */ }
            }
        }
        refreshOrderDates();

        const calPrev = document.getElementById('calPrev');
        const calNext = document.getElementById('calNext');
        const dateLabel = document.getElementById('selectedDateLabel');

        let viewDate = new Date();
        viewDate.setDate(1);
        let selected = new Date();
        const DOW = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'];

        const iso = (d) => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');

        function render() {
            refreshOrderDates(); // km-dash-data is replaced on every HTMX swap
            const y = viewDate.getFullYear();
            const m = viewDate.getMonth();
            if (calTitle) calTitle.textContent = viewDate.toLocaleDateString('en-US', { month: 'long', year: 'numeric' });

            let html = DOW.map(d => `<div class="cal-dow">${d}</div>`).join('');
            const firstDow = new Date(y, m, 1).getDay();
            const daysInMonth = new Date(y, m + 1, 0).getDate();
            const todayIso = iso(new Date());
            const selIso = iso(selected);

            for (let i = 0; i < firstDow; i++) html += '<div></div>';

            for (let d = 1; d <= daysInMonth; d++) {
                const date = new Date(y, m, d);
                const key = iso(date);
                const cls = ['cal-day'];
                if (key === todayIso) cls.push('today');
                if (key === selIso) cls.push('selected');
                html += `<button type="button" class="${cls.join(' ')}" data-date="${key}">
                    ${d}${orderDates.has(key) ? '<span class="dot"></span>' : ''}
                </button>`;
            }
            calGrid.innerHTML = html;
        }

        calGrid.addEventListener('click', (e) => {
            const btn = e.target.closest('.cal-day');
            if (!btn) return;
            const key = btn.dataset.date;
            // Days with orders link straight to the Orders list filtered to that date.
            if (orderDates.has(key)) {
                window.location.href = '/Orders?dateFrom=' + key + '&dateTo=' + key;
                return;
            }
            selected = new Date(key + 'T00:00:00');
            if (dateLabel) {
                dateLabel.textContent = selected.toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' });
            }
            render();
        });
        if (calPrev) calPrev.addEventListener('click', () => { viewDate.setMonth(viewDate.getMonth() - 1); render(); });
        if (calNext) calNext.addEventListener('click', () => { viewDate.setMonth(viewDate.getMonth() + 1); render(); });

        render();
    }

    // ---------- Sidebar stock health + title + active nav ----------
    let stockHealthRequest = null;
    function syncChromeFromContent() {
        const dataEl = document.getElementById('km-dash-data');
        const stockEl = document.getElementById('stockHealthValue');
        if (dataEl && stockEl) {
            try {
                const data = JSON.parse(dataEl.textContent);
                if (typeof data.lowStock === 'number') stockEl.textContent = data.lowStock;
            } catch (err) { /* ignore */ }
        } else if (stockEl && stockEl.textContent.trim() === '—' && !stockHealthRequest) {
            stockHealthRequest = fetch('/Inventory/LowStockCount')
                .then(res => res.ok ? res.json() : null)
                .then(data => {
                    if (data && Number.isInteger(data.lowStock)) stockEl.textContent = data.lowStock;
                })
                .catch(() => { /* keep the placeholder when stock data is unavailable */ });
        }

        // Header title + document title come from the OOB-swapped span
        const titleEl = document.getElementById('htmxPageTitle');
        const appName = (document.body && document.body.dataset.appName) || 'Kitchen Management System';
        if (titleEl && titleEl.textContent.trim()) {
            document.title = titleEl.textContent.trim() + ' - ' + appName;
        }

        // Active sidebar state based on the current URL
        const path = window.location.pathname.toLowerCase();
        document.querySelectorAll('.sidebar-nav .nav-link, .sidebar-bottom .nav-link').forEach(a => {
            a.classList.remove('active');
        });
        let activeHref = null;
        if (path.startsWith('/ingredients')) activeHref = '/ingredients';
        else if (path === '/' || path === '') activeHref = '/';
        if (activeHref !== null) {
            document.querySelectorAll('.sidebar-nav .nav-link').forEach(a => {
                const href = (a.getAttribute('href') || '').split('?')[0].toLowerCase();
                if (href === activeHref || (activeHref === '/' && href === '/')) a.classList.add('active');
            });
        }
    }

    // ---------- jQuery unobtrusive validation re-parse after swaps ----------
    function reparseValidation() {
        try {
            if (window.jQuery && jQuery.validator && jQuery.validator.unobtrusive) {
                jQuery.validator.unobtrusive.parse('#main-content');
            }
        } catch (err) { /* validation plugin absent - server-side still works */ }
    }

    // ---------- Run initializers on first load AND after every HTMX swap ----------
    function initPage() {
        renderIcons();
        initCalendar();
        syncChromeFromContent();
        reparseValidation();
    }
    document.addEventListener('DOMContentLoaded', initPage);
    document.body.addEventListener('htmx:afterSettle', initPage);

    // ---------- Cross-tab session sync (BroadcastChannel + localStorage fallback) ----------
    // When another tab logs in as a different user or logs out, this tab
    // immediately reloads (new identity) or redirects to Login.
    (function initAuthSync() {
        const CHANNEL = 'kitchen-auth';
        let bc = null;
        try { bc = new BroadcastChannel(CHANNEL); } catch (e) { /* fallback below */ }

        function handle(msg) {
            if (!msg) return;
            if (msg.type === 'logout') {
                window.location.href = '/Account/Login?session=logout';
            } else if (msg.type === 'login') {
                // If the signed-in identity differs from this tab's, reload.
                const mine = document.body && document.body.dataset.userId;
                if (mine && msg.userId && String(msg.userId) !== String(mine)) {
                    window.location.reload();
                }
            }
        }

        if (bc) {
            bc.onmessage = (e) => handle(e.data);
        } else {
            window.addEventListener('storage', (e) => {
                if (e.key === CHANNEL) handle(JSON.parse(e.newValue || 'null'));
            });
        }

        // Expose a broadcast helper for login/logout pages
        window.kmAuthBroadcast = function (msg) {
            try {
                if (bc) bc.postMessage(msg);
                else localStorage.setItem(CHANNEL, JSON.stringify(msg));
            } catch (e) { /* ignore */ }
        };

        // Announce this tab's identity on load (other tabs reload if different)
        const myId = document.body && document.body.dataset.userId;
        if (myId) kmAuthBroadcast({ type: 'login', userId: myId });

        // Broadcast logout when any logout form is submitted
        document.addEventListener('submit', (e) => {
            const f = e.target;
            if (f && f.action && f.action.includes('/Account/Logout')) {
                kmAuthBroadcast({ type: 'logout' });
            }
        }, true);
    })();

    // ---------- Stale antiforgery / session-changed (from server HX-Trigger) ----------
    document.body.addEventListener('sessionChanged', () => {
        kmToast('warning', 'Session changed', 'Your session changed. Reloading…');
        setTimeout(() => window.location.reload(), 800);
    });

    // ---------- Back/forward cache: revalidate session on restore ----------
    window.addEventListener('pageshow', (e) => {
        if (e.persisted) window.location.reload();
    });

    // ---------- Server-triggered toasts (HX-Trigger "showToast" events) ----------
    document.body.addEventListener('showToast', (e) => {
        const v = e.detail && e.detail.value ? e.detail.value : {};
        kmToast(v.type || 'success', 'Success', v.msg || 'Done.');
    });

    // ---------- HTMX error handling ----------
    document.body.addEventListener('htmx:responseError', (e) => {
        const status = e.detail && e.detail.xhr ? e.detail.xhr.status : 0;
        const msg = status === 404 ? 'Page not found.'
                  : status === 403 ? 'You do not have permission for this action.'
                  : status === 401 ? 'Please sign in again.'
                  : status >= 500 ? 'Server error - please try again.'
                  : 'Request failed (' + status + ').';
        kmToast('error', 'Error', msg);
    });
    document.body.addEventListener('htmx:sendError', () => {
        kmToast('error', 'Network error', 'Could not reach the server. Check your connection.');
    });

    // ---------- Global search (informational - modules not built yet) ----------
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' && e.target && e.target.id === 'globalSearch') {
            e.preventDefault();
            kmToast('info', 'Search', 'Global search will be available once more modules are built.');
        }
    });

    // ---------- Dynamic toast helper ----------
    window.kmToast = function (type, title, msg) {
        let wrap = document.querySelector('.toast-wrap');
        if (!wrap) {
            wrap = document.createElement('div');
            wrap.className = 'toast-wrap';
            document.body.appendChild(wrap);
        }
        const icons = { success: 'check', error: 'circle-alert', warning: 'triangle-alert', info: 'info' };
        const el = document.createElement('div');
        el.className = 'toast t-' + (type === 'info' ? 'warning' : type);
        el.innerHTML = `<i data-lucide="${icons[type] || 'info'}"></i>
            <div><div class="t-title"></div><div class="t-msg"></div></div>
            <button type="button" class="t-close" aria-label="Close"><i data-lucide="x" style="width:14px;height:14px;"></i></button>`;
        el.querySelector('.t-title').textContent = title;
        el.querySelector('.t-msg').textContent = msg;
        wrap.appendChild(el);
        renderIcons();
        setTimeout(() => el.remove(), 5000);
        el.querySelector('.t-close').addEventListener('click', () => el.remove());
    };

    // ---------- User deactivate confirmation (delegated - survives HTMX swaps) ----------
    document.addEventListener('click', (e) => {
        const btn = e.target.closest('[data-confirm-deactivate]');
        if (!btn) return;
        const id = btn.getAttribute('data-user-id');
        const name = btn.getAttribute('data-user-name');
        const idInput = document.getElementById('deactivateId');
        const text = document.getElementById('deactivateText');
        if (idInput) idInput.value = id;
        if (text) text.textContent = `Deactivate ${name}? They will no longer be able to log in.`;
        if (window.kmModal) window.kmModal.show('deactivateModal');
    });
    document.addEventListener('click', (e) => {
        if (e.target.closest('#deactivateConfirm')) {
            const form = document.getElementById('deactivateForm');
            if (form) form.submit();
        }
    });

    // ---------- Global search (debounced, keyboard navigable) ----------
    (function initGlobalSearch() {
        const input = document.getElementById('globalSearch');
        const panel = document.getElementById('globalSearchResults');
        const wrap = document.getElementById('globalSearchWrap');
        if (!input || !panel) return;

        let debounceTimer = null;
        let activeIndex = -1;
        let lastQuery = '';

        function close() {
            panel.hidden = true;
            input.setAttribute('aria-expanded', 'false');
            activeIndex = -1;
        }
        function open() {
            panel.hidden = false;
            input.setAttribute('aria-expanded', 'true');
        }
        function items() { return Array.from(panel.querySelectorAll('.search-item')); }

        function setActive(idx) {
            const list = items();
            list.forEach(el => el.classList.remove('active'));
            activeIndex = idx;
            if (idx >= 0 && list[idx]) {
                list[idx].classList.add('active');
                list[idx].scrollIntoView({ block: 'nearest' });
                input.setAttribute('aria-activedescendant', list[idx].dataset.searchIndex);
            }
        }

        async function run(q) {
            if (q === lastQuery) return;
            lastQuery = q;
            try {
                const res = await fetch('/Search/Results?q=' + encodeURIComponent(q));
                if (!res.ok) return;
                panel.innerHTML = await res.text();
                renderIcons();
                open();
            } catch (err) { /* offline - keep previous panel */ }
        }

        input.addEventListener('input', () => {
            clearTimeout(debounceTimer);
            const q = input.value.trim();
            if (q.length < 2) {
                panel.innerHTML = '';
                lastQuery = '';
                close();
                return;
            }
            debounceTimer = setTimeout(() => run(q), 300);
        });

        input.addEventListener('keydown', (e) => {
            const list = items();
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                if (list.length) setActive(Math.min(activeIndex + 1, list.length - 1));
            } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                if (list.length) setActive(Math.max(activeIndex - 1, 0));
            } else if (e.key === 'Enter') {
                const target = activeIndex >= 0 ? items()[activeIndex] : list[0];
                if (target) {
                    e.preventDefault();
                    window.location.href = target.getAttribute('href');
                }
            } else if (e.key === 'Escape') {
                close();
                input.blur();
            }
        });

        document.addEventListener('click', (e) => {
            if (wrap && !wrap.contains(e.target)) close();
        });
        panel.addEventListener('click', (e) => {
            if (e.target.closest('.search-item')) close();
        });
    })();

    // ---------- Notification bell refresh (>=60s, paused when tab hidden) ----------
    let lastBellRefresh = 0;
    async function refreshBell() {
        if (document.hidden) return;
        if (Date.now() - lastBellRefresh < 60000) return;
        lastBellRefresh = Date.now();
        try {
            const res = await fetch('/Notifications/Bell');
            if (!res.ok) return;
            const html = await res.text();
            const current = document.getElementById('notifDropdown');
            if (!current) return;
            const tmp = document.createElement('div');
            tmp.innerHTML = html;
            const fresh = tmp.querySelector('#notifDropdown');
            if (fresh) {
                current.replaceWith(fresh);
                renderIcons();
            }
        } catch (err) { /* bell refresh is best-effort */ }
    }
    document.body.addEventListener('htmx:afterSettle', refreshBell);
    document.addEventListener('DOMContentLoaded', refreshBell);

    // ---------- Modal helper ----------
    document.addEventListener('click', (e) => {
        const opener = e.target.closest('[data-modal-open]');
        if (opener) window.kmModal && window.kmModal.show(opener.getAttribute('data-modal-open'));
    });
    window.kmModal = {
        show(id) {
            const el = document.getElementById(id);
            if (el) { el.style.display = 'flex'; renderIcons(); }
        },
        hide(id) {
            const el = document.getElementById(id);
            if (el) el.style.display = 'none';
        }
    };
    document.addEventListener('click', (e) => {
        if (e.target.matches('[data-modal-close]')) {
            const modal = e.target.closest('.km-modal');
            if (modal) modal.style.display = 'none';
        }
    });
})();
