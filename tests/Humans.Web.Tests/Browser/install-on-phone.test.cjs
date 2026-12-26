const assert = require('node:assert/strict');
const { test } = require('node:test');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const vm = require('node:vm');

const wwwroot = resolve(__dirname, '../../../src/Humans.Web/wwwroot');
const read = file => readFileSync(resolve(wwwroot, file), 'utf8');

test('the service worker sees no request and stores nothing', () => {
    const listeners = {};
    // No `caches`, `indexedDB` or `fetch` here: touching one throws.
    const self = { addEventListener: (type, listener) => { listeners[type] = listener; }, skipWaiting() {} };
    vm.runInNewContext(read('service-worker.js'), { self });

    assert.deepEqual(Object.keys(listeners), ['install']);
    listeners.install({});
});

test('every manifest icon exists at its stated size', () => {
    const { icons } = JSON.parse(read('site.webmanifest'));
    assert.ok(icons.length > 0);
    for (const icon of icons) {
        const png = readFileSync(resolve(wwwroot, '.' + icon.src));
        // A PNG's width and height are the two big-endian numbers at byte 16.
        assert.equal(`${png.readUInt32BE(16)}x${png.readUInt32BE(20)}`, icon.sizes, icon.src);
    }
});

function pasteForm(standalone) {
    const attributes = {};
    const classes = new Set();
    const input = {
        value: '',
        classList: { toggle: (name, on) => { if (on) classes.add(name); else classes.delete(name); } },
        setAttribute(name, value) { attributes[name] = value; },
        focus() {},
        addEventListener(_, listener) { page.type = () => listener({}); },
    };
    const page = { input, attributes, classes, opened: [] };
    page.form = {
        hidden: true,
        querySelector: () => input,
        addEventListener(_, listener) { page.submit = link => { input.value = link; listener({ preventDefault() {} }); }; },
    };
    vm.runInNewContext(read('js/paste-sign-in-link.js'), {
        URL,
        document: { getElementById: () => page.form },
        navigator: { standalone },
        location: { assign: path => page.opened.push(path) },
    });
    return page;
}

test('the paste form stays hidden outside the installed iPhone app', () => {
    assert.equal(pasteForm(undefined).form.hidden, true);
    assert.equal(pasteForm(false).form.hidden, true);
    assert.equal(pasteForm(true).form.hidden, false);
});

test('a pasted sign-in link opens inside the app', () => {
    const page = pasteForm(true);
    page.submit(' https://humans.example/Account/SignInLinkConfirm?userId=1&token=a_b ');
    page.submit('https://humans.example/Account/SignInLinkSignup?token=c&email=d%40example.com');
    assert.deepEqual(page.opened, ['/Account/SignInLinkConfirm?userId=1&token=a_b', '/Account/SignInLinkSignup?token=c&email=d%40example.com']);
    assert.equal(page.classes.has('is-invalid'), false);
});

test('anything else pasted is refused at the field', () => {
    for (const wrong of ['', 'hello', 'https://humans.example/Shifts', 'https://evil.example//evil.example/Account/SignInLinkConfirm', 'javascript:alert(1)']) {
        const page = pasteForm(true);
        page.submit(wrong);
        assert.deepEqual(page.opened, [], wrong);
        assert.ok(page.classes.has('is-invalid'), wrong);
        assert.match(page.attributes['aria-describedby'], /pasted-link-error/);
        page.type();
        assert.equal(page.classes.has('is-invalid'), false, 'typing again clears the error');
    }
});
