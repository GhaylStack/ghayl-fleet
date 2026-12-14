(() => {
  'use strict';
  const $ = s => document.querySelector(s);
  const lang = document.documentElement.lang;
  const labels = JSON.parse($('#docs-labels').textContent);
  const root = document.documentElement.dataset.base;
  const peer = $('.language-switch');
  if (location.pathname === root + 'docs/' && new URLSearchParams(location.search).get('lang') === 'en') {
    location.replace(peer.href + location.search + location.hash);
    return;
  }
  function syncLanguageLink() {
    peer.hash = location.hash;
    peer.search = location.search;
  }
  syncLanguageLink();
  addEventListener('hashchange', syncLanguageLink);

  // The website and handbook share a preference with the rest of GhaylStack.
  // Keep a previously chosen product preference until the first shared change.
  const themeButton = document.querySelector('[data-theme-toggle]');
  const systemTheme = window.matchMedia('(prefers-color-scheme: dark)');
  const legacyThemeKey = 'ghayl-fleet-site-theme';
  function savedTheme() {
    try {
      for (const key of ['theme', legacyThemeKey]) {
        const value = localStorage.getItem(key);
        if (value === 'dark' || value === 'light') return value;
      }
    } catch { /* Storage is optional, including on local file previews. */ }
    return null;
  }
  let selectedTheme = savedTheme();
  function syncTheme() {
    const root = document.documentElement;
    const dark = selectedTheme ? selectedTheme === 'dark' : systemTheme.matches;
    const name = dark ? 'dark' : 'light';
    const ar = root.lang === 'ar';
    root.dataset.theme = name;
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', dark ? '#071827' : '#f5f9fb');
    if (themeButton) {
      const action = dark
        ? (ar ? 'التبديل إلى السمة الفاتحة' : 'Switch to light theme')
        : (ar ? 'التبديل إلى السمة الداكنة' : 'Switch to dark theme');
      themeButton.setAttribute('aria-label', action);
      themeButton.title = action;
      themeButton.hidden = false;
    }
    // Keep open dialogs and non-script image links in sync with the chosen view.
    for (const image of document.querySelectorAll('img[src*="assets/tour/"]')) {
      const path = image.getAttribute('src');
      const next = path.replace(/-(dark|light)\.png$/, '-' + name + '.png');
      if (path !== next) image.setAttribute('src', next);
      const link = image.closest('a');
      if (link?.getAttribute('href')?.endsWith('.png')) link.setAttribute('href', next);
    }
  }
  themeButton?.addEventListener('click', () => {
    selectedTheme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
    try { localStorage.setItem('theme', selectedTheme); } catch { /* Remains usable in memory. */ }
    syncTheme();
  });
  systemTheme.addEventListener?.('change', () => { if (!selectedTheme) syncTheme(); });
  window.addEventListener?.('storage', event => {
    if (event.key === 'theme' || event.key === legacyThemeKey || event.key === null) {
      selectedTheme = savedTheme();
      syncTheme();
    }
  });
  window.addEventListener?.('pageshow', event => {
    if (event.persisted) { selectedTheme = savedTheme() || selectedTheme; syncTheme(); }
  });
  syncTheme();

  const menu = $('#docs-menu-toggle'), sidebar = $('#docs-sidebar'), scrim = $('.sidebar-scrim');
  function closeMenu(restore = false) {
    sidebar.classList.remove('is-open');
    document.body.classList.remove('menu-open');
    menu.setAttribute('aria-expanded', 'false');
    scrim.hidden = true;
    if (restore) menu.focus();
  }
  menu.addEventListener('click', () => {
    if (menu.getAttribute('aria-expanded') === 'true') return closeMenu();
    sidebar.classList.add('is-open');
    document.body.classList.add('menu-open');
    menu.setAttribute('aria-expanded', 'true');
    scrim.hidden = false;
    (sidebar.querySelector('[aria-current=page]') || sidebar.querySelector('a')).focus();
  });
  scrim.addEventListener('click', () => closeMenu(true));
  sidebar.addEventListener('click', e => { if (e.target.closest('a')) closeMenu(); });
  addEventListener('resize', () => { if (innerWidth > 760) closeMenu(); });
  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && sidebar.classList.contains('is-open')) closeMenu(true);
    if (e.key === 'Tab' && sidebar.classList.contains('is-open')) {
      const focusables = Array.from(sidebar.querySelectorAll('a,summary')).filter(el => el.getClientRects().length && (el.tagName === 'SUMMARY' || !el.closest('details:not([open])')));
      const first = focusables[0], last = focusables.at(-1);
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    }
  });

  document.querySelectorAll('[data-code-copy]').forEach(button => button.addEventListener('click', async () => {
    const code = button.closest('.code-block').querySelector('pre');
    const text = button.querySelector('span');
    try { await navigator.clipboard.writeText(code.textContent); text.textContent = labels.copied; }
    catch {
      const selection = getSelection(), range = document.createRange();
      range.selectNodeContents(code); selection.removeAllRanges(); selection.addRange(range);
      text.textContent = labels.failed;
    }
    setTimeout(() => { text.textContent = labels.copy; }, 2200);
  }));

  const shortCutHint = $('.header-search kbd');
  if (shortCutHint && !/Mac|iPhone|iPad/.test(navigator.platform)) shortCutHint.textContent = 'Ctrl K';

  const dialog = $('#doc-search'), input = $('#search-input'), results = $('#search-results'), status = $('#search-status');
  let catalog = null, pendingCatalog = null, opener = null, debounce;
  function normalize(s) {
    return s.toLowerCase().normalize('NFKD').replace(/[\u0300-\u036f\u064b-\u065f\u0670ـ]/g, '').replace(/[أإآٱ]/g, 'ا').replace(/ى/g, 'ي').replace(/ة/g, 'ه');
  }
  async function getCatalog() {
    if (catalog) return catalog;
    if (!pendingCatalog) pendingCatalog = fetch(root + 'docs/search-' + lang + '.json').then(r => {
      if (!r.ok) throw new Error('search index unavailable');
      return r.json();
    }).then(items => {
      catalog = items.map(item => ({ ...item, nt: normalize(item.title), nd: normalize(item.description), ns: normalize(item.title + ' ' + item.description + ' ' + item.aliases + ' ' + item.text) }));
      return catalog;
    }).catch(error => { pendingCatalog = null; throw error; });
    return pendingCatalog;
  }
  function showResults() {
    if (!catalog) return;
    const query = normalize(input.value.trim());
    const words = query.split(/\s+/).filter(Boolean);
    const ranked = catalog.map(item => ({ item, score: words.every(w => item.ns.includes(w)) ? words.reduce((score,w) => score + (item.nt.includes(w) ? 12 : item.nd.includes(w) ? 5 : 1), 0) : -1 }))
      .filter(row => row.score >= 0).sort((a,b) => b.score - a.score);
    results.replaceChildren();
    status.textContent = ranked.length ? ranked.length + ' ' + labels.results : labels.none;
    ranked.forEach(({ item }) => {
      const a = document.createElement('a'), group = document.createElement('small'), title = document.createElement('strong'), description = document.createElement('p');
      a.className = 'search-result'; a.href = item.url;
      group.textContent = item.section; title.textContent = item.title;
      let snippet = item.description;
      if (words.length && !words.some(w => item.nd.includes(w))) {
        const text = normalize(item.text), location = text.indexOf(words[0]);
        if (location >= 0) snippet = (location > 65 ? '… ' : '') + item.text.slice(Math.max(0, location - 65), location + 170) + '…';
      }
      description.textContent = snippet;
      a.append(group, title, description); results.append(a);
    });
  }
  async function openSearch(seed = '') {
    opener = document.activeElement;
    if (sidebar.classList.contains('is-open')) opener = menu;
    closeMenu();
    results.replaceChildren();
    input.value = seed;
    if (!dialog.open) dialog.showModal();
    input.focus();
    status.textContent = labels.loading;
    try { await getCatalog(); showResults(); } catch { status.textContent = labels.unavailable; }
  }
  document.querySelectorAll('.search-trigger').forEach(button => button.addEventListener('click', () => openSearch()));
  $('.close-search').addEventListener('click', () => dialog.close());
  dialog.addEventListener('close', () => {
    const url = new URL(location.href);
    if (url.searchParams.has('q') || url.searchParams.has('search')) {
      url.searchParams.delete('q');
      url.searchParams.delete('search');
      history.replaceState(null, '', url);
      syncLanguageLink();
    }
    if (opener?.isConnected) opener.focus();
  });
  dialog.addEventListener('click', e => { if (e.target === dialog) { const b = dialog.getBoundingClientRect(); if (e.clientX < b.left || e.clientX > b.right || e.clientY < b.top || e.clientY > b.bottom) dialog.close(); } });
  input.addEventListener('input', () => { clearTimeout(debounce); debounce = setTimeout(showResults, 80); });
  document.addEventListener('keydown', e => {
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); if (dialog.open) dialog.close(); else openSearch(); }
    if (!dialog.open) return;
    if (e.key === 'Escape') {
      e.preventDefault();
      dialog.close();
      return;
    }
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      const links = Array.from(results.querySelectorAll('a')), at = links.indexOf(document.activeElement);
      if (!links.length) return;
      e.preventDefault();
      const next = e.key === 'ArrowDown' ? at + 1 : at - 1;
      if (next < 0 || next >= links.length) input.focus(); else links[next].focus();
    }
    if (e.key === 'Enter' && document.activeElement === input) { e.preventDefault(); results.querySelector('a')?.click(); }
  });

  const headings = Array.from(document.querySelectorAll('.prose h2[id],.prose h3[id]'));
  if (headings.length && $('.toc')) {
    let pending = false;
    function updateToc() {
      pending = false;
      const current = headings.filter(h => h.getBoundingClientRect().top < 150).at(-1) || headings[0];
      document.querySelectorAll('.toc a').forEach(a => {
        if (decodeURIComponent(a.hash.slice(1)) === current.id) a.setAttribute('aria-current','location');
        else a.removeAttribute('aria-current');
      });
    }
    addEventListener('scroll', () => { if (!pending) { pending = true; requestAnimationFrame(updateToc); } }, { passive: true });
    updateToc();
  }
  const params = new URLSearchParams(location.search);
  if (params.has('q') || params.has('search')) openSearch(params.get('q') || '');
})();
