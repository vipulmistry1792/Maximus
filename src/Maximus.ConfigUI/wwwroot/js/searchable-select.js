/**
 * Searchable Select Component for CCS Configuration UI
 * Provides an interactive, ultra-fast searchable combobox for large tag lists (>1000 items).
 */
(function () {
    'use strict';

    function escapeHtml(str) {
        if (!str) return '';
        return String(str).replace(/[&<>'"]/g, function (tag) {
            return {
                '&': '&amp;',
                '<': '&lt;',
                '>': '&gt;',
                "'": '&#39;',
                '"': '&quot;'
            }[tag] || tag;
        });
    }

    function highlightMatches(text, terms) {
        let escaped = escapeHtml(text);
        if (!terms || terms.length === 0) return escaped;

        terms.forEach(term => {
            if (!term) return;
            const pattern = new RegExp('(' + term.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ')', 'gi');
            escaped = escaped.replace(pattern, '<mark class="search-highlight">$1</mark>');
        });
        return escaped;
    }

    function initSearchableSelect(selectEl) {
        if (!selectEl || selectEl.dataset.searchableInit === 'true') return;
        selectEl.dataset.searchableInit = 'true';

        // Extract options from native select
        const options = Array.from(selectEl.options).map(opt => ({
            value: opt.value,
            text: opt.text,
            selected: opt.selected
        }));

        const emptyOption = options.find(o => o.value === '');
        const defaultPlaceholder = selectEl.getAttribute('data-placeholder') ||
            (emptyOption ? emptyOption.text : '— select a tag —');

        // Hide native select
        selectEl.style.display = 'none';

        // Wrapper
        const wrapper = document.createElement('div');
        wrapper.className = 'searchable-select-wrapper';

        // Trigger button
        const trigger = document.createElement('div');
        trigger.className = 'searchable-select-trigger';
        trigger.tabIndex = 0;
        trigger.setAttribute('role', 'combobox');
        trigger.setAttribute('aria-expanded', 'false');

        const labelSpan = document.createElement('span');
        labelSpan.className = 'searchable-select-label';

        const actions = document.createElement('div');
        actions.className = 'searchable-select-actions';

        const clearBtn = document.createElement('button');
        clearBtn.type = 'button';
        clearBtn.className = 'searchable-select-clear';
        clearBtn.title = 'Clear selection';
        clearBtn.innerHTML = '&times;';
        clearBtn.style.display = 'none';

        const arrowSpan = document.createElement('span');
        arrowSpan.className = 'searchable-select-arrow';
        arrowSpan.innerHTML = '&#9662;'; // ▼

        actions.appendChild(clearBtn);
        actions.appendChild(arrowSpan);
        trigger.appendChild(labelSpan);
        trigger.appendChild(actions);
        wrapper.appendChild(trigger);

        // Dropdown Panel
        const dropdown = document.createElement('div');
        dropdown.className = 'searchable-select-dropdown';

        // Header & Searchbox
        const header = document.createElement('div');
        header.className = 'searchable-select-header';

        const searchBox = document.createElement('div');
        searchBox.className = 'searchable-select-searchbox';

        const searchIcon = document.createElement('span');
        searchIcon.className = 'search-icon';
        searchIcon.innerHTML = '&#128269;'; // 

        const searchInput = document.createElement('input');
        searchInput.type = 'text';
        searchInput.className = 'searchable-select-input';
        const tagCount = options.filter(o => o.value !== '').length;
        searchInput.placeholder = `Search ${tagCount} tags (e.g. Rolls, Motor, Temp)...`;
        searchInput.autocomplete = 'off';
        searchInput.spellcheck = false;

        searchBox.appendChild(searchIcon);
        searchBox.appendChild(searchInput);
        header.appendChild(searchBox);

        const statsDiv = document.createElement('div');
        statsDiv.className = 'searchable-select-stats';
        header.appendChild(statsDiv);
        dropdown.appendChild(header);

        // List
        const listContainer = document.createElement('div');
        listContainer.className = 'searchable-select-list';
        dropdown.appendChild(listContainer);

        wrapper.appendChild(dropdown);
        selectEl.parentNode.insertBefore(wrapper, selectEl.nextSibling);

        let activeIndex = -1;
        let filteredOptions = [];

        function updateTriggerDisplay() {
            const currentVal = selectEl.value;
            const currentOpt = options.find(o => o.value === currentVal);
            if (currentVal && currentOpt && currentOpt.value !== '') {
                labelSpan.textContent = currentOpt.text;
                labelSpan.classList.remove('is-placeholder');
                clearBtn.style.display = 'inline-flex';
            } else {
                labelSpan.textContent = defaultPlaceholder;
                labelSpan.classList.add('is-placeholder');
                clearBtn.style.display = 'none';
            }
        }

        function renderList(query) {
            const q = (query || '').trim().toLowerCase();
            const terms = q.split(/\s+/).filter(Boolean);

            filteredOptions = options.filter(opt => {
                if (opt.value === '') return terms.length === 0; // show empty option only when query is blank
                if (terms.length === 0) return true;
                const textLower = opt.text.toLowerCase();
                return terms.every(term => textLower.includes(term));
            });

            const total = options.filter(o => o.value !== '').length;
            if (terms.length > 0) {
                statsDiv.innerHTML = `<span>Matches: <strong>${filteredOptions.length}</strong> of ${total} tags</span>`;
            } else {
                statsDiv.innerHTML = `<span><strong>${total}</strong> tags available · Type to search</span>`;
            }

            listContainer.innerHTML = '';

            if (filteredOptions.length === 0) {
                const emptyMsg = document.createElement('div');
                emptyMsg.className = 'searchable-select-empty';
                emptyMsg.innerHTML = `No tags found matching "<strong>${escapeHtml(query)}</strong>"`;
                listContainer.appendChild(emptyMsg);
                activeIndex = -1;
                return;
            }

            // Cap initial display to 200 items for instant response
            const maxDisplay = 200;
            const displayList = filteredOptions.slice(0, maxDisplay);

            displayList.forEach((opt, idx) => {
                const item = document.createElement('div');
                item.className = 'searchable-select-item';
                if (opt.value === '') {
                    item.classList.add('is-empty-option');
                }
                if (opt.value === selectEl.value) {
                    item.classList.add('is-selected');
                }
                if (idx === activeIndex) {
                    item.classList.add('is-active');
                }

                if (terms.length > 0 && opt.value !== '') {
                    item.innerHTML = highlightMatches(opt.text, terms);
                } else {
                    item.textContent = opt.text;
                }

                if (opt.value === selectEl.value && opt.value !== '') {
                    const check = document.createElement('span');
                    check.className = 'searchable-select-check';
                    check.innerHTML = '&#10003;'; // ✓
                    item.appendChild(check);
                }

                item.addEventListener('click', (e) => {
                    e.stopPropagation();
                    selectValue(opt.value);
                });

                listContainer.appendChild(item);
            });

            if (filteredOptions.length > maxDisplay) {
                const moreMsg = document.createElement('div');
                moreMsg.className = 'searchable-select-more';
                moreMsg.textContent = `+ ${filteredOptions.length - maxDisplay} more tags. Refine search terms to filter down.`;
                listContainer.appendChild(moreMsg);
            }
        }

        function selectValue(val) {
            selectEl.value = val;
            selectEl.dispatchEvent(new Event('change', { bubbles: true }));
            selectEl.dispatchEvent(new Event('input', { bubbles: true }));
            updateTriggerDisplay();
            closeDropdown();
            trigger.focus();
        }

        function checkPosition() {
            const rect = wrapper.getBoundingClientRect();
            const spaceBelow = window.innerHeight - rect.bottom;
            if (spaceBelow < 300 && rect.top > 300) {
                dropdown.classList.add('opens-up');
            } else {
                dropdown.classList.remove('opens-up');
            }
        }

        function openDropdown() {
            // Close other searchable dropdowns
            document.querySelectorAll('.searchable-select-dropdown.is-open').forEach(d => {
                d.classList.remove('is-open');
                d.closest('.searchable-select-wrapper')?.classList.remove('is-active');
                d.closest('.searchable-select-wrapper')?.querySelector('.searchable-select-trigger')?.setAttribute('aria-expanded', 'false');
            });

            checkPosition();
            dropdown.classList.add('is-open');
            wrapper.classList.add('is-active');
            trigger.setAttribute('aria-expanded', 'true');
            searchInput.value = '';
            activeIndex = -1;
            renderList('');

            // Auto-focus search input
            setTimeout(() => {
                searchInput.focus();
                // If a value is selected, scroll it into view
                const selectedItem = listContainer.querySelector('.is-selected');
                if (selectedItem) {
                    selectedItem.scrollIntoView({ block: 'nearest' });
                }
            }, 30);
        }

        function closeDropdown() {
            dropdown.classList.remove('is-open');
            wrapper.classList.remove('is-active');
            trigger.setAttribute('aria-expanded', 'false');
        }

        // Toggle dropdown on trigger click
        trigger.addEventListener('click', () => {
            if (dropdown.classList.contains('is-open')) {
                closeDropdown();
            } else {
                openDropdown();
            }
        });

        // Clear selection button
        clearBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            selectValue('');
        });

        // Trigger keyboard navigation
        trigger.addEventListener('keydown', (e) => {
            if (e.key === 'Enter' || e.key === ' ' || e.key === 'ArrowDown') {
                e.preventDefault();
                openDropdown();
            }
        });

        // Search input events
        searchInput.addEventListener('input', () => {
            activeIndex = 0; // highlight top match on search
            renderList(searchInput.value);
            const visibleItems = listContainer.querySelectorAll('.searchable-select-item');
            if (visibleItems.length > 0) {
                visibleItems[0].classList.add('is-active');
            }
        });

        searchInput.addEventListener('keydown', (e) => {
            const visibleItems = listContainer.querySelectorAll('.searchable-select-item');
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                if (visibleItems.length === 0) return;
                activeIndex = (activeIndex + 1) % visibleItems.length;
                updateActiveItem(visibleItems);
            } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                if (visibleItems.length === 0) return;
                activeIndex = (activeIndex - 1 + visibleItems.length) % visibleItems.length;
                updateActiveItem(visibleItems);
            } else if (e.key === 'Enter') {
                e.preventDefault();
                if (activeIndex >= 0 && activeIndex < filteredOptions.length) {
                    selectValue(filteredOptions[activeIndex].value);
                } else if (filteredOptions.length > 0) {
                    selectValue(filteredOptions[0].value);
                }
            } else if (e.key === 'Escape') {
                e.preventDefault();
                closeDropdown();
                trigger.focus();
            } else if (e.key === 'Tab') {
                closeDropdown();
            }
        });

        function updateActiveItem(items) {
            items.forEach((item, idx) => {
                if (idx === activeIndex) {
                    item.classList.add('is-active');
                    item.scrollIntoView({ block: 'nearest' });
                } else {
                    item.classList.remove('is-active');
                }
            });
        }

        // Close on outside click
        document.addEventListener('click', (e) => {
            if (!wrapper.contains(e.target)) {
                closeDropdown();
            }
        });

        // Sync with external select changes
        selectEl.addEventListener('change', () => {
            updateTriggerDisplay();
        });

        // Initial display state
        updateTriggerDisplay();
    }

    // Global initializer function
    window.initSearchableSelects = function () {
        document.querySelectorAll('select.searchable-tag-select').forEach(initSearchableSelect);
    };

    // Auto-init on page load
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', window.initSearchableSelects);
    } else {
        window.initSearchableSelects();
    }
})();
