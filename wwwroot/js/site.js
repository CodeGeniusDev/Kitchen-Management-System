// Kitchen Management System - shared client-side script
// Handles the responsive sidebar toggle.

(function () {
    const sidebar = document.getElementById('sidebar');
    const overlay = document.getElementById('sidebarOverlay');
    const toggle = document.getElementById('sidebarToggle');

    function setSidebar(open) {
        sidebar.classList.toggle('open', open);
        overlay.classList.toggle('show', open);
    }

    if (toggle) {
        toggle.addEventListener('click', function () {
            setSidebar(!sidebar.classList.contains('open'));
        });
    }

    if (overlay) {
        overlay.addEventListener('click', function () {
            setSidebar(false);
        });
    }
})();
