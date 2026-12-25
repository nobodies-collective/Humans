const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { test } = require('node:test');
const vm = require('node:vm');

const source = readFileSync(resolve(__dirname,
    '../../../src/Sections/Humans.Preapprovals/Views/PreapprovalsAdmin/Program.cshtml'), 'utf8');
const script = source.match(/<script>([\s\S]*?)<\/script>/)[1];

function page(hash = '') {
    const shown = [];
    const on = {};
    const popup = { id: 'grant-1' };
    const listen = (event, handler) => { on[event] = handler; };
    const location = { hash, pathname: '/Preapprovals/Admin/p', search: '' };
    vm.runInNewContext(script, {
        window: { addEventListener: listen },
        document: { addEventListener: listen, getElementById: id => id === popup.id ? popup : null },
        location,
        history: { replaceState: (_state, _title, url) => { assert.equal(url, location.pathname); location.hash = ''; } },
        bootstrap: { Modal: { getOrCreateInstance: element => ({ show: () => shown.push(element) }) } },
    });
    return { shown, on, popup, location };
}

test('a grant address opens its popup, on arrival and on a click', () => {
    const arrived = page('#grant-1');
    assert.deepEqual(arrived.shown, [arrived.popup]);

    const clicked = page();
    assert.deepEqual(clicked.shown, []);
    clicked.location.hash = '#grant-1';
    clicked.on.hashchange();
    assert.deepEqual(clicked.shown, [clicked.popup]);

    assert.deepEqual(page('#grant-gone').shown, []);
});

test('closing the popup frees its address and leaves the revoke step', () => {
    const p = page('#grant-1');
    let back = 0;
    p.popup.querySelector = selector => selector === '.show [data-grant-back]' ? { click: () => back++ } : null;

    p.on['hidden.bs.modal']({ target: { id: 'another-popup' } });
    assert.equal(p.location.hash, '#grant-1');

    p.on['hidden.bs.modal']({ target: p.popup });
    assert.equal(p.location.hash, '');
    assert.equal(back, 1);
});

test('switching to the revoke step moves the focus into it', () => {
    const p = page();
    let focused = 0;
    const form = { querySelector: () => ({ focus: () => focused++ }) };
    const popup = { querySelector: selector => selector === 'form.show' ? form : null };

    p.on['shown.bs.collapse']({ target: { closest: () => popup } });
    p.on['shown.bs.collapse']({ target: { closest: () => null } });
    assert.equal(focused, 1);
});
