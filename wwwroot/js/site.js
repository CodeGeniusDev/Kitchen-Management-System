// Kitchen Management System - shared client-side script
// Sidebar, dropdowns, toasts, modal, and HTMX partial-navigation helpers.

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
    function setDropdown(wrap, open, focusMenu = false) {
        if (!wrap) return;
        wrap.classList.toggle('open', open);
        const btn = wrap.querySelector('[data-dropdown-toggle]');
        if (btn) btn.setAttribute('aria-expanded', open ? 'true' : 'false');
        if (open && focusMenu) {
            const first = wrap.querySelector('[role="menuitem"]');
            if (first) first.focus();
        }
    }

    document.addEventListener('click', (e) => {
        const btn = e.target.closest('[data-dropdown-toggle]');
        if (btn) {
            const wrap = btn.closest('.dropdown');
            if (!wrap) return;
            e.stopPropagation();
            const wasOpen = wrap.classList.contains('open');
            document.querySelectorAll('.dropdown.open').forEach(d => setDropdown(d, false));
            setDropdown(wrap, !wasOpen);
            return;
        }
        document.querySelectorAll('.dropdown.open').forEach(d => {
            if (!d.contains(e.target)) setDropdown(d, false);
        });
    });

    document.addEventListener('keydown', (e) => {
        const openDropdown = document.querySelector('.dropdown.open');
        if (e.key === 'Escape' && openDropdown) {
            const btn = openDropdown.querySelector('[data-dropdown-toggle]');
            setDropdown(openDropdown, false);
            if (btn) btn.focus();
            e.preventDefault();
        }
        if ((e.key === 'ArrowDown' || e.key === 'Enter' || e.key === ' ') &&
            e.target.matches('[data-dropdown-toggle]')) {
            const wrap = e.target.closest('.dropdown');
            if (wrap && !wrap.classList.contains('open')) {
                e.preventDefault();
                document.querySelectorAll('.dropdown.open').forEach(d => setDropdown(d, false));
                setDropdown(wrap, true, true);
            }
        }
    });

    // ---------- Header title + active navigation ----------
    function syncChromeFromContent() {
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
        syncChromeFromContent();
        reparseValidation();
    }
    document.addEventListener('DOMContentLoaded', initPage);
    document.body.addEventListener('htmx:afterSettle', initPage);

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
