const assert = require('node:assert/strict');
const { test } = require('node:test');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const vm = require('node:vm');

const site = readFileSync(resolve(__dirname, '../../../src/Humans.Web/wwwroot/js/site.js'), 'utf8');
const script = site.slice(site.indexOf('// Permission grid:'), site.indexOf('// Clickable table rows'));

function setup({ view, manage }) {
    let change;
    const viewBox = { checked: view, dataset: { manage: 'manage' } };
    const manageBox = { checked: manage, dataset: { view: 'view' } };
    const context = {
        document: {
            addEventListener: (type, handler) => { if (type === 'change') change = handler; },
            getElementById: id => ({ view: viewBox, manage: manageBox })[id],
        },
    };
    vm.createContext(context);
    vm.runInContext(script, context);
    const tick = (box, on) => { box.checked = on; change({ target: { closest: () => box } }); };
    return { viewBox, manageBox, tick };
}

test('Ticking Manage ticks View', () => {
    const { viewBox, manageBox, tick } = setup({ view: false, manage: false });
    tick(manageBox, true);
    assert.equal(viewBox.checked, true);
});

test('Unticking View unticks Manage', () => {
    const { viewBox, manageBox, tick } = setup({ view: true, manage: true });
    tick(viewBox, false);
    assert.equal(manageBox.checked, false);
});

test('Unticking Manage leaves View as it is', () => {
    const { viewBox, manageBox, tick } = setup({ view: true, manage: true });
    tick(manageBox, false);
    assert.equal(viewBox.checked, true);
});

test('Ticking View leaves Manage as it is', () => {
    const { viewBox, manageBox, tick } = setup({ view: false, manage: false });
    tick(viewBox, true);
    assert.equal(manageBox.checked, false);
});
