// Kitchen Management System - shared client-side script
// Sidebar toggle, user dropdown, calendar, toasts, modal helper, Lucide icons.

(function () {
    'use strict';

    // ---------- Lucide icons ----------
    function renderIcons() {
        if (window.lucide && lucide.createIcons) lucide.createIcons();
    }
    document.addEventListener('DOMContentLoaded', renderIcons);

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

    // ---------- Dropdowns (generic: any .dropdown with [data-dropdown-toggle]) ----------
    document.querySelectorAll('.dropdown').forEach((wrap) => {
        const btn = wrap.querySelector('[data-dropdown-toggle]');
        if (!btn) return;
        btn.addEventListener('click', (e) => {
            e.stopPropagation();
            const wasOpen = wrap.classList.contains('open');
            document.querySelectorAll('.dropdown.open').forEach(d => d.classList.remove('open'));
            if (!wasOpen) wrap.classList.add('open');
        });
    });
    document.addEventListener('click', (e) => {
        document.querySelectorAll('.dropdown.open').forEach(d => {
            if (!d.contains(e.target)) d.classList.remove('open');
        });
    });

    // ---------- Calendar ----------
    const calGrid = document.getElementById('calGrid');
    const calTitle = document.getElementById('calTitle');
    const calPrev = document.getElementById('calPrev');
    const calNext = document.getElementById('calNext');
    const dateLabel = document.getElementById('selectedDateLabel');

    if (calGrid) {
        const orderDates = new Set(window.kmOrderDates || []);
        let viewDate = new Date();
        viewDate.setDate(1);
        let selected = new Date();

        const DOW = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'];

        function iso(d) {
            return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
        }

        function render() {
            const y = viewDate.getFullYear();
            const m = viewDate.getMonth();
            calTitle.textContent = viewDate.toLocaleDateString('en-US', { month: 'long', year: 'numeric' });

            let html = DOW.map(d => `<div class="cal-dow">${d}</div>`).join('');

            const firstDow = new Date(y, m, 1).getDay();
            const daysInMonth = new Date(y, m + 1, 0).getDate();
            const todayIso = iso(new Date());
            const selIso = iso(selected);

            // leading blanks from previous month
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
            selected = new Date(btn.dataset.date + 'T00:00:00');
            if (dateLabel) {
                dateLabel.textContent = selected.toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' });
            }
            render();
        });

        if (calPrev) calPrev.addEventListener('click', () => { viewDate.setMonth(viewDate.getMonth() - 1); render(); });
        if (calNext) calNext.addEventListener('click', () => { viewDate.setMonth(viewDate.getMonth() + 1); render(); });

        render();
    }

    // ---------- Sidebar stock health ----------
    const stockEl = document.getElementById('stockHealthValue');
    if (stockEl && typeof window.kmLowStockTotal === 'number') {
        stockEl.textContent = window.kmLowStockTotal;
    }

    // ---------- Toasts ----------
    document.querySelectorAll('[data-toast]').forEach((t) => {
        const kill = () => t.remove();
        const timer = setTimeout(kill, 5000);
        const close = t.querySelector('[data-toast-close]');
        if (close) close.addEventListener('click', () => { clearTimeout(timer); kill(); });
    });

    // ---------- Global search (informational - modules not built yet) ----------
    const globalSearch = document.getElementById('globalSearch');
    if (globalSearch) {
        globalSearch.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') {
                e.preventDefault();
                kmToast('info', 'Search', 'Global search will be available once more modules are built.');
            }
        });
    }

    // ---------- Dynamic toast helper (used by JS-only actions) ----------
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

    // ---------- Modal helper ----------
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
