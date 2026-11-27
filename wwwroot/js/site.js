(function () {
    'use strict';

    // 1. Dark / Light Theme Toggle
    const themeToggleBtn = document.getElementById('themeToggleBtn');
    const themeToggleLabel = document.getElementById('themeToggleLabel');

    function syncThemeLabel(theme) {
        if (themeToggleLabel) {
            themeToggleLabel.textContent = theme === 'dark' ? 'Light Mode' : 'Dark Mode';
        }
    }

    const currentTheme = document.documentElement.getAttribute('data-bs-theme') || 'dark';
    syncThemeLabel(currentTheme);

    if (themeToggleBtn) {
        themeToggleBtn.addEventListener('click', function () {
            const active = document.documentElement.getAttribute('data-bs-theme') || 'dark';
            const next = active === 'dark' ? 'light' : 'dark';
            document.documentElement.setAttribute('data-bs-theme', next);
            try {
                localStorage.setItem('edse-theme', next);
            } catch (e) { }
            syncThemeLabel(next);
        });
    }

    // Helper to display non-intrusive client alerts
    function showClientAlert(message, type) {
        const host = document.getElementById('edseClientAlertHost');
        if (!host) return;
        const alertEl = document.createElement('div');
        alertEl.className = `alert alert-${type} alert-dismissible fade show shadow-sm`;
        alertEl.setAttribute('role', 'alert');
        alertEl.textContent = message;

        const closeBtn = document.createElement('button');
        closeBtn.type = 'button';
        closeBtn.className = 'btn-close';
        closeBtn.setAttribute('data-bs-dismiss', 'alert');
        closeBtn.setAttribute('aria-label', 'Close');
        alertEl.appendChild(closeBtn);

        host.innerHTML = '';
        host.appendChild(alertEl);
    }

    // 2. Audited On-Demand PII Reveal Toggle
    function getAntiForgeryToken() {
        const tokenInput = document.querySelector('#edseCsrfForm input[name="__RequestVerificationToken"]')
            || document.querySelector('input[name="__RequestVerificationToken"]');
        return tokenInput ? tokenInput.value : '';
    }

    document.addEventListener('click', async function (event) {
        const btn = event.target.closest('.js-reveal-btn');
        if (!btn) return;

        const recordId = btn.getAttribute('data-record-id');
        const container = btn.closest('[data-reveal-container]') || document;
        const emailEl = container.querySelector(`.js-pii-email[data-record-id="${recordId}"]`);
        const phoneEl = container.querySelector(`.js-pii-phone[data-record-id="${recordId}"]`);
        const refEl = container.querySelector(`.js-pii-ref[data-record-id="${recordId}"]`);

        const isRevealed = btn.getAttribute('data-revealed') === 'true';
        if (isRevealed) {
            if (emailEl) emailEl.textContent = emailEl.getAttribute('data-masked') || '';
            if (phoneEl) phoneEl.textContent = phoneEl.getAttribute('data-masked') || '';
            if (refEl) refEl.textContent = refEl.getAttribute('data-masked') || '';
            btn.setAttribute('data-revealed', 'false');
            btn.textContent = 'Reveal';
            btn.classList.remove('btn-warning');
            btn.classList.add('btn-outline-info');
            return;
        }

        const originalLabel = btn.textContent;
        btn.disabled = true;
        btn.textContent = 'Auditing...';

        try {
            const response = await fetch(`/Records/Reveal/${encodeURIComponent(recordId)}`, {
                method: 'POST',
                headers: {
                    'X-CSRF-TOKEN': getAntiForgeryToken(),
                    'X-Requested-With': 'XMLHttpRequest',
                    'Accept': 'application/json'
                }
            });

            if (!response.ok) {
                let errMsg = 'Unable to reveal protected fields.';
                try {
                    const errBody = await response.json();
                    if (errBody && errBody.error) errMsg = errBody.error;
                } catch (e) { }
                showClientAlert(errMsg, 'danger');
                btn.textContent = originalLabel;
                return;
            }

            const payload = await response.json();
            if (emailEl) emailEl.textContent = payload.contactEmail || '';
            if (phoneEl) phoneEl.textContent = payload.contactPhone || '';
            if (refEl) refEl.textContent = payload.nationalIdOrRef || '';

            btn.setAttribute('data-revealed', 'true');
            btn.textContent = 'Mask';
            btn.classList.remove('btn-outline-info');
            btn.classList.add('btn-warning');
        } catch (err) {
            showClientAlert('Network error occurred while verifying authorization.', 'danger');
            btn.textContent = originalLabel;
        } finally {
            btn.disabled = false;
        }
    });

    // 3. Delete Record Confirmation Modal Wiring
    const deleteModal = document.getElementById('deleteRecordModal');
    if (deleteModal) {
        deleteModal.addEventListener('show.bs.modal', function (event) {
            const trigger = event.relatedTarget;
            if (!trigger) return;

            const recordId = trigger.getAttribute('data-record-id');
            const recordCode = trigger.getAttribute('data-record-code');
            const codeTarget = document.getElementById('deleteModalRecordCode');
            const deleteForm = document.getElementById('deleteRecordForm');

            if (codeTarget) codeTarget.textContent = recordCode || '';
            if (deleteForm && recordId) {
                deleteForm.action = `/Records/Delete/${encodeURIComponent(recordId)}`;
            }
        });
    }

    // 4. Demo Credential Quick-Fill on Login Page
    document.addEventListener('click', function (event) {
        const demoBtn = event.target.closest('.js-demo-fill');
        if (!demoBtn) return;

        const emailInput = document.getElementById('Email');
        const passwordInput = document.getElementById('Password');
        if (emailInput) emailInput.value = demoBtn.getAttribute('data-email') || '';
        if (passwordInput) passwordInput.value = demoBtn.getAttribute('data-password') || '';
    });
})();
