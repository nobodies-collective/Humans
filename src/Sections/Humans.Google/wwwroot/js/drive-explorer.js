(() => {
    'use strict';
    const explorer = document.querySelector('.drive-explorer');
    const find = selector => explorer.querySelector(selector);
    const results = find('.results');
    const search = find('input[type=search]');
    const form = find('#drive-scan');
    const rail = find('aside');
    const number = new Intl.NumberFormat().format;
    const count = (n, noun = 'item') => `${number(n)} ${noun}${n === 1 ? '' : 's'}`;
    const itemCount = shares => new Set(shares.map(s => s.item)).size;
    const high = shares => shares.filter(s => s.priority === 'High').length;
    const rank = s => ['High', 'Review', 'Lower'].indexOf(s.priority);
    const icon = name => `<i class="fa-solid fa-${name}" aria-hidden="true"></i>`;
    const escape = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;')
        .replaceAll('>', '&gt;').replaceAll('"', '&quot;');
    const button = (action, value, label, css = '', attrs = '') =>
        `<button type="button" class="${css}" data-do="${action}" data-value="${escape(value)}" ${attrs}>${label}</button>`;
    const chevron = open => icon(open ? 'chevron-down' : 'chevron-right');
    const filters = new Map([
        ['high', ['High priority', 'circle-exclamation', s => s.priority === 'High']],
        ['open', ['Open access', 'globe', s => s.category === 'Open']],
        ['writers', ['External writers', 'pen', s => s.category === 'External' && s.writer]],
        ['external', ['All external', 'user', s => s.category === 'External']],
        ['unverified', ['Unverified', 'user-group', s => s.category === 'Unverified']],
        ['internal', ['Internal', 'building', s => s.category === 'Internal']]
    ]);
    const audiences = {
        Public: 'Public on the web', Link: 'Open link', Domain: 'External domain',
        ExternalGroup: 'External group', InternalGroup: 'Unverified group', Unknown: 'Unidentified',
        ExternalUser: 'External account', Member: 'External · member without a matching grant',
        Expected: 'External · matches team roster', InternalUser: 'Internal account', InternalDomain: 'Internal domain'
    };
    const roles = { reader: 'Viewer', commenter: 'Commenter', writer: 'Editor', fileOrganizer: 'Content manager', organizer: 'Manager' };
    const nodes = new Map();
    const expanded = new Set();
    const batches = new Set();
    let all, drives, snapshot, previous;
    let nextEntry = 0;
    const params = new URLSearchParams(location.search);
    let view = {
        folder: params.get('folder') || '', filter: params.get('filter') || '', people: params.get('by') === 'recipient',
        recipient: '', peopleOpen: new Set(), query: '', detail: ''
    };

    function load(data) {
        const first = !snapshot;
        snapshot = data;
        nodes.clear();
        all = [];
        drives = [];
        // Parents always precede their children. Names may be repeated or contain slashes.
        for (const item of data.items) {
            nodes.set(item.id, item);
            const parent = nodes.get(item.parentId);
            item.path = [...(parent?.path || []), item];
            item.location = item.path.map(n => n.name).join(' / ');
            item.folders = [];
            item.high = 0;
            item.total = 0;
            if (!parent) drives.push(item);
            else if (item.isFolder) parent.folders.push(item);

            // Compare every direct grant before filtering, including expiry and domain discovery.
            item.signature = JSON.stringify([item.parentId, item.shares.map(s => JSON.stringify(s)).sort()]);
            for (const grant of item.shares) {
                grant.item = item;
                grant.role = grant.access === 'writer' && item.isFolder ? 'Contributor' : roles[grant.access] || 'Unknown role';
                grant.label = audiences[grant.audience] + (grant.domainLink ? ' · link only' : '');
                grant.key = grant.audience === 'Unknown' ? 'unknown:' + all.length : grant.recipient.toLowerCase();
                grant.search = [item.location, item.teams, grant.recipient, grant.label, grant.role].join(' ').toLowerCase();
                all.push(grant);
            }
            if (item.shares.length) {
                for (const ancestor of item.path) {
                    ancestor.high += high(item.shares);
                    ancestor.total++;
                }
            }
        }
        for (const node of nodes.values()) node.folders.sort((a, b) => a.name.localeCompare(b.name));
        all.sort((a, b) => rank(a) - rank(b) || a.item.name.localeCompare(b.item.name));
        if (!nodes.get(view.folder)?.isFolder) view.folder = '';
        if (!filters.has(view.filter)) view.filter = '';
        if (first && !view.folder && !params.has('filter') && high(all)) view.filter = 'high';
        if (!first) {
            view.detail = '';
            batches.clear();
        }
        openPath();
        find('#scan-summary').textContent = `Scanned ${data.scanned} · ${count(drives.length, 'drive')} · ${totals(all)}`;
        const gapButton = find('.gap-button');
        gapButton.hidden = !data.gaps.length;
        gapButton.innerHTML = icon('triangle-exclamation') + ' Coverage gaps (' + number(data.gaps.length) + ') ' + icon('angle-down');
        find('#coverage').hidden = true;
        gapButton.setAttribute('aria-expanded', 'false');
        find('#coverage span').textContent = count(data.itemsChecked);
        find('#coverage ul').innerHTML = data.gaps.map(gap => `<li>${escape(gap)}</li>`).join('');
        find('#inventory').hidden = false;
        draw();
    }

    function openPath() {
        for (const node of nodes.get(view.folder)?.path || []) expanded.add(node.id);
    }

    function counters(n) {
        return `<span class="severity">${number(n.high)}<span class="visually-hidden"> high-priority shares</span></span>
            <span class="total">${number(n.total)}<span class="visually-hidden"> shared items</span></span>`;
    }

    function branch(node, depth) {
        const open = expanded.has(node.id);
        const toggle = node.folders.length ? button('toggle', node.id, chevron(open), 'disclosure',
            `aria-label="Toggle ${escape(node.name)}" aria-expanded="${open}"`) : '<span class="spacer"></span>';
        const symbol = !depth ? 'hard-drive' : open ? 'folder-open' : 'folder';
        const gap = node.gapCount ? `<span class="caution" role="img" aria-label="${count(node.gapCount, 'coverage gap')}">!</span>` : '';
        const name = `${icon(symbol)}<span>${escape(node.name)}${gap}</span>${counters(node)}`;
        return `<div class="railrow depth-${Math.min(depth, 4)}">${toggle}
            ${button('folder', node.id, name, 'railitem', `aria-current="${view.folder === node.id}"`)}</div>`
            + (open ? node.folders.map(n => branch(n, depth + 1)).join('') : '');
    }

    function sidebar() {
        const quick = [...filters].map(([key, [title, symbol, matches]]) => button('filter', key,
            `${icon(symbol)}${title}<span class="qty">${number(all.filter(matches).length)}</span>`,
            'railitem', `aria-pressed="${view.filter === key}"`)).join('');
        const total = counters({ high: high(all), total: itemCount(all) });
        rail.innerHTML = `<div class="eyebrow">Shares across all drives</div>${quick}
            <div class="eyebrow drives"><span>Shared drives</span><span>High</span><span>Items</span></div>`
            + button('folder', '', icon('layer-group') + 'All drives' + total, 'railitem',
                `aria-current="${!view.folder && !view.filter && !view.recipient}"`)
            + drives.map(n => branch(n, 0)).join('');
    }

    function recipient(s) {
        const symbol = { Link: 'link', Public: 'globe', Unknown: 'question', ExternalGroup: 'user-group',
            InternalGroup: 'user-group', Domain: 'building', InternalDomain: 'building' }[s.audience] || 'user';
        return `<span class="recipient">${icon(symbol)}<span>${escape(s.recipient)}</span></span>`;
    }

    function driveLink(item, text) {
        return `<a href="https://drive.google.com/open?id=${encodeURIComponent(item.id)}" target="_blank"
            rel="noopener noreferrer" class="quiet">${text} ${icon('arrow-up-right-from-square')}</a>`;
    }

    function details(item) {
        const folder = item.isFolder ? button('folder', item.id, 'Browse folder', 'quiet') : '';
        const metadata = [item.teams, item.path[0].restriction].filter(Boolean).map(escape).join(' · ');
        return `<div class="explain"><div><strong>Shared directly on this ${item.parentId ? item.isFolder ? 'folder' : 'file' : 'drive'}</strong>
            <div>${escape(item.location)}</div>${metadata}</div>${folder}${driveLink(item, 'Open in Drive')}</div>`;
    }

    function fileIcon(item) {
        if (item.isFolder) return item.parentId ? 'folder' : 'hard-drive';
        const ext = item.name.split('.').pop().toLowerCase();
        if (ext === 'pdf') return 'file-pdf';
        if (['xlsx', 'xls', 'csv'].includes(ext)) return 'file-excel';
        return ['png', 'jpg', 'jpeg', 'svg'].includes(ext) ? 'file-image' : 'file-lines';
    }

    function columns(title) {
        return `<div class="line labels"><span>${title}</span><span>${view.people ? 'Audience' : 'Shared with'}</span>
            <span>Role</span>${button('meaning', '', 'Priority ' + icon('circle-question'))}</div>`;
    }

    function row(s, title) {
        const label = `<small>${escape(s.label)}</small>`;
        const target = recipient(s) + label;
        const who = view.people ? label : s.audience === 'Unknown' ? target :
            button('recipient', s.key, target, 'who',
                `aria-label="Find ${escape(s.recipient)} across all drives" title="Find across all drives"`);
        const role = `<span class="${s.writer ? 'power' : ''}">${escape(s.role)}</span>`
            + (s.expires ? `<small>Until ${escape(s.expires)}</small>` : '');
        const priority = find('#priority-' + s.priority).innerHTML;
        return `<div class="line result">${title || ''}<div>${who}</div><div>${role}</div>${priority}</div>`;
    }

    function items(shares, flat) {
        const groups = new Map();
        for (const s of shares) {
            const item = s.item;
            // Anonymous permissions cannot establish that two files have the same audience.
            const key = item.isFolder || view.query.trim() || item.shares.some(g => g.audience === 'Unknown') ? item : item.signature;
            if (!groups.has(key)) groups.set(key, new Map());
            const files = groups.get(key);
            if (!files.has(item)) files.set(item, []);
            files.get(item).push(s);
        }
        const priority = files => rank(files.values().next().value[0]);
        return [...groups.values()].sort((a, b) => priority(a) - priority(b) || b.size - a.size).map(files => {
            if (files.size < 3) return [...files].map(([item, grants]) => itemRows(item, grants, flat)).join('');
            const [item, grants] = files.entries().next().value;
            return itemRows(item, grants, flat, [...files.keys()]);
        }).join('');
    }

    function itemRows(item, grants, flat, batch) {
        const open = batch ? batches.has(item.id) : view.detail === item.id;
        const path = flat && item.parentId ? `<small>${escape(nodes.get(item.parentId).location)}</small>` : '';
        const teams = item.teams && view.query.trim() ? `<small>${escape(item.teams)}</small>` : '';
        const label = batch ? count(batch.length, 'file') + ' · Same direct access' : escape(item.name);
        const title = button(batch ? 'batch' : 'detail', item.id,
            (batch ? chevron(open) + icon('layer-group') : icon(fileIcon(item))) + `<span>${label}${path}${teams}</span>`,
            'itemname', `aria-expanded="${open}"`);
        let html = grants.map((s, i) => row(s, i ? '<span></span>' : title)).join('');
        if (open && batch) {
            html += '<div class="filelist">' + batch.map(file => driveLink(file, escape(file.name))).join('') + '</div>';
        } else if (open) html += details(item);
        return html;
    }

    function people(shares) {
        const groups = new Map();
        for (const s of shares) {
            if (!groups.has(s.key)) groups.set(s.key, []);
            groups.get(s.key).push(s);
        }
        return [...groups.values()].sort((a, b) => rank(a[0]) - rank(b[0]) || b.length - a.length).map(group => {
            const s = group[0];
            const open = view.peopleOpen.has(s.key);
            const writers = group.filter(g => g.writer).length;
            const stats = count(itemCount(group)) + ' · ' + driveCount(group);
            const locations = [...new Set(group.map(g => g.item.path[0].name))];
            const summary = chevron(open) + recipient(s) + `<span class="places">${locations.map(escape).join(', ')}</span>
                <span class="scope-count">${stats}</span>` + (writers && view.filter !== 'writers'
                    ? `<span>Can edit ${count(writers)}</span>` : '');
            return button('person', s.key, summary, 'personrow', `aria-expanded="${open}"`)
                + (open ? columns('Item and location') + items(group, true) : '');
        }).join('');
    }

    function folderContents(folder, shares) {
        let html = '';
        if (folder.shares.length) {
            const kind = folder.parentId ? 'folder' : 'drive';
            html = `<div class="own"><div class="ownhead">${icon('folder-open')} Shared on this ${kind}
                <small>Access may extend to its contents</small>${driveLink(folder, 'Open in Drive')}</div>`
                + shares.filter(s => s.item === folder).map(s => row(s)).join('') + '</div>';
        }
        const folders = folder.folders.map(f => button('folder', f.id,
            `${icon('folder')}${escape(f.name)}<span class="scope-count">${count(f.total)}</span>`
            + (f.high ? `<span class="severity">${f.high} high</span>` : '') + icon('chevron-right'), 'childfolder')).join('');
        const files = items(shares.filter(s => !s.item.isFolder && s.item.parentId === folder.id), false);
        return html + (folders || files ? columns('Contents') + folders + files : '');
    }

    const totals = shares => count(shares.length, 'share') + ' on ' + count(itemCount(shares));
    const driveCount = shares => count(new Set(shares.map(s => s.item.path[0])).size, 'drive');

    function draw(reset = true, updateRail = true, navigate = false) {
        const folder = nodes.get(view.folder);
        const filter = filters.get(view.filter);
        const query = view.query.trim().toLowerCase();
        const shares = all.filter(s => (!folder || s.item.path.includes(folder)) && (!filter || filter[2](s))
            && (!view.recipient || s.key === view.recipient) && (!query || s.search.includes(query)));
        if (reset && query && view.people) {
            view.peopleOpen = new Set(shares.filter(s => view.recipient || !s.recipient.toLowerCase().includes(query)).map(s => s.key));
        }
        const offset = reset ? 0 : results.scrollTop;
        const focus = document.activeElement;
        const railOffset = rail.scrollTop;
        if (updateRail) {
            sidebar();
            rail.scrollTop = railOffset;
        }
        search.value = view.query;
        find('[data-do=items]').setAttribute('aria-pressed', !view.people);
        find('[data-do=people]').setAttribute('aria-pressed', view.people);

        const arrow = icon('angle-right');
        let title = button('folder', '', 'All drives', 'crumb');
        if (previous) title = button('back', '', icon('arrow-left') + ' Back to ' +
            escape(nodes.get(previous.folder)?.name || 'results'), 'quiet');
        else if (folder) {
            title = folder.path.map(n => button('folder', n.id, escape(n.name), 'crumb')).join(arrow);
            if (folder.path[0].restriction) title += ` <small>${escape(folder.path[0].restriction)}</small>`;
        } else if (filter) title += arrow + filter[0];
        const gaps = folder?.path[0].gapCount;
        if (gaps) title += ` · ${button('gaps', '', count(gaps, 'drive coverage gap'), 'quiet')}`;
        const description = filter ? driveCount(shares) : count(high(shares), 'high-priority share');
        const units = view.people ? count(new Set(shares.map(s => s.key)).size, 'recipient') : count(itemCount(shares));
        find('.location').innerHTML = `<div>${title}</div><span class="scope-count">${units} · ${description}</span>`;
        find('.notes span').textContent = count(shares.length, 'direct share');
        if (!shares.length) {
            const message = query || view.recipient || filter ? 'No matching shares' :
                (folder?.gapCount || !folder && snapshot.gaps.length) ? 'No shares found in the items checked' : 'No direct shares found';
            results.innerHTML = `<div class="empty">${message}` +
                (query || filter || view.recipient ? button('clear', '', 'Clear filters', 'quiet') : '') + '</div>';
        } else if (view.people) results.innerHTML = people(shares);
        else if (folder && !query) results.innerHTML = folderContents(folder, shares);
        else results.innerHTML = columns('Item and location') + items(shares, true);
        results.scrollTop = offset;
        if (focus?.dataset.do && !focus.isConnected) {
            const { do: action, value } = focus.dataset;
            find(`[data-do="${action}"][data-value="${CSS.escape(value)}"]`)?.focus({ preventScroll: true });
        }
        // Keep a bookmarkable folder or filter without putting recipients or search text in the URL.
        const url = new URL(explorer.dataset.url, location.href);
        if (view.folder) url.searchParams.set('folder', view.folder);
        else url.searchParams.set('filter', view.filter || 'all');
        if (view.people) url.searchParams.set('by', 'recipient');
        if (!previous && (url.href !== location.href || navigate && history.state?.scan)) {
            if (navigate) history.pushState(null, '', url);
            else history.replaceState(null, '', url);
        }
    }

    function select(folder, filter) {
        previous = null;
        view = { folder, filter, people: false, peopleOpen: new Set(), recipient: '', query: '', detail: '' };
        openPath();
    }

    function toggle(set, key) {
        if (set.has(key)) set.delete(key);
        else set.add(key);
    }

    function showRecipient(key) {
        previous ??= { ...view, scroll: results.scrollTop, entry: history.state.returnTo };
        view = { folder: '', filter: '', people: true, peopleOpen: new Set([key]), recipient: key, query: '', detail: '' };
        draw();
    }

    explorer.addEventListener('click', event => {
        const control = event.target.closest('button[data-do]');
        if (!control) return;
        const { do: action, value } = control.dataset;
        switch (action) {
            case 'gaps': {
                if (find('#coverage').hidden) find('.gap-button').click();
                find('#coverage').scrollIntoView({ block: 'nearest' });
                return;
            }
            case 'apply': refresh(); return;
            case 'retry': poll(); return;
            case 'meaning': {
                const help = find('.how');
                help.hidden = !help.hidden;
                find('.notes button').setAttribute('aria-expanded', !help.hidden);
                if (!help.hidden) help.scrollIntoView({ block: 'nearest' });
                return;
            }
            case 'toggle': toggle(expanded, value); break;
            case 'batch': toggle(batches, value); break;
            case 'detail': view.detail = view.detail === value ? '' : value; break;
            case 'person': toggle(view.peopleOpen, value); break;
            case 'items':
            case 'people': view.people = action === 'people'; view.detail = ''; break;
            case 'folder': select(value, ''); break;
            case 'filter': select('', value); break;
            case 'clear': select(view.folder, ''); break;
            case 'recipient':
                if (!previous) {
                    // The same folder URL can occur on both sides of a recipient. Keep addresses out of history.
                    const entry = ++nextEntry;
                    history.replaceState({ entry }, '', location.href);
                    const index = all.findIndex(s => s.key === value);
                    history.pushState({ scan: snapshot.status.version, index, returnTo: entry }, '', location.href);
                }
                showRecipient(value);
                return;
            case 'back': history.back(); return;
        }
        const navigate = ['items', 'people', 'folder', 'filter', 'clear'].includes(action);
        draw(navigate, true, navigate);
    });

    window.addEventListener('popstate', event => {
        if (!snapshot) return;
        if (previous && event.state?.entry === previous.entry) {
            view = previous;
            previous = null;
            if (!nodes.has(view.folder)) view.folder = '';
            openPath();
            draw();
            results.scrollTop = view.scroll;
            return;
        }
        const params = new URLSearchParams(location.search);
        const folder = params.get('folder');
        const filter = params.get('filter');
        select(nodes.get(folder)?.isFolder ? folder : '', filters.has(filter) ? filter : '');
        view.people = params.get('by') === 'recipient';
        if (event.state?.scan === snapshot.status.version && all[event.state.index])
            showRecipient(all[event.state.index].key);
        else draw();
    });

    search.addEventListener('input', () => {
        view.query = search.value;
        view.peopleOpen = new Set(view.recipient ? [view.recipient] : []);
        view.detail = '';
        draw(true, false);
    });
    find('.gap-button').addEventListener('click', event => {
        const coverage = find('#coverage');
        coverage.hidden = !coverage.hidden;
        event.currentTarget.setAttribute('aria-expanded', !coverage.hidden);
    });

    function status(message, error = false) {
        find('#scan-status').innerHTML = message
            ? `<div class="alert alert-${error ? 'danger' : 'info'}"${error ? ' role="alert"' : ''}>${message}</div>` : '';
        find('#first-scan').hidden = !!snapshot || !!message && !error;
        form.hidden = !snapshot;
        form.querySelector('button').disabled = !!message && !error;
    }

    async function read(query) {
        const response = await fetch(explorer.dataset.url + '?' + query, { cache: 'no-store' });
        if (!response.ok) throw new Error('Inventory unavailable');
        return response.json();
    }

    function progress(state) {
        if (state.running) {
            const last = snapshot ? ' · Browsing the previous scan' : ' · You can leave while the scan runs';
            status(icon('arrows-rotate') + ' Scanning ' + escape(state.progress || 'shared drives') + last);
            setTimeout(poll, 3500);
        } else if (state.error) {
            status(escape(state.error) + (snapshot ? ' Showing the previous scan.' : ''), true);
        } else if (!snapshot && state.version) {
            refresh();
        } else if (snapshot && !state.version) {
            status('The cached scan has expired. Scan again to update these results.', true);
        } else if (snapshot && state.version !== snapshot.status.version) {
            status('New scan ready. ' + button('apply', '', 'Show new results', 'quiet'));
        } else status('');
    }

    async function poll() {
        try {
            progress(await read('statusOnly=true'));
        } catch {
            status('Could not check the scan. ' + button('retry', '', 'Check again', 'quiet'), true);
        }
    }

    async function refresh() {
        status('Loading results…');
        try {
            const data = await read('data=true');
            if (data.items) load(data);
            progress(data.status);
        } catch {
            status('Could not load the scan. ' + button('apply', '', 'Try again', 'quiet'), true);
        }
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        status('Starting scan…');
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form) });
            if (response.status !== 204) throw new Error('Could not start scan');
            await poll();
        } catch {
            status('Could not start the scan. Check your connection and sign-in, then retry.', true);
        }
    });

    find('#scan-status').setAttribute('role', 'status');
    const initial = JSON.parse(find('#drive-data').textContent);
    if (initial.items) load(initial);
    progress(initial.status);
})();
