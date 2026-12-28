const assert = require('node:assert/strict');
const { test } = require('node:test');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const vm = require('node:vm');
const { installHumans } = require('../../browser-support/humans-js.cjs');

function element(extra = {}) {
    const classes = new Set(['d-none']);
    return {
        textContent: '', innerHTML: '', dataset: {}, listeners: {}, classes,
        classList: { toggle: (name, on) => { if (on) classes.add(name); else classes.delete(name); } },
        addEventListener(name, handler) { this.listeners[name] = handler; },
        scrollIntoView() {}, focus() {},
        ...extra,
    };
}

function page(respond) {
    const source = readFileSync(resolve(__dirname,
        '../../../src/Sections/Humans.Teams/Views/TeamAdmin/EditPage.cshtml'), 'utf8');
    const start = source.indexOf('(function () {');
    const end = source.indexOf('</script>', start);
    assert.ok(start >= 0 && end > start);
    const inserted = [];
    const elements = {
        pageImageFiles: element({ files: [], dataset: { addUrl: '/add', deleteUrl: '/delete' } }),
        pageImages: element({ innerHTML: 'old list' }),
        pageImageStatus: element(), pageImageError: element(),
    };
    const text = 'Welcome';
    let cursor = 0;
    const area = { humansMde: { codemirror: {
        lineCount: () => 1, setCursor: () => { cursor = text.length; }, getCursor: () => cursor,
        getRange: (_, to) => text.slice(0, to), focus() {},
        replaceSelection: added => inserted.push(text.slice(0, cursor) + added + text.slice(cursor)),
    } } };
    const handlers = {};
    const requests = [];
    const context = {
        FormData, URLSearchParams,
        document: {
            getElementById: id => elements[id],
            querySelector: () => area,
            addEventListener: (name, handler) => { handlers[name] = handler; },
        },
        fetch: async (url, init) => {
            requests.push({ url, body: init.body });
            const { status = 200, body = '', type = 'text/html', redirected = false } = respond(requests.length);
            return { status, ok: status < 400, redirected, headers: { get: () => type }, text: async () => body };
        },
    };
    installHumans(context); vm.createContext(context); vm.runInContext(source.slice(start, end), context);
    handlers.DOMContentLoaded();
    const click = (attribute, button, defaultPrevented = false) => handlers.click({
        defaultPrevented, target: { closest: selector => selector === `[${attribute}]` ? button : null },
    });
    return {
        elements, requests, inserted, click,
        clickInEditor: () => handlers.focusin({ target: { closest: () => ({}) } }),
        upload: names => {
            elements.pageImageFiles.files = names.map(name => new File(['x'], name));
            return elements.pageImageFiles.listeners.change();
        },
    };
}

test('one refused file is explained and the others still arrive', async () => {
    const ui = page(n => n === 1
        ? { status: 400, body: 'a.gif is not a picture.', type: 'text/plain; charset=utf-8' }
        : { body: 'new list' });
    await ui.upload(['a.gif', 'b.jpg']);
    assert.equal(ui.requests.length, 2);
    assert.equal(ui.elements.pageImages.innerHTML, 'new list');
    assert.equal(ui.elements.pageImageError.textContent, 'a.gif is not a picture.');
    assert.equal(ui.elements.pageImageError.classes.has('d-none'), false);
    assert.match(ui.elements.pageImageStatus.textContent, /^1 image added/);
    assert.equal(ui.elements.pageImageFiles.disabled, false);
});

test('a sign-in page never replaces the list', async () => {
    const ui = page(() => ({ body: '<form>Sign in</form>', redirected: true }));
    await ui.upload(['a.jpg']);
    assert.equal(ui.elements.pageImages.innerHTML, 'old list');
    assert.match(ui.elements.pageImageError.textContent, /could not be uploaded/);
});

test('insert gives the image its own paragraph: at the cursor, or at the end before anyone clicked in the text', () => {
    const ui = page(() => ({}));
    const button = { dataset: { label: 'kitchen', url: '/uploads/teams/1/kitchen-2.jpg' } };
    const image = '![kitchen](/uploads/teams/1/kitchen-2.jpg)';
    ui.click('data-image-insert', button);
    assert.equal(ui.inserted[0], `Welcome\n\n${image}\n\n`);

    const placed = page(() => ({}));
    placed.clickInEditor();
    placed.click('data-image-insert', button);
    assert.equal(placed.inserted[0], `${image}\n\nWelcome`);
});

test('delete waits for the confirmation', async () => {
    const ui = page(() => ({ body: 'shorter list' }));
    const button = { dataset: { imageDelete: 'kitchen-2.jpg' } };
    ui.click('data-image-delete', button, true);
    assert.equal(ui.requests.length, 0);
    ui.click('data-image-delete', button);
    await new Promise(done => setTimeout(done, 10));
    assert.equal(ui.requests[0].body.get('fileName'), 'kitchen-2.jpg');
    assert.equal(ui.elements.pageImages.innerHTML, 'shorter list');
});
