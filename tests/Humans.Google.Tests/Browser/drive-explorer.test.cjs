const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.resolve(__dirname,
    '../../../src/Sections/Humans.Google/wwwroot/js/drive-explorer.js'), 'utf8');
const flush = () => new Promise(resolve => setImmediate(resolve));
const reader = { recipient: 'reader@example.org', access: 'reader', category: 'External',
    priority: 'Review', audience: 'ExternalUser' };
const folder = (id, name, parentId) => ({ id, parentId, name, isFolder: true, shares: [] });
const file = (id, shares = [reader], parentId = 'art') => ({ id, parentId, name: id + '.pdf', isFolder: false, shares });
const data = files => ({
    status: { version: '1' }, scanned: '09:00', gaps: [], items: [
        folder('teams', 'Teams'), folder('art', 'Art / Grants', 'teams'), folder('copy', 'Art / Grants', 'teams'),
        folder('empty', 'Archive'), ...files
    ]
});

function explorer(initial) {
    const elements = new Map(), requests = [], timers = [], replies = [];
    function get(selector) {
        if (!elements.has(selector)) elements.set(selector, {
            dataset: {}, scrollTop: 0, querySelector: get, setAttribute() {},
            addEventListener(event, handler) { this[event] = handler; }
        });
        return elements.get(selector);
    }
    get('#drive-data').textContent = JSON.stringify(initial);
    const root = get('.drive-explorer');
    root.dataset.url = '/Google/ExternalSharing';
    const location = new URL('https://example.org/Google/ExternalSharing?folder=art');
    const entries = [{ url: location.href, state: null }];
    let position = 0;
    function move(delta) {
        position += delta;
        const { url, state } = entries[position];
        location.href = url;
        get('window').popstate({ state });
    }
    const history = {
        get state() { return entries[position].state; },
        replaceState(state, title, url = location.href) {
            location.href = url;
            entries[position] = { url: location.href, state };
        },
        pushState(state, title, url) {
            entries.length = ++position;
            this.replaceState(state, title, url);
        },
        back: () => move(-1),
        forward: () => move(1)
    };
    vm.runInNewContext(source, {
        document: { querySelector: get }, window: get('window'), location, URL, URLSearchParams, history,
        setTimeout: fn => timers.push(fn),
        fetch: async url => {
            requests.push(url);
            return { ok: true, json: async () => JSON.parse(JSON.stringify(replies.shift())) };
        }
    });
    return { get, requests, timers, replies, history, location, html: () => get('.results').innerHTML,
        click: (action, value = '') => root.click({ target: { closest: () => ({ dataset: { do: action, value } }) } }) };
}

test('Forward from a recipient opens the next filter and keeps its history entry', () => {
    const internal = { ...reader, recipient: 'team@org.example', category: 'Internal', audience: 'InternalUser', priority: 'Lower' };
    const ui = explorer(data([file('a'), file('b', [internal], 'copy'), file('c', [reader], 'copy')]));
    ui.click('recipient', reader.recipient);
    ui.click('filter', 'internal');
    ui.history.back();
    assert.match(ui.html(), /2 items · 1 drive/);
    ui.history.forward();
    assert.equal(ui.location.search, '?filter=internal');
    assert.match(ui.html(), /b.pdf/);
    assert.doesNotMatch(ui.html(), /a.pdf/);
    ui.history.back();
    ui.click('back');
    assert.equal(ui.location.search, '?folder=art');
    assert.match(ui.html(), /a.pdf/);
    assert.deepEqual(ui.requests, []);
});

test('the tree and recipient pivot use ids, retain batches and never fetch while browsing', () => {
    const ui = explorer(data([file('a'), file('b'), file('c'), file('other', [reader], 'copy')]));
    assert.match(ui.get('aside').innerHTML, /Archive/);
    assert.match(ui.html(), /3 files · Same direct access/);
    ui.click('batch', 'a');
    assert.match(ui.html(), /a.pdf/);
    assert.doesNotMatch(ui.html(), /other.pdf/);
    ui.click('recipient', reader.recipient);
    assert.match(ui.html(), /4 items · 1 drive/);
    assert.match(ui.html(), /other.pdf/);
    ui.click('back');
    assert.match(ui.html(), /a.pdf/);
    assert.doesNotMatch(ui.html(), /other.pdf/);
    assert.deepEqual(ui.requests, []);
});

test('filtering out extra grants cannot create a batch or hide an expiry exception', () => {
    const extra = { ...reader, recipient: 'private@example.org', category: 'Internal', audience: 'InternalUser', priority: 'Lower' };
    const ui = explorer(data([file('a'), file('b'), file('c', [reader, extra]),
        file('later', [{ ...reader, expiry: '2027-01-01' }]), file('<img src=x>', [reader], 'copy')]));
    ui.click('filter', 'external');
    assert.doesNotMatch(ui.html(), /Same direct access|private@example.org|<img/);
    assert.match(ui.html(), /&lt;img src=x&gt;/);
    assert.match(ui.html(), /later.pdf/);
});

test('identical multi-recipient grants group regardless of Google response order', () => {
    const second = { ...reader, recipient: 'second@example.org' };
    const ui = explorer(data([file('a', [reader, second]), file('b', [second, reader]), file('c', [reader, second])]));
    assert.match(ui.html(), /3 files · Same direct access/);
    assert.match(ui.html(), /second@example.org/);
    assert.equal(ui.get('.notes span').textContent, '6 direct shares');
});

test('refresh polls only status, then applies the new scan on request without losing scope', async () => {
    const current = data([file('first')]);
    current.status.running = true;
    const ui = explorer(current);
    assert.match(ui.html(), /first.pdf/);
    const next = data([file('second'), file('other', [reader], 'copy')]);
    next.status.version = '2';
    ui.replies.push(next.status, next);
    await ui.timers.shift()();
    assert.match(ui.get('#scan-status').innerHTML, /Show new results/);
    assert.match(ui.html(), /first.pdf/);
    assert.equal(ui.timers.length, 0);
    ui.click('apply');
    await flush();
    assert.deepEqual(ui.requests, ['/Google/ExternalSharing?statusOnly=true', '/Google/ExternalSharing?data=true']);
    assert.match(ui.html(), /second.pdf/);
    assert.doesNotMatch(ui.html(), /first.pdf|other.pdf/);
});

test('search exposes matching files inside batches and recipient groups', () => {
    const ui = explorer(data([file('proof-1'), file('proof-2'), file('proof-3')]));
    const search = ui.get('input[type=search]');
    search.value = 'proof';
    search.input();
    assert.match(ui.html(), /proof-3.pdf/);
    ui.click('people');
    assert.match(ui.html(), /proof-3.pdf/);
    ui.click('person', reader.recipient);
    assert.doesNotMatch(ui.html(), /proof-3.pdf/);
});

test('a failed scan keeps the previous results and reports the failure', async () => {
    const current = data([file('first')]);
    current.status.running = true;
    const ui = explorer(current);
    ui.replies.push({ error: 'Drive offline', running: false, version: '1' });
    await ui.timers.shift()();
    assert.match(ui.html(), /first.pdf/);
    assert.match(ui.get('#scan-status').innerHTML, /role="alert".*Drive offline.*previous scan/);
    assert.equal(ui.timers.length, 0);
});
