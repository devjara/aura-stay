/* Búsqueda local de la carta estática; sin sesión ni circuito de servidor. */
(() => {
    function initializeMenu() {
        const root = document.querySelector('.public-menu-page--restaurant');
        if (!root || root.dataset.menuEnhanced) return;
        root.dataset.menuEnhanced = 'true';
        const tools = root.querySelector('[data-menu-tools]');
        if (!tools) return;
        const search = root.querySelector('#public-menu-search');
        const diet = root.querySelector('#public-menu-diet');
        const result = root.querySelector('[data-menu-result]');
        const empty = root.querySelector('[data-menu-no-results]');
        const reset = tools.querySelector('[data-menu-reset]');
        const sections = [...root.querySelectorAll('[data-menu-section]')];
        const links = [...root.querySelectorAll('[data-menu-category]')];
        const normalize = value => value.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('es').trim();
        const items = [...root.querySelectorAll('[data-menu-dish]')].map(element => ({
            element,
            text: normalize(element.dataset.menuSearch || ''),
            tags: (element.dataset.menuTags || '').split(',')
        }));

        function markCurrent(category) {
            links.forEach(link => {
                if (!link.hidden && link.dataset.menuCategory === category) link.setAttribute('aria-current', 'location');
                else link.removeAttribute('aria-current');
            });
        }

        function filterMenu() {
            const term = normalize(search.value);
            let count = 0;
            items.forEach(item => {
                const visible = item.text.includes(term) && (!diet.value || item.tags.includes(diet.value));
                item.element.hidden = !visible;
                if (visible) count++;
            });
            root.querySelectorAll('[data-menu-subgroup]').forEach(group => {
                group.hidden = ![...group.querySelectorAll('[data-menu-dish]')].some(item => !item.hidden);
            });
            sections.forEach(section => {
                const visible = [...section.querySelectorAll('[data-menu-dish]')].filter(item => !item.hidden).length;
                section.hidden = visible === 0;
                section.querySelector('[data-menu-category-count]').textContent = `${visible} ${visible === 1 ? 'platillo' : 'platillos'}`;
                const link = links.find(candidate => candidate.dataset.menuCategory === section.dataset.menuSection);
                if (link) link.hidden = visible === 0;
            });
            result.textContent = `${count} ${count === 1 ? 'platillo disponible' : 'platillos disponibles'}`;
            empty.hidden = count !== 0;
            reset.hidden = !term && !diet.value;
            markCurrent(links.find(link => !link.hidden)?.dataset.menuCategory);
        }

        search.addEventListener('input', filterMenu);
        diet.addEventListener('change', filterMenu);
        root.querySelectorAll('[data-menu-reset]').forEach(button => button.addEventListener('click', () => {
            search.value = '';
            diet.value = '';
            filterMenu();
            search.focus({ preventScroll: true });
        }));
        links.forEach(link => link.addEventListener('click', () => markCurrent(link.dataset.menuCategory)));
        if ('IntersectionObserver' in window) {
            const observer = new IntersectionObserver(entries => {
                const visible = entries.filter(entry => entry.isIntersecting && !entry.target.hidden)
                    .sort((first, second) => first.boundingClientRect.top - second.boundingClientRect.top);
                if (visible.length) markCurrent(visible[0].target.dataset.menuSection);
            }, { rootMargin: '-75px 0px -55% 0px', threshold: 0 });
            sections.forEach(section => observer.observe(section));
        }
        tools.hidden = false;
        filterMenu();
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initializeMenu, { once: true });
    else initializeMenu();
})();
