// Menü ve genel bakış sayfasındaki küçük etkileşimler.
(() => {
    const toggle = document.getElementById('portal-menu-toggle');
    const menu = document.getElementById('portal-menu');
    if (toggle && menu) {
        const mobile = matchMedia('(max-width: 800px)');
        const setOpen = (open) => {
            menu.hidden = mobile.matches && !open;
            toggle.setAttribute('aria-expanded', String(!menu.hidden));
        };
        const reset = () => setOpen(false);
        reset();
        toggle.hidden = false;
        mobile.addEventListener('change', reset);
        toggle.addEventListener('click', () => setOpen(menu.hidden));
        document.addEventListener('keydown', (event) => {
            if (event.key === 'Escape' && mobile.matches && !menu.hidden) {
                reset();
                toggle.focus();
            }
        });
        addEventListener('pageshow', (event) => { if (event.persisted) reset(); });
    }

    const form = document.getElementById('login-form');
    if (form) {
        const password = document.getElementById('Password');
        const reveal = document.getElementById('password-visibility');
        const caps = document.getElementById('caps-lock');
        const submit = document.getElementById('login-submit');
        const submitHtml = submit.innerHTML;
        reveal.hidden = false;
        reveal.addEventListener('click', () => {
            const show = password.type === 'password';
            password.type = show ? 'text' : 'password';
            reveal.setAttribute('aria-label', show ? 'Şifreyi gizle' : 'Şifreyi göster');
            const icon = reveal.querySelector('img');
            icon.src = show ? icon.dataset.closed : icon.dataset.open;
        });
        const checkCaps = (event) => { caps.hidden = !event.getModifierState('CapsLock'); };
        password.addEventListener('keydown', checkCaps);
        password.addEventListener('keyup', checkCaps);
        password.addEventListener('blur', () => { caps.hidden = true; });
        form.addEventListener('submit', (event) => {
            if (event.defaultPrevented) return;
            const validation = window.jQuery ? window.jQuery(form) : null;
            if (validation?.data('validator') && !validation.valid()) {
                event.preventDefault();
                return;
            }
            if (submit.disabled) { event.preventDefault(); return; }
            submit.disabled = true;
            submit.textContent = 'Giriş yapılıyor…';
            form.setAttribute('aria-busy', 'true');
        });
        addEventListener('pageshow', () => {
            submit.disabled = false;
            submit.innerHTML = submitHtml;
            form.removeAttribute('aria-busy');
        });
    }

    const pet = document.getElementById('dashboard-pet');
    if (pet) {
        const sections = ['dashboard-next', 'dashboard-appointments', 'dashboard-vaccines'].map(id => document.getElementById(id));
        const refresh = () => sections.forEach((section, i) => {
            let count = 0;
            section.querySelectorAll('[data-dashboard-record]').forEach((row) => {
                const match = !pet.value || row.dataset.pet === pet.value;
                row.hidden = !match || (i === 0 && count > 0);
                if (match) count++;
            });
            section.querySelector('[data-dashboard-empty]').hidden = count !== 0;
            const output = section.querySelector('[data-dashboard-count]');
            if (output) output.textContent = count;
            if (i === 0) {
                const cta = section.querySelector('[data-dashboard-empty] a[href*="AppointmentForm"]');
                if (cta) {
                    const url = new URL(cta.href);
                    if (pet.value) url.searchParams.set('petId', pet.value);
                    else url.searchParams.delete('petId');
                    cta.href = url.pathname + url.search;
                }
            }
        });
        refresh();
        pet.addEventListener('change', refresh);
        addEventListener('pageshow', refresh);
    }
})();
