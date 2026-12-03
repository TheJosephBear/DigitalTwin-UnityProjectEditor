// Asks the browser to confirm leaving the page (closing the tab, reloading, Back) while enabled.
// Browsers show their own generic message, a custom text is ignored.
mergeInto(LibraryManager.library, {
    SetLeaveWarning: function (enabled) {
        if (!window.__leaveGuard) {
            window.__leaveGuard = { enabled: false };
            window.addEventListener('beforeunload', function (e) {
                if (!window.__leaveGuard.enabled) return;
                e.preventDefault();
                e.returnValue = ''; // Older browsers need it set to show the dialog
                return '';
            });
        }
        window.__leaveGuard.enabled = !!enabled;
    }
});
