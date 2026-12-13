// Hayvan formunda seçilen türe göre ırk listesi.
(() => {
    const species = document.querySelector('select#Species');
    const breed = document.querySelector('select#Breed');
    if (!species || !breed) return;
    const groups = new Map([...breed.querySelectorAll('optgroup')].map(group => [group.label,
        [...group.querySelectorAll('option')].map(option => [option.text, option.value])]));
    if (!groups.size) return;

    const status = document.createElement('p');
    status.id = 'pet-breed-status';
    status.className = 'form-text';
    status.setAttribute('role', 'status');
    breed.insertAdjacentElement('afterend', status);
    const descriptions = breed.getAttribute('aria-describedby');
    breed.setAttribute('aria-describedby', [descriptions, status.id].filter(Boolean).join(' '));

    function update(selected, announce) {
        const choices = groups.get(species.value) ?? [];
        breed.replaceChildren(new Option(choices.length ? 'Irk seçiniz' : 'Önce tür seçiniz', ''));
        for (const [text, value] of choices) breed.add(new Option(text, value));
        breed.value = choices.some(([, value]) => value === selected) ? selected : '';
        breed.disabled = choices.length === 0;
        status.textContent = choices.length === 0 ? 'Irk seçmek için önce bir tür seçin.'
            : announce ? `${species.options[species.selectedIndex].text} için ${choices.length} ırk seçeneği var.` : '';
    }
    update(breed.value, false);
    species.addEventListener('change', () => {
        update('', true);
        if (!breed.disabled) breed.dispatchEvent(new Event('change', { bubbles: true }));
    });
    window.addEventListener('pageshow', event => { if (event.persisted) update(breed.value, false); });
})();
