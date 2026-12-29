// Facts that once misfired in a screen review (R90). Run with `npm test` from tools/look-audit.
import test from 'node:test';
import assert from 'node:assert/strict';
import { chromium } from 'playwright';
import { collect } from './facts.mjs';

const browser = await chromium.launch();
test.after(() => browser.close());

async function facts(html, { phone = false, kiosk = false, admin = false } = {}) {
  const page = await browser.newPage({ viewport: phone ? { width: 390, height: 844 } : { width: 1440, height: 900 } });
  await page.setContent(kiosk ? `<title>Gate · Gate</title><body class="gate-kiosk"><main>${html}</main></body>`
    : `<title>Fixture - Humans</title><body class="${admin ? 'admin-shell' : ''}"><main><h1>Fixture</h1>${html}</main>`);
  const measured = await page.evaluate(collect, { phone });
  await page.close();
  return measured.facts.map(f => `${f.rule} ${f.what}`);
}

const prose = 'Sync now re-reads the purchase-document list, sweeps the last 45 days of the ledger and refreshes the chart. '.repeat(3);

test('an admin line past the reading width is an R5 fact, a wrapped one or a cell is not', async () => {
  assert.deepEqual((await facts(`<div>${prose}</div>`, { admin: true })).map(f => f.slice(0, 17)), ['R5 a line of text']);
  assert.deepEqual(await facts(`<div style="max-width: 640px">${prose}</div><table><tr><td>${prose}</td></tr></table>`, { admin: true }), []);
  assert.deepEqual(await facts(`<div>${prose}</div>`), []);
});

test('an admin table that scrolls inside a box is an R5 fact, one that only scrolls sideways is not', async () => {
  const rows = `<table>${'<tr><td>Dec 1</td></tr>'.repeat(40)}</table>`;
  assert.deepEqual(await facts(`<div style="max-height: 200px; overflow: auto">${rows}</div>`, { admin: true }),
    ['R5 a table in a box 200px high that scrolls inside the page']);
  assert.deepEqual(await facts(`<div style="overflow-x: auto">${rows}</div>`, { admin: true }), []);
});

const disclosure = open => `<details${open ? ' open' : ''}><summary>More filters</summary>
  <label for="from">From</label><input id="from"><input id="bare"><a href="/x">Open the statement</a><a href="/y"><img src="data:," alt="" width="16" height="16"></a></details>`;

test('a closed details is not measured', async () => {
  assert.deepEqual(await facts(disclosure(false)), []);
});

test('an open details is measured', async () => {
  assert.deepEqual(await facts(disclosure(true)), ['R33 no visible label tied to it', 'R82 icon-only control with no accessible name']);
});

test('a button takes its name from a labelled icon inside, not from a hidden one', async () => {
  assert.deepEqual(await facts('<button><i role="img" aria-label="Remove" style="display:inline-block;width:9px;height:9px"></i></button><button><i title="Remove" style="display:inline-block;width:9px;height:9px"></i></button>'), []);
  assert.deepEqual(await facts('<button><i aria-hidden="true"></i></button><button><i title="Remove" aria-hidden="true"></i></button><button><i title="Remove" hidden></i></button>'),
    Array(3).fill('R82 icon-only control with no accessible name'));
});

test('a label on screen but not tied is named as that', async () => {
  assert.deepEqual(await facts('<div><label>Person</label><input name="userId"></div>'),
    ['R33 label "Person" is on screen but not tied to it (no for)']);
});

const table = headers => `<table><thead><tr>${headers.map(h => `<th><button class="sortable-table-button">${h}</button></th>`).join('')}
  <th>Notes</th></tr></thead><tbody><tr><td>a</td><td>b</td><td>c</td></tr></tbody></table>`;

test('the only sortable column is an R57 fact, not an R80 one', async () => {
  assert.deepEqual(await facts(table(['Name']), { phone: true }), ['R57 the table sorts by this column only']);
});

test('sort buttons with a choice are measured for height', async () => {
  // The height is the browser's default line, so only the rule is pinned.
  assert.deepEqual((await facts(table(['Name', 'Joined']), { phone: true })).map(f => f.slice(0, 3)), ['R80', 'R80']);
});

test('a closed details whose panel is fixed off screen is not cut off', async () => {
  // The Gate help panel: fixed and centred, so its box hangs off the left edge while the details is closed.
  const panel = `<details><summary style="height: 52px">?</summary><div style="position: fixed; left: 50%; top: 50%; transform: translate(-50%, -50%); width: 440px">
    <h2>Quick guide</h2><p>Scan the next ticket any time.</p></div></details>`;
  assert.deepEqual(await facts(panel, { phone: true }), []);
});

test('a kiosk is exempt from R11 and from R33 for a field with an aria-label', async () => {
  assert.deepEqual(await facts('<input aria-label="Scan a ticket" placeholder="Scan a ticket"><input placeholder="Code">', { kiosk: true }),
    ['R33 no visible label tied to it']);
});

test('a map library\'s own controls are not measured for height', async () => {
  const map = `<div class="maplibregl-control-container"><div class="maplibregl-ctrl"><button style="height: 29px" aria-label="Zoom in">+</button></div></div>`;
  assert.deepEqual(await facts(map, { phone: true }), []);
});
