document.addEventListener('DOMContentLoaded', () => {
    const themeToggle = document.getElementById('dark-mode-toggle');
    const htmlElement = document.documentElement;

    // Check for saved theme preference or default to light.
    const savedTheme = localStorage.getItem('theme') || 'light';
    htmlElement.setAttribute('data-theme', savedTheme);
    updateToggleIcon(savedTheme);

    if (themeToggle) {
        themeToggle.addEventListener('click', () => {
            const currentTheme = htmlElement.getAttribute('data-theme');
            const newTheme = currentTheme === 'light' ? 'dark' : 'light';

            htmlElement.setAttribute('data-theme', newTheme);
            localStorage.setItem('theme', newTheme);
            updateToggleIcon(newTheme);
        });
    }

    const AppUi = (() => {
        const toastStack = document.getElementById('appToastStack');
        const flashSeed = document.getElementById('appFlashMessages');

        const confirmModalElement = document.getElementById('appConfirmModal');
        const confirmTitleElement = document.getElementById('appConfirmTitle');
        const confirmTitleTextElement = document.getElementById('appConfirmTitleText');
        const confirmMessageElement = document.getElementById('appConfirmMessage');
        const confirmIconElement = document.getElementById('appConfirmIcon');
        const confirmAcceptButton = document.getElementById('appConfirmAccept');
        const confirmCancelButton = document.getElementById('appConfirmCancel');

        const toastTypeConfig = {
            success: {
                icon: 'bi-check-circle-fill',
                stateClass: 'is-success'
            },
            error: {
                icon: 'bi-exclamation-triangle-fill',
                stateClass: 'is-error'
            },
            warning: {
                icon: 'bi-exclamation-circle-fill',
                stateClass: 'is-warning'
            },
            info: {
                icon: 'bi-info-circle-fill',
                stateClass: 'is-info'
            }
        };

        let confirmModal = null;
        let confirmResolver = null;
        let confirmAccepted = false;

        function escapeHtml(value) {
            return (value || '')
                .toString()
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#39;');
        }

        function buildToastElement(message, type) {
            const config = toastTypeConfig[type] || toastTypeConfig.info;
            const toast = document.createElement('div');
            toast.className = `app-toast ${config.stateClass}`;
            toast.setAttribute('role', 'status');

            toast.innerHTML = `
                <div class="app-toast__icon"><i class="bi ${config.icon}"></i></div>
                <div class="app-toast__content">${escapeHtml(message)}</div>
                <button type="button" class="app-toast__close" aria-label="Cerrar notificación">
                    <i class="bi bi-x-lg"></i>
                </button>
            `;

            return toast;
        }

        function dismissToast(toast) {
            if (!toast || toast.dataset.state === 'closing') {
                return;
            }

            toast.dataset.state = 'closing';
            toast.classList.add('is-leaving');
            window.setTimeout(() => {
                toast.remove();
            }, 220);
        }

        function notify(message, options = {}) {
            if (!toastStack || !message) {
                return;
            }

            const type = (options.type || 'info').toLowerCase();
            const duration = Number.isFinite(options.duration) ? options.duration : 4200;
            const toast = buildToastElement(message, type);

            const closeButton = toast.querySelector('.app-toast__close');
            if (closeButton) {
                closeButton.addEventListener('click', () => dismissToast(toast));
            }

            toastStack.appendChild(toast);
            window.requestAnimationFrame(() => {
                toast.classList.add('is-visible');
            });

            if (duration > 0) {
                window.setTimeout(() => dismissToast(toast), duration);
            }
        }

        function ensureConfirmModal() {
            if (!confirmModalElement || typeof bootstrap === 'undefined') {
                return null;
            }

            if (!confirmModal) {
                confirmModal = new bootstrap.Modal(confirmModalElement, {
                    backdrop: 'static',
                    keyboard: true
                });

                confirmModalElement.addEventListener('hidden.bs.modal', () => {
                    if (confirmResolver) {
                        const resolve = confirmResolver;
                        confirmResolver = null;
                        resolve(confirmAccepted);
                    }

                    confirmAccepted = false;
                    confirmModalElement.classList.remove('is-danger', 'is-warning', 'is-info');
                    confirmModalElement.classList.add('is-primary');
                });

                if (confirmAcceptButton) {
                    confirmAcceptButton.addEventListener('click', () => {
                        confirmAccepted = true;
                        confirmModal.hide();
                    });
                }

                if (confirmCancelButton) {
                    confirmCancelButton.addEventListener('click', () => {
                        confirmAccepted = false;
                    });
                }
            }

            return confirmModal;
        }

        function mapConfirmVariant(variant) {
            const value = (variant || 'primary').toLowerCase();
            if (value === 'danger') {
                return {
                    modalClass: 'is-danger',
                    buttonClass: 'app-btn-danger',
                    iconClass: 'bi bi-exclamation-octagon-fill'
                };
            }

            if (value === 'warning') {
                return {
                    modalClass: 'is-warning',
                    buttonClass: 'app-btn-warning',
                    iconClass: 'bi bi-exclamation-triangle-fill'
                };
            }

            if (value === 'info') {
                return {
                    modalClass: 'is-info',
                    buttonClass: 'app-btn-primary',
                    iconClass: 'bi bi-info-circle-fill'
                };
            }

            return {
                modalClass: 'is-primary',
                buttonClass: 'app-btn-primary',
                iconClass: 'bi bi-shield-check'
            };
        }

        function applyConfirmStyle(variantConfig) {
            if (!confirmModalElement || !confirmAcceptButton || !confirmIconElement) {
                return;
            }

            confirmModalElement.classList.remove('is-primary', 'is-danger', 'is-warning', 'is-info');
            confirmModalElement.classList.add(variantConfig.modalClass);

            confirmAcceptButton.classList.remove('app-btn-primary', 'app-btn-danger', 'app-btn-warning');
            confirmAcceptButton.classList.add(variantConfig.buttonClass);

            confirmIconElement.innerHTML = `<i class="${variantConfig.iconClass}"></i>`;
        }

        function confirm(options = {}) {
            const confirmInstance = ensureConfirmModal();

            const title = options.title || 'Confirmar acción';
            const message = options.message || '¿Desea continuar con esta acción?';
            const confirmText = options.confirmText || 'Confirmar';
            const cancelText = options.cancelText || 'Cancelar';
            const variantConfig = mapConfirmVariant(options.variant);

            if (!confirmInstance || !confirmTitleElement || !confirmTitleTextElement || !confirmMessageElement || !confirmAcceptButton || !confirmCancelButton) {
                return Promise.resolve(window.confirm(`${title}\n\n${message}`));
            }

            confirmTitleTextElement.textContent = title;
            confirmMessageElement.innerHTML = escapeHtml(message);
            confirmAcceptButton.textContent = confirmText;
            confirmCancelButton.textContent = cancelText;
            applyConfirmStyle(variantConfig);
            confirmAccepted = false;

            return new Promise((resolve) => {
                confirmResolver = resolve;
                confirmInstance.show();
            });
        }

        function normalizeFlashMessage(value) {
            if (typeof value !== 'string') {
                return '';
            }

            return value.trim();
        }

        function dispatchFlashMessages() {
            if (!flashSeed) {
                return;
            }

            const queue = [
                ['success', normalizeFlashMessage(flashSeed.dataset.success)],
                ['error', normalizeFlashMessage(flashSeed.dataset.error)],
                ['info', normalizeFlashMessage(flashSeed.dataset.info)],
                ['warning', normalizeFlashMessage(flashSeed.dataset.warning)]
            ];

            queue.forEach(([type, message], index) => {
                if (!message) {
                    return;
                }

                window.setTimeout(() => notify(message, { type, duration: 5200 }), 120 * index);
            });

            flashSeed.remove();
        }

        async function handleConfirmSubmit(event) {
            const form = event.target;

            if (!(form instanceof HTMLFormElement)) {
                return;
            }

            const message = form.dataset.appConfirm;

            if (!message) {
                return;
            }

            if (form.dataset.appConfirmBypass === '1') {
                delete form.dataset.appConfirmBypass;
                return;
            }

            event.preventDefault();

            const accepted = await confirm({
                title: form.dataset.appConfirmTitle || 'Confirmar acción',
                message,
                confirmText: form.dataset.appConfirmOk || 'Confirmar',
                cancelText: form.dataset.appConfirmCancel || 'Cancelar',
                variant: form.dataset.appConfirmVariant || 'danger'
            });

            if (!accepted) {
                return;
            }

            form.dataset.appConfirmBypass = '1';

            if (typeof form.requestSubmit === 'function') {
                form.requestSubmit();
            } else {
                form.submit();
            }
        }

        async function handleConfirmLinkClick(event) {
            if (!(event.target instanceof Element)) {
                return;
            }

            const link = event.target.closest('a[data-app-confirm]');
            if (!link) {
                return;
            }

            event.preventDefault();

            const accepted = await confirm({
                title: link.dataset.appConfirmTitle || 'Confirmar navegación',
                message: link.dataset.appConfirm,
                confirmText: link.dataset.appConfirmOk || 'Continuar',
                cancelText: link.dataset.appConfirmCancel || 'Cancelar',
                variant: link.dataset.appConfirmVariant || 'warning'
            });

            if (accepted) {
                window.location.href = link.href;
            }
        }

        document.addEventListener('submit', handleConfirmSubmit);
        document.addEventListener('click', handleConfirmLinkClick);

        dispatchFlashMessages();

        return {
            notify,
            confirm,
            success: (message, options = {}) => notify(message, { ...options, type: 'success' }),
            error: (message, options = {}) => notify(message, { ...options, type: 'error' }),
            warning: (message, options = {}) => notify(message, { ...options, type: 'warning' }),
            info: (message, options = {}) => notify(message, { ...options, type: 'info' })
        };
    })();

    window.AppUi = AppUi;

    function markRequiredFields() {
        const requiredSelector = [
            'input[data-val-required]',
            'select[data-val-required]',
            'textarea[data-val-required]',
            'input[required]',
            'select[required]',
            'textarea[required]',
            '[aria-required="true"]'
        ].join(',');

        document.querySelectorAll(requiredSelector).forEach(field => {
            if (field.dataset.requiredProcessed === '1') {
                return;
            }

            const tagName = field.tagName.toLowerCase();
            const type = (field.getAttribute('type') || '').toLowerCase();

            if (tagName === 'input' && type === 'hidden') {
                return;
            }

            field.dataset.requiredProcessed = '1';

            const fieldId = field.id;
            if (!fieldId) {
                return;
            }

            const safeFieldId = fieldId.replace(/"/g, '\\"');
            const label = document.querySelector(`label[for="${safeFieldId}"]`);
            if (!label) {
                return;
            }

            label.classList.add('required-label');

            if (!label.querySelector('.text-danger')) {
                label.classList.add('required-badge-label');
            }
        });

        document.querySelectorAll('label').forEach(label => {
            if (label.querySelector('.text-danger')) {
                label.classList.add('required-label');
            }
        });
    }

    markRequiredFields();

    const observer = new MutationObserver(() => {
        markRequiredFields();
    });

    observer.observe(document.body, {
        childList: true,
        subtree: true
    });

    function updateToggleIcon(theme) {
        if (!themeToggle) {
            return;
        }

        const icon = themeToggle.querySelector('i');
        if (!icon) {
            return;
        }

        if (theme === 'dark') {
            icon.classList.remove('bi-moon');
            icon.classList.add('bi-sun');
        } else {
            icon.classList.remove('bi-sun');
            icon.classList.add('bi-moon');
        }
    }
});
