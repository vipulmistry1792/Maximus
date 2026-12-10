/*
 * Modern toast notifications for CCS ConfigUI.
 *   CcsToast.show({ severity, machine, errorType, message, action, timestamp })
 * Severity: 'info' | 'success' | 'warning' | 'error'. Errors/warnings persist until closed;
 * info/success auto-dismiss after 6s. Server-pushed notifications are rendered on load from a
 * JSON array in #toast-data.
 */
(function () {
    function host() {
        let h = document.querySelector('.toast-host');
        if (!h) {
            h = document.createElement('div');
            h.className = 'toast-host';
            document.body.appendChild(h);
        }
        return h;
    }

    function fmtTime(ts) {
        const d = ts ? new Date(ts) : new Date();
        return d.toLocaleString();
    }

    function esc(s) {
        return String(s == null ? '' : s).replace(/[&<>"']/g, c =>
            ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    }

    const CcsToast = {
        show(n) {
            const severity = (n.severity || 'info').toLowerCase();
            const persist = severity === 'error' || severity === 'warning';
            const el = document.createElement('div');
            el.className = 'toast ' + severity;

            el.innerHTML =
                '<div class="toast-head">' +
                '  <span class="toast-title">' + esc(n.errorType || defaultTitle(severity)) + '</span>' +
                '  <span>' +
                (n.machine ? '<span class="toast-machine">' + esc(n.machine) + '</span> ' : '') +
                '    <button class="toast-close" aria-label="Dismiss">&times;</button>' +
                '  </span>' +
                '</div>' +
                '<div class="toast-msg">' + esc(n.message) + '</div>' +
                (n.action ? '<div class="toast-action">→ ' + esc(n.action) + '</div>' : '') +
                '<div class="toast-time">' + esc(fmtTime(n.timestamp)) + '</div>';

            const close = () => {
                el.classList.add('hide');
                setTimeout(() => el.remove(), 200);
            };
            el.querySelector('.toast-close').addEventListener('click', close);

            host().appendChild(el);
            requestAnimationFrame(() => el.classList.add('show'));
            if (!persist) setTimeout(close, 6000);
            return el;
        },
        error(machine, errorType, message, action) {
            return this.show({ severity: 'error', machine, errorType, message, action });
        },
        success(machine, errorType, message) {
            return this.show({ severity: 'success', machine, errorType, message });
        }
    };

    function defaultTitle(sev) {
        return sev === 'error' ? 'Error' : sev === 'warning' ? 'Warning'
            : sev === 'success' ? 'Success' : 'Notice';
    }

    window.CcsToast = CcsToast;

    // Render server-pushed notifications on load.
    document.addEventListener('DOMContentLoaded', function () {
        const data = document.getElementById('toast-data');
        if (!data) return;
        try {
            JSON.parse(data.textContent || '[]').forEach(n => CcsToast.show(n));
        } catch (e) { /* ignore malformed */ }
    });
})();
