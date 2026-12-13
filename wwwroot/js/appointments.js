// Randevu formu: boş saatleri getirir ve seçilen saati forma yazar.
(() => {
    function setupPicker(form) {
        const service = form.querySelector('#ServiceId');
        const vet = form.querySelector('#VeterinarianId');
        const pet = form.querySelector('#PetId');
        const chosenStart = form.querySelector('#StartsAt');
        const date = form.querySelector('#appointment-date');
        const slots = form.querySelector('#slots');
        const message = form.querySelector('#slot-message');
        const reload = form.querySelector('#load-slots');
        const services = new Map(JSON.parse(form.dataset.serviceInfo).map(s => [String(s.id), s]));
        const vetServices = new Map(JSON.parse(form.dataset.vetInfo).map(v => [String(v.id), v.services.map(String)]));
        const status = document.querySelector('.appointment-service-summary');
        let activeRequest;

        form.querySelector('[data-manual-time]').hidden = true;
        form.querySelector('[data-slot-date-field]').hidden = false;
        form.querySelector('[data-slot-picker]').hidden = false;

        function updateService() {
            const info = services.get(service.value);
            status.querySelector('[data-service-summary]').hidden = !info;
            status.querySelector('[data-service-placeholder]').hidden = !!info;
            status.querySelector('[data-service-duration]').textContent = info?.duration ?? '';
            status.querySelector('[data-service-price]').textContent = info?.price ?? '';
            for (const option of vet.options) {
                const compatible = !service.value || !option.value || vetServices.get(option.value)?.includes(service.value);
                option.disabled = !compatible;
                option.hidden = !compatible;
            }
            if (vet.selectedOptions[0]?.disabled) vet.value = '';
        }

        async function loadSlots(preserveSelection = false) {
            activeRequest?.abort();
            activeRequest = undefined;
            const oldStart = preserveSelection ? chosenStart.value.slice(0, 16) : '';
            const oldVet = vet.value;
            chosenStart.value = '';
            slots.replaceChildren();
            slots.removeAttribute('aria-busy');
            if (!service.value || !date.value) {
                message.textContent = 'Hizmet ve tarih seçerek uygun saatleri görün.';
                return;
            }
            if (!date.checkValidity()) {
                message.textContent = 'Bugün ile bir yıl sonrası arasında bir tarih seçin.';
                return;
            }

            const pending = new AbortController();
            activeRequest = pending;
            const query = new URLSearchParams({ serviceId: service.value, date: date.value });
            if (vet.value) query.set('vetId', vet.value);
            if (pet.value) query.set('petId', pet.value);
            if (form.dataset.appointmentId) query.set('appointmentId', form.dataset.appointmentId);
            message.textContent = 'Uygun saatler kontrol ediliyor…';
            slots.setAttribute('aria-busy', 'true');
            try {
                const response = await fetch(`${form.dataset.slotsUrl}?${query}`, {
                    headers: { Accept: 'application/json' }, cache: 'no-store', signal: pending.signal
                });
                if (response.redirected) throw new Error('Saatleri görmek için yeniden giriş yapın.');
                const body = await response.json();
                if (!response.ok) throw new Error(body.error || 'Saatler getirilemedi. Yeniden deneyin.');
                if (!Array.isArray(body)) throw new Error('Saatler getirilemedi. Yeniden deneyin.');
                if (pending !== activeRequest) return;
                message.textContent = body.length ? `${body.length} uygun seçenek bulundu.` : 'Bu seçim için uygun saat yok. Tarihi veya hekimi değiştirin.';
                const controls = document.createDocumentFragment();
                let restored;
                for (const slot of body) {
                    const button = document.createElement('button');
                    const value = slot.startsAt.slice(0, 16);
                    const doctor = String(slot.veterinarianId);
                    button.type = 'button';
                    button.className = 'slot';
                    button.textContent = `${value.slice(11)} · ${slot.veterinarianName}`;
                    button.setAttribute('aria-pressed', 'false');
                    function choose() {
                        chosenStart.value = value;
                        vet.value = doctor;
                        slots.querySelector('[aria-pressed="true"]')?.setAttribute('aria-pressed', 'false');
                        button.setAttribute('aria-pressed', 'true');
                        message.textContent = `Seçilen saat: ${button.textContent}`;
                    }
                    button.addEventListener('click', choose);
                    if (value === oldStart && doctor === oldVet) restored = choose;
                    controls.appendChild(button);
                }
                slots.appendChild(controls);
                if (restored) restored();
                else if (oldStart) message.textContent += ' Önceki saat artık uygun değil; yeniden seçim yapın.';
            } catch (error) {
                if (pending === activeRequest && error.name !== 'AbortError') {
                    message.textContent = error instanceof TypeError || error instanceof SyntaxError
                        ? 'Saatler getirilemedi. Bağlantınızı kontrol edip yeniden deneyin.' : error.message;
                }
            } finally {
                if (pending === activeRequest) slots.removeAttribute('aria-busy');
            }
        }

        service.addEventListener('change', () => { updateService(); loadSlots(); });
        for (const field of [date, vet, pet]) field.addEventListener('change', () => loadSlots());
        reload.addEventListener('click', () => loadSlots(true));
        form.addEventListener('submit', event => {
            if (chosenStart.value && vet.value) return;
            event.preventDefault();
            message.textContent = 'Randevuyu kaydetmek için uygun bir saat seçin.';
            message.focus();
        });
        updateService();
        loadSlots(true);
    }

    const form = document.querySelector('[data-appointment-form]');
    if (form) setupPicker(form);

    for (const cancellation of document.querySelectorAll('[data-appointment-cancel]')) {
        cancellation.addEventListener('submit', event => {
            if (!window.confirm(`${cancellation.dataset.appointmentCancel}\n\nBu randevu iptal edilsin mi? Kayıt geçmişte kalır ve saat yeniden açılır.`)) event.preventDefault();
        });
    }

    const decision = document.querySelector('[data-appointment-decision]');
    const notes = decision?.querySelector('#Notes');
    if (notes) {
        const syncNotes = () => { notes.required = decision.querySelector('#Status').value === 'Tamamlandi'; };
        decision.addEventListener('change', syncNotes);
        syncNotes();
    }
})();
