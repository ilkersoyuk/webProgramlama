// Hizmet / hekim listelerinde filtreleme ve silme onayı.
(() => {
    const fold = text => text.toLocaleLowerCase('tr').normalize('NFD')
        .replace(/\p{Mark}/gu, '').replaceAll('ı', 'i').trim();

    document.querySelectorAll('[data-catalog-filter]').forEach(root => {
        const tools = root.querySelector('[data-filter-controls]');
        if (!tools) return;
        const search = root.querySelector('[data-catalog-search]');
        const select = root.querySelector('[data-catalog-select]');
        const cards = [...root.querySelectorAll('[data-catalog-card]')];
        const count = root.querySelector('[data-catalog-count]');
        const empty = root.querySelector('[data-catalog-no-results]');
        function apply() {
            const query = fold(search?.value ?? '');
            const key = select?.value ?? '';
            let shown = 0;
            for (const card of cards) {
                const keys = card.dataset.filterValues?.split(' ') ?? [card.dataset.filterValue];
                const matches = fold(card.dataset.name ?? '').includes(query) && (!key || keys.includes(key));
                card.hidden = !matches;
                if (matches) shown++;
            }
            count.textContent = String(shown);
            empty.hidden = shown !== 0;
        }
        search?.addEventListener('input', apply);
        select?.addEventListener('change', apply);
        window.addEventListener('pageshow', apply);
        apply();
        tools.hidden = false;
    });

    const dialog = document.querySelector('[data-delete-dialog]');
    if (!dialog?.showModal) return;
    const form = dialog.querySelector('[data-delete-form]');
    const heading = dialog.querySelector('h2');
    let opener;
    document.querySelectorAll('[data-delete-url]').forEach(button => {
        button.hidden = false;
        button.addEventListener('click', () => {
            if (dialog.open) return;
            opener = button;
            heading.textContent = button.dataset.deleteTitle;
            form.action = button.dataset.deleteUrl;
            dialog.showModal();
        });
    });
    dialog.querySelector('[data-delete-cancel]').addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', () => {
        form.removeAttribute('action');
        opener?.focus();
    });
})();
