const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { test } = require('node:test');
const vm = require('node:vm');

const site = readFileSync(resolve(__dirname, '../../../src/Humans.Web/wwwroot/js/site.js'), 'utf8');
const script = site.slice(site.indexOf('// <record-dialog>:'), site.indexOf('// Act-in-place tables'));

const classes = (...names) => ({ contains: name => names.includes(name) });

function page(hash = '') {
    const p = { shown: [], hidden: [], open: null, on: {}, linkFocused: 0, backs: 0 };
    const listen = (event, handler) => { p.on[event] = handler; };
    const elements = {
        'grant-1': {
            id: 'grant-1', classList: classes('modal', 'record-dialog'),
            querySelector: selector => selector === '.show [data-record-dialog-back]' ? { click: () => p.backs++ } : null,
        },
        'grant-2': { id: 'grant-2', classList: classes('modal', 'record-dialog') },
        'another-modal': { id: 'another-modal', classList: classes('modal') },
    };
    p.dialog = elements['grant-1'];
    p.modal = elements['another-modal'];
    p.location = { hash, pathname: '/Preapprovals/Admin/p', search: '?x=1' };
    vm.runInNewContext(script, {
        window: { addEventListener: listen },
        document: {
            addEventListener: listen,
            getElementById: id => elements[id] ?? null,
            querySelector: selector => selector === '.record-dialog.show' ? p.open
                : selector === 'a[href="#grant-1"]' ? { focus: () => p.linkFocused++ } : null,
        },
        location: p.location,
        history: { replaceState: (_state, _title, url) => { assert.equal(url, '/Preapprovals/Admin/p?x=1'); p.location.hash = ''; } },
        bootstrap: { Modal: {
            getOrCreateInstance: element => ({ show: () => p.shown.push(element) }),
            getInstance: element => ({ hide: () => p.hidden.push(element) }),
        } },
    });
    return p;
}

test("a dialog's address opens it, on arrival and on a click", () => {
    const arrived = page('#grant-1');
    assert.deepEqual(arrived.shown, [arrived.dialog]);

    const clicked = page();
    assert.deepEqual(clicked.shown, []);
    clicked.location.hash = '#grant-1';
    clicked.on.hashchange();
    assert.deepEqual(clicked.shown, [clicked.dialog]);

    assert.deepEqual(page('#grant-gone').shown, []);
    assert.deepEqual(page('#another-modal').shown, []);
});

test("leaving a dialog's address closes it", () => {
    const p = page('#grant-1');
    p.open = p.dialog;
    p.on.hashchange();
    assert.deepEqual(p.hidden, []);

    p.location.hash = '';
    p.on.hashchange();
    assert.deepEqual(p.hidden, [p.dialog]);

    p.on['hidden.bs.modal']({ target: p.dialog });
    assert.equal(p.linkFocused, 1);
});

test('an address left while its dialog was opening is followed once it is open', () => {
    const p = page('#grant-1');
    p.location.hash = '';
    p.on.hashchange();
    assert.deepEqual(p.hidden, []);

    p.on['shown.bs.modal']({ target: p.modal });
    assert.deepEqual(p.hidden, []);
    p.on['shown.bs.modal']({ target: p.dialog });
    assert.deepEqual(p.hidden, [p.dialog]);
});

test('closing for another dialog leaves that one its address and the focus', () => {
    const p = page('#grant-1');
    p.location.hash = '#grant-2';
    p.on['hidden.bs.modal']({ target: p.dialog });
    assert.deepEqual([p.location.hash, p.linkFocused], ['#grant-2', 0]);
});

test('closing a dialog frees its address, returns to its first form and hands back the focus', () => {
    const p = page('#grant-1');

    p.on['hidden.bs.modal']({ target: p.modal });
    assert.deepEqual([p.location.hash, p.backs, p.linkFocused], ['#grant-1', 0, 0]);

    p.on['hidden.bs.modal']({ target: p.dialog });
    assert.deepEqual([p.location.hash, p.backs, p.linkFocused], ['', 1, 1]);
});

test('an open dialog puts the cursor in its first field only when that is empty', () => {
    const p = page('#grant-1');
    let focused = 0;
    const shown = field => {
        p.dialog.querySelector = selector => selector === '.record-dialog-step.show' ? { querySelector: () => field } : null;
        p.on['shown.bs.modal']({ target: p.dialog });
    };

    shown({ value: '150.00', focus: () => focused++ });
    shown(null);
    p.dialog.querySelector = () => null;
    p.on['shown.bs.modal']({ target: p.dialog });
    assert.equal(focused, 0);
    shown({ value: '', focus: () => focused++ });
    assert.equal(focused, 1);
});

test('a dialog form sends once, and again on a page the browser brings back', () => {
    const p = page();
    const form = { classList: classes('record-dialog-step') };
    const submit = (target, defaultPrevented = false) => {
        let stopped = false;
        p.on.submit({ target, defaultPrevented, preventDefault: () => { stopped = true; } });
        return stopped;
    };

    submit(form, true); // Cancelled by a confirmation or validation: nothing was sent.
    assert.deepEqual([submit(form), submit(form)], [false, true]);
    p.on.pageshow({});
    assert.equal(submit(form), false);
    const other = { classList: classes() };
    assert.deepEqual([submit(other), submit(other)], [false, false]);
});

test('switching forms moves the focus into the new one, only while the dialog is open', () => {
    const p = page();
    let focused = 0;
    const shown = (open, ...names) => p.on['shown.bs.collapse']({ target: {
        classList: classes(...names),
        closest: selector => open && selector === '.modal.show' ? {} : null,
        querySelector: () => ({ focus: () => focused++ }),
    } });

    shown(false, 'record-dialog-step');
    shown(true, 'an-accordion');
    assert.equal(focused, 0);
    shown(true, 'record-dialog-step');
    assert.equal(focused, 1);
});
