mergeInto(LibraryManager.library, {
    // Copies text to the browser clipboard.
    // Uses the async Clipboard API when it is available (HTTPS or localhost, and
    // the page is not in an iframe without allow="clipboard-write"); otherwise
    // falls back to a hidden textarea and execCommand('copy').
    CopyToClipboard: function (textPtr) {
        var text = UTF8ToString(textPtr);

        function fallbackCopy() {
            var area = document.createElement('textarea');
            area.value = text;
            area.setAttribute('readonly', '');
            area.style.position = 'fixed';
            area.style.top = '-1000px';
            area.style.opacity = '0';
            document.body.appendChild(area);
            area.select();
            try { document.execCommand('copy'); } catch (e) { console.warn('Copy to clipboard failed', e); }
            document.body.removeChild(area);
        }

        if (navigator.clipboard && window.isSecureContext) {
            navigator.clipboard.writeText(text).catch(fallbackCopy);
        } else {
            fallbackCopy();
        }
    }
});
