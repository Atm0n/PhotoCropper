/* global LOOK */
// The gallery page's script, shared by every style. GalleryBuilder puts it into each page, where the page's own
// LOOK object (defined just before it) supplies what differs between styles: wording, album covers, layout classes.
(() => {
    'use strict';
    const DATA = /*DATA*/null;
    const $ = id => document.getElementById(id);
    const el = (tag, cls, text) => {
        const e = document.createElement(tag);
        if (cls) e.className = cls;
        if (text !== undefined) e.textContent = text;
        return e;
    };
    const url = p => p.split('/').map(encodeURIComponent).join('/');
    const fileName = p => p.slice(p.lastIndexOf('/') + 1);
    const count = (n, one, many) => n + ' ' + (n === 1 ? one : many);
    const lb = $('lb'), lbImg = $('lbImg');

    // Preferences, kept by the browser (they may be unavailable for files opened from disk: then they just aren't kept).
    const store = {
        get(key, fallback) { try { return localStorage.getItem('gallery.' + key) || fallback; } catch { return fallback; } },
        set(key, value) { try { localStorage.setItem('gallery.' + key, value); } catch { /* not kept */ } }
    };

    // ---- The album tree, from the albums' folder paths. A folder with albums but no photos of its own is a group. ----
    const nodes = new Map();
    function nodeAt(path) {
        let n = nodes.get(path);
        if (n) return n;
        n = { path, name: path.slice(path.lastIndexOf('/') + 1), photos: [], children: [], parent: null };
        nodes.set(path, n);
        if (path !== '') {
            const cut = path.lastIndexOf('/');
            n.parent = nodeAt(cut < 0 ? '' : path.slice(0, cut));
            n.parent.children.push(n);
        }
        return n;
    }
    const root = nodeAt('');
    for (const al of DATA.albums) {
        const n = nodeAt(al.path);
        n.name = al.name;
        n.photos = al.photos;
    }
    // The root's own photos are an album beside the others, named after the gallery.
    const rootAlbum = root.photos.length
        ? { path: '', name: DATA.title, photos: root.photos, children: [], parent: null, isRoot: true }
        : null;
    const top = (rootAlbum ? [rootAlbum] : []).concat(root.children);
    (function totals(n) { n.total = n.photos.length + n.children.reduce((s, c) => s + totals(c), 0); return n.total; })(root);
    if (rootAlbum) rootAlbum.total = rootAlbum.photos.length;
    const cover = n => n.photos.length ? n.photos[0] : n.children.map(cover).find(Boolean);
    const albumCount = DATA.albums.length;
    const describe = n => LOOK.describe(n, count);
    const href = (n, p) => '#' + new URLSearchParams(p === undefined ? { a: n.path } : { a: n.path, p: String(p) }).toString();
    const nodeFor = path => path === '' ? rootAlbum : (nodes.get(path) || null);
    const picture = src => {
        const img = el('img');
        img.loading = 'lazy';
        img.decoding = 'async';
        img.alt = '';
        if (src) img.src = url(src);
        return img;
    };
    // What a style's LOOK functions may use.
    const helpers = { el, href, picture, cover, describe, count };

    const open = new Set();     // expanded tree rows, by path
    let view = 'start', shown = null, startScroll = 0;
    let current = { node: null, p: -1 };
    let cameFromGrid = false;

    // ---- Theme: the computer's setting unless one is chosen ----
    const themeSelects = [...document.querySelectorAll('select.theme')];
    for (const sel of themeSelects) {
        for (const [value, label] of LOOK.themes) sel.append(new Option(label, value));
        sel.addEventListener('change', () => setTheme(sel.value));
    }
    function setTheme(theme) {
        if (theme === 'light' || theme === 'dark') document.documentElement.dataset.theme = theme;
        else { theme = 'system'; delete document.documentElement.dataset.theme; }
        for (const sel of themeSelects) sel.value = theme;
        store.set('theme', theme);
    }
    setTheme(store.get('theme', 'system'));

    // ---- Tree rows: the list view, the lists under album covers, and the sidebar ----
    function treeRows(list, depth, opts) {
        const frag = document.createDocumentFragment();
        for (const n of list) {
            const row = el('div', 'row');
            row.style.setProperty('--d', depth);
            if (n === opts.current) row.classList.add('current');
            const kids = el('div', 'kids-rows');
            const hasKids = n.children.length > 0;
            const chev = el('button', 'chev' + (hasKids ? '' : ' none'), '›');
            chev.type = 'button';
            if (hasKids) {
                chev.setAttribute('aria-label', 'Show the albums in ' + n.name);
                const fill = () => { if (!kids.childElementCount) kids.append(treeRows(n.children, depth + 1, opts)); };
                const isOpen = open.has(n.path);
                chev.setAttribute('aria-expanded', String(isOpen));
                kids.hidden = !isOpen;
                if (isOpen) fill();
                chev.addEventListener('click', () => {
                    const now = !open.has(n.path);
                    if (now) open.add(n.path); else open.delete(n.path);
                    chev.setAttribute('aria-expanded', String(now));
                    if (now) fill();
                    kids.hidden = !now;
                });
            } else {
                chev.tabIndex = -1;
                chev.setAttribute('aria-hidden', 'true');
                kids.hidden = true;
            }
            const link = el('a');
            link.href = href(n);
            link.title = n.name;
            if (opts.thumbs) link.append(LOOK.thumb(picture(cover(n)), helpers));
            link.append(el('span', 'name', n.name), el('span', 'n', opts.thumbs ? describe(n) : String(n.total)));
            row.append(chev, link);
            frag.append(row, kids);
        }
        return frag;
    }

    // An album's cover (drawn by the style), with a button that lists the albums inside it when it has any.
    function albumCover(n, expandable) {
        const c = LOOK.cover(n, helpers);
        if (expandable && n.children.length) {
            const more = el('button', 'more');
            more.type = 'button';
            more.append(el('span', 'tri', '›'), document.createTextNode(LOOK.moreText(n, helpers)));
            const kids = el('div', 'kids');
            const isOpen = open.has(n.path);
            more.setAttribute('aria-expanded', String(isOpen));
            kids.hidden = !isOpen;
            if (isOpen) kids.append(treeRows(n.children, 0, {}));
            more.addEventListener('click', () => {
                const now = !open.has(n.path);
                if (now) open.add(n.path); else open.delete(n.path);
                more.setAttribute('aria-expanded', String(now));
                if (now && !kids.childElementCount) kids.append(treeRows(n.children, 0, {}));
                kids.hidden = !now;
            });
            c.append(more, kids);
        }
        return c;
    }

    function sizeClass(n) {
        if (n <= 2) return 'size-xl';
        if (n <= 4) return 'size-l';
        if (n <= 9) return 'size-m';
        return n <= 24 ? 'size-s' : 'size-xs';
    }

    // ---- Start: every top-level album, as covers or as a list ----
    let listMode = store.get('view', 'cards') === 'list' ? 'list' : 'cards';
    document.title = DATA.title;
    $('galleryTitle').textContent = DATA.title;
    $('galleryCount').textContent = count(albumCount, 'album', 'albums') + LOOK.countSeparator + count(root.total, 'photo', 'photos');
    $('empty').hidden = top.length > 0;

    function renderStart() {
        const list = $('albumList');
        list.replaceChildren();
        for (const b of document.querySelectorAll('.seg button')) b.setAttribute('aria-pressed', String(b.dataset.view === listMode));
        if (listMode === 'list') {
            list.className = 'list';
            list.append(treeRows(top, 0, { thumbs: true }));
        } else {
            list.className = LOOK.coversClass + ' ' + sizeClass(top.length);
            for (const n of top) list.append(albumCover(n, true));
        }
    }
    for (const b of document.querySelectorAll('.seg button')) {
        b.addEventListener('click', () => {
            listMode = b.dataset.view;
            store.set('view', listMode);
            renderStart();
        });
    }
    renderStart();

    function showStart() {
        closeViewer();
        closeDrawer();
        if (view !== 'start') {
            view = 'start';
            shown = null;
            $('albumView').hidden = true;
            $('startView').hidden = false;
            renderStart();
            window.scrollTo(0, startScroll);
        }
        document.title = DATA.title;
    }

    // ---- Inside an album ----
    const ancestors = n => { const out = []; for (let p = n.parent; p && p !== root; p = p.parent) out.unshift(p); return out; };

    function renderSidebar(n) {
        // The album's place in the tree is shown: its parents and its own albums open.
        for (const a of ancestors(n)) open.add(a.path);
        if (n.children.length) open.add(n.path);
        const tree = $('sideTree');
        tree.replaceChildren(treeRows(top, 0, { current: n }));
        const here = tree.querySelector('.row.current');
        if (here) here.scrollIntoView({ block: 'nearest' });
    }

    // The way back up: the gallery, then the albums this one is in (and, in styles without an album title, the album).
    function renderCrumbs(n) {
        const crumbs = $('crumbs');
        crumbs.replaceChildren();
        if (LOOK.crumbHere && n.isRoot) {
            crumbs.append(el('span', 'here', DATA.title));
            return;
        }
        const home = el('a', '', DATA.title);
        home.href = '#';
        crumbs.append(home);
        for (const a of ancestors(n)) {
            const link = el('a', '', a.name);
            link.href = href(a);
            crumbs.append(el('span', 'sep', '›'), link);
        }
        if (LOOK.crumbHere) crumbs.append(el('span', 'sep', '›'), el('span', 'here', n.name));
    }

    function renderAlbum(n) {
        renderCrumbs(n);
        const title = $('albumTitle');
        if (title) title.textContent = n.name;
        $('albumCount').textContent = describe(n);

        const subs = $('subCards');
        subs.replaceChildren();
        subs.className = LOOK.subsClass(n);
        for (const c of n.children) subs.append(albumCover(c, false));
        $('subAlbums').hidden = n.children.length === 0;

        const grid = $('photoGrid');
        grid.replaceChildren();
        n.photos.forEach((p, j) => {
            const link = el('a');
            link.href = href(n, j);
            link.title = fileName(p);
            const img = picture(p);
            img.alt = fileName(p);
            link.append(img);
            grid.append(link);
        });
        $('photoSection').hidden = n.photos.length === 0;
        const photosLabel = $('photosLabel');
        if (photosLabel) photosLabel.hidden = n.children.length === 0;
        renderSidebar(n);
    }

    function showAlbum(n) {
        if (view === 'start') startScroll = window.scrollY;
        const wasStart = view === 'start';
        view = 'album';
        closeDrawer();
        $('startView').hidden = true;
        $('albumView').hidden = false;
        if (shown !== n) {
            shown = n;
            renderAlbum(n);
            window.scrollTo(0, 0);
        } else if (wasStart) {
            window.scrollTo(0, 0);
        }
        document.title = n.name + ' – ' + DATA.title;
    }

    function leaveAlbum() {
        if (!shown) return;
        const up = shown.parent && shown.parent !== root ? href(shown.parent) : '#';
        if (up === '#') location.hash = ''; else location.hash = up;
    }

    // Sidebar: beside the album on wide screens (it can be hidden), a drawer on narrow ones.
    const narrow = window.matchMedia('(max-width: 899px)');
    if (store.get('sidebar', 'shown') === 'hidden') document.body.classList.add('side-collapsed');
    function closeDrawer() { document.body.classList.remove('drawer-open'); }
    $('menuBtn').addEventListener('click', () => {
        if (narrow.matches) document.body.classList.toggle('drawer-open');
        else { document.body.classList.remove('side-collapsed'); store.set('sidebar', 'shown'); }
    });
    $('sideClose').addEventListener('click', () => {
        if (narrow.matches) closeDrawer();
        else { document.body.classList.add('side-collapsed'); store.set('sidebar', 'hidden'); }
    });
    $('backdrop').addEventListener('click', closeDrawer);
    $('backBtn').addEventListener('click', leaveAlbum);
    $('photoGrid').addEventListener('click', e => { if (e.target.closest('a')) cameFromGrid = true; });

    // ---- Photo viewer ----
    function openPhoto(n, p) {
        current = { node: n, p };
        const photos = n.photos;
        const src = url(photos[p]);
        if (lbImg.getAttribute('src') !== src) lbImg.src = src;
        lbImg.alt = fileName(photos[p]);
        $('lbCount').textContent = (p + 1) + ' / ' + photos.length;
        $('lbName').textContent = fileName(photos[p]);
        const openLink = $('lbOpen');
        openLink.href = src;
        openLink.setAttribute('download', fileName(photos[p]));
        $('lbPrev').hidden = p === 0;
        $('lbNext').hidden = p === photos.length - 1;
        if (!lb.classList.contains('open')) {
            lb.classList.add('open');
            document.body.classList.add('noscroll');
            lb.focus();
        }
        for (const k of [p + 1, p - 1]) if (k >= 0 && k < photos.length) new Image().src = url(photos[k]);
    }

    function closeViewer() {
        if (!lb.classList.contains('open')) return;
        lb.classList.remove('open', 'hide-ui');
        document.body.classList.remove('noscroll');
        cameFromGrid = false;
    }

    function step(d) {
        const p = current.p + d;
        if (p >= 0 && p < current.node.photos.length) location.replace(href(current.node, p));
    }

    function leaveViewer() {
        if (cameFromGrid) history.back(); else location.replace(href(current.node));
    }

    // The URL hash holds the place (#a=album folder&p=photo), so Back, refresh and bookmarks work.
    function route() {
        const h = new URLSearchParams(location.hash.slice(1));
        const n = h.has('a') ? nodeFor(h.get('a')) : null;
        if (!n) { showStart(); return; }
        showAlbum(n);
        const p = h.has('p') ? Number.parseInt(h.get('p'), 10) : -1;
        if (p >= 0 && p < n.photos.length) openPhoto(n, p); else closeViewer();
    }

    const docEl = document.documentElement;
    const canFullscreen = !!(docEl.requestFullscreen || docEl.webkitRequestFullscreen);
    $('lbFull').hidden = !canFullscreen;
    function toggleFullscreen() {
        if (!canFullscreen) return;
        const result = (document.fullscreenElement || document.webkitFullscreenElement)
            ? (document.exitFullscreen || document.webkitExitFullscreen).call(document)
            : (docEl.requestFullscreen || docEl.webkitRequestFullscreen).call(docEl);
        if (result && result.catch) result.catch(() => { });
    }

    $('lbClose').addEventListener('click', leaveViewer);
    $('lbPrev').addEventListener('click', () => step(-1));
    $('lbNext').addEventListener('click', () => step(1));
    $('lbFull').addEventListener('click', toggleFullscreen);
    // Tapping the photo shows or hides the controls.
    lb.addEventListener('click', e => { if (e.target === lb || e.target === lbImg) lb.classList.toggle('hide-ui'); });

    document.addEventListener('keydown', e => {
        if (e.altKey || e.ctrlKey || e.metaKey) return;
        if (lb.classList.contains('open')) {
            if (e.key === 'ArrowRight') step(1);
            else if (e.key === 'ArrowLeft') step(-1);
            else if (e.key === 'Escape') leaveViewer();
            else if (e.key === 'f' || e.key === 'F') toggleFullscreen();
            else return;
            e.preventDefault();
        } else if (e.key === 'Escape' && document.body.classList.contains('drawer-open')) {
            closeDrawer();
        } else if (view === 'album' && e.key === 'Escape' && !(e.target instanceof HTMLSelectElement)) {
            leaveAlbum();
        }
    });

    // Swipe left/right to change photo (ignored while pinch-zoomed or with two fingers).
    let touchX = null, touchY = 0;
    lb.addEventListener('touchstart', e => {
        if (e.touches.length === 1) { touchX = e.touches[0].clientX; touchY = e.touches[0].clientY; } else touchX = null;
    }, { passive: true });
    lb.addEventListener('touchend', e => {
        if (touchX === null) return;
        const t = e.changedTouches[0];
        const dx = t.clientX - touchX, dy = t.clientY - touchY;
        touchX = null;
        if (window.visualViewport && window.visualViewport.scale > 1.01) return;
        if (Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy) * 1.5) step(dx < 0 ? 1 : -1);
    }, { passive: true });

    window.addEventListener('hashchange', route);
    route();
})();
