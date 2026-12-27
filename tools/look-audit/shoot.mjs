// Screenshots named pages at desktop and phone width, with measured facts, for looking at a change.
// Usage: LOOK_AUDIT_DEMO=<file> node shoot.mjs [--lang <culture>] <outName> <person|anon> <name=page>... [<person> <name=page>...]
// The file is what tests/Humans.DemoData writes with --pages: where the demo is and who is in it. A person is a role from
// it (treasurer, volunteer, person-042, admin). A page is an address (/Teams), or an action (Team/Details) for the one
// address the file has for it. Without LOOK_AUDIT_DEMO: LOOK_AUDIT_BASE_URL and /dev/login/<person>, as on a preview.
// <name=page::css selector> also saves that element alone as <name>-<width>-crop.png, for a change that is part of a page.
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { PNG } from 'pngjs';
import { collect } from './facts.mjs';

const require = createRequire(import.meta.url);
const { chromium } = require('playwright');
const axeSource = fs.readFileSync(require.resolve('axe-core/axe.min.js'), 'utf8');

const demo = process.env.LOOK_AUDIT_DEMO ? JSON.parse(fs.readFileSync(process.env.LOOK_AUDIT_DEMO, 'utf8')) : null;
const BASE = (demo?.url ?? process.env.LOOK_AUDIT_BASE_URL ?? 'http://localhost:5080').replace(/\/$/, '');
// A kept demo that people open can hold what they typed. Nobody but local.sh opens the one named pictures.
const isUntouched = demo !== null && (!demo.isKept || demo.name === 'pictures');
const usage = 'Usage: node shoot.mjs [--lang <culture>] <outName> <person|anon> <name=page>... [<person> <name=page>...]  (names unique)';
const stop = why => { console.error(why); process.exit(1); };
const args = process.argv.slice(2);
// People in the demo read their own language; a reviewer reads one.
const lang = args[0] === '--lang' ? args.splice(0, 2)[1] : 'en';
const [outName, ...rest] = args;
// A word without "=" starts a persona's group of pages.
const jobs = [];
let bad = false;
for (const arg of rest) {
  if (!arg.includes('=')) jobs.push({ persona: arg, pages: [] });
  else if (/^[^=/]+=[^=]/.test(arg) && jobs.length) {
    const [page, crop] = arg.slice(arg.indexOf('=') + 1).split('::');
    jobs.at(-1).pages.push({ name: arg.slice(0, arg.indexOf('=')), route: page.startsWith('/') ? page : addressOf(page), crop });
  }
  else bad = true;
}
const names = jobs.flatMap(j => j.pages.map(p => p.name));
// The output folder is emptied first, so its name is one plain folder name: never a path, never "..".
if (bad || !/^[A-Za-z0-9][A-Za-z0-9_-]*$/.test(outName ?? '') || jobs.length === 0 || jobs.some(j => j.pages.length === 0) || new Set(names).size !== names.length) {
  stop(usage);
}
if (demo && !demo.cultures.includes(lang)) stop(`The app has no language "${lang}": ${demo.cultures.join(', ')}.`);
for (const { persona } of jobs) {
  if (demo && persona !== 'anon' && !demo.people[persona])
    stop(`Nobody in the demo is "${persona}". There are ${Object.keys(demo.people).filter(p => !p.startsWith('person-')).join(', ')}, and person-001 and up.`);
}
const out = path.join(path.dirname(fileURLToPath(import.meta.url)), 'out', outName);
fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });

const browser = await chromium.launch();
const report = { baseUrl: BASE, startedAt: new Date().toISOString(), pages: [] };

const WIDTHS = [[1440, 900, 'desktop'], [390, 844, 'mobile']];
for (const { persona, pages } of jobs) {
  const adminShell = new Set();
  for (const [width, height, label] of WIDTHS) {
    // Same contexts as capture.mjs, so these shots compare with the audit's anchors.
    const mobile = label === 'mobile';
    const context = await browser.newContext({ viewport: { width, height }, deviceScaleFactor: 1, isMobile: mobile, hasTouch: mobile,
      extraHTTPHeaders: demo ? { 'X-Screen-Language': lang } : {} });
    const page = await context.newPage();
    if (persona !== 'anon') await page.goto(`${BASE}/dev/login/${demo ? `users/${demo.people[persona].id}` : persona}`, { waitUntil: 'load' });
    for (const { name, route, crop } of pages) {
      // Admin-shell pages are desktop only (R16, R89).
      if (mobile && adminShell.has(name)) continue;
      const response = await page.goto(BASE + route, { waitUntil: 'load' });
      // A page that never goes idle (polling, long-lived requests) is still shot.
      await page.waitForLoadState('networkidle', { timeout: 30000 }).catch(() => {});
      await acceptCookies(page);
      const stem = `${name}-${label}`;
      await page.screenshot({ path: path.join(out, `${stem}-fold.png`) });
      await page.screenshot({ path: path.join(out, `${stem}.png`), fullPage: true });
      const images = { fold: `${stem}-fold.png`, full: `${stem}.png`, ...split(stem, height) };
      if (crop) {
        // A selector that shows nothing at this width (or is not CSS) costs the crop, never the run.
        await page.locator(crop).first().screenshot({ path: path.join(out, `${stem}-crop.png`), timeout: 5000 })
          .then(() => { images.crop = `${stem}-crop.png`; }, e => console.error(`${name} ${label}: no crop for "${crop}": ${e.message.split('\n')[0]}`));
      }
      await page.evaluate(axeSource);
      const axe = await page.evaluate(async () => {
        const top = target => {
          try { const e = document.querySelector(target.join(' ')); return e ? Math.round(e.getBoundingClientRect().top + scrollY) : null; } catch { return null; }
        };
        return (await window.axe.run()).violations
          .filter(v => v.impact === 'serious' || v.impact === 'critical')
          .map(v => ({ id: v.id, impact: v.impact, nodes: v.nodes.length, targets: v.nodes.slice(0, 10).map(n => ({ el: n.target.join(' '), html: n.html.slice(0, 120), data: n.any[0]?.data, y: top(n.target) })) }));
      });
      const measured = await page.evaluate(collect, { phone: mobile });
      if (measured.adminShell) adminShell.add(name);
      // Which screen-high part a fact sits in, so a reviewer opens the right image.
      const facts = [...measured.facts, ...contrastFacts(axe)]
        .map(f => ({ ...f, part: images.parts && f.y != null && f.y < images.parts.length * height ? Math.floor(f.y / height) + 1 : null }));
      // Only the demo's host says which action answered; publish.sh takes nothing else (R91).
      const fromDemo = isUntouched && response?.headers()['x-screen-action'] !== undefined;
      report.pages.push({ name, persona, route, label, fromDemo, status: response?.status(), landed: page.url().replace(BASE, ''), title: measured.title, adminShell: measured.adminShell, overflow: measured.overflow, images, facts, axe });
    }
    await context.close();
  }
}
await browser.close();
fs.writeFileSync(path.join(out, 'report.json'), JSON.stringify(report, null, 1));
fs.writeFileSync(path.join(out, 'index.md'), indexMarkdown(report));
for (const r of report.pages) console.log(r.name, r.label, r.status, r.landed, 'overflow', r.overflow, 'facts', r.facts.length);
console.log(`Wrote ${out}`);

function addressOf(action) {
  const page = demo?.pages.find(p => p.action === action);
  if (!page) stop(`${demo ? 'The demo has no page for' : 'Without the demo there is no address for'} "${action}".`);
  // The list has the part that the page itself loads into a frame.
  return page.url.replace('?partial=true', '');
}

async function acceptCookies(page) {
  const accept = page.locator('#cookieAcceptBtn');
  if (await accept.isVisible().catch(() => false)) await accept.click().catch(() => {});
}

// A page taller than a screen and a half is also saved as screen-high parts plus one small whole-page image.
function split(stem, screen) {
  const full = PNG.sync.read(fs.readFileSync(path.join(out, `${stem}.png`)));
  if (full.height <= screen * 1.5) return {};
  const parts = [];
  const count = Math.min(Math.ceil(full.height / screen), 12);
  for (let i = 0; i < count; i++) {
    const y = i * screen;
    const part = new PNG({ width: full.width, height: Math.min(screen, full.height - y) });
    PNG.bitblt(full, part, 0, y, full.width, part.height, 0, 0);
    const file = `${stem}-part${String(i + 1).padStart(2, '0')}.png`;
    fs.writeFileSync(path.join(out, file), PNG.sync.write(part));
    parts.push(file);
  }
  const small = `${stem}-small.png`;
  fs.writeFileSync(path.join(out, small), PNG.sync.write(shrink(full, Math.ceil(Math.max(full.width / 480, full.height / 2400)))));
  return { parts, small, partsCut: Math.ceil(full.height / screen) > count };
}

// Box filter by a whole factor.
function shrink(src, f) {
  const dst = new PNG({ width: Math.floor(src.width / f), height: Math.floor(src.height / f) });
  for (let y = 0; y < dst.height; y++) for (let x = 0; x < dst.width; x++) {
    const sum = [0, 0, 0, 0];
    for (let dy = 0; dy < f; dy++) for (let dx = 0; dx < f; dx++) {
      const i = ((y * f + dy) * src.width + x * f + dx) * 4;
      for (let c = 0; c < 4; c++) sum[c] += src.data[i + c];
    }
    for (let c = 0; c < 4; c++) dst.data[(y * dst.width + x) * 4 + c] = Math.round(sum[c] / (f * f));
  }
  return dst;
}

function contrastFacts(axe) {
  const v = axe.find(a => a.id === 'color-contrast');
  return v ? v.targets.map(t => ({ rule: 'R77', what: `contrast ${t.data?.contrastRatio}:1, needs ${t.data?.expectedContrastRatio ?? '4.5:1'} (${t.data?.fgColor} on ${t.data?.bgColor}, axe)`, el: t.el, text: t.html, y: t.y })) : [];
}

function indexMarkdown(r) {
  const lines = [`# Screens`, '', `Base URL ${r.baseUrl}, started ${r.startedAt}. ${r.pages.every(p => p.fromDemo) ? 'Demo data.' : 'It can show more than demo data: never publish it.'}`, ''];
  const total = r.pages.reduce((n, p) => n + p.facts.length, 0);
  lines.push(`${new Set(r.pages.map(p => p.name)).size} pages, ${r.pages.length} captures, ${total} facts. Facts are measurements, not verdicts: check each against the image.`, '');
  for (const name of [...new Set(r.pages.map(p => p.name))]) {
    const caps = r.pages.filter(p => p.name === name);
    lines.push(`## ${name}`, '', `\`${caps[0].route}\` as ${caps[0].persona}${caps[0].adminShell ? ', admin shell (desktop only)' : ''}. Title: "${caps[0].title}".`, '');
    for (const c of caps) {
      const landed = c.landed !== c.route ? `, landed on \`${c.landed}\`` : '';
      lines.push(`### ${c.label}: HTTP ${c.status}${landed}`, '');
      const imgs = [...(c.images.parts ? [...c.images.parts, c.images.small] : [c.images.full]), ...(c.images.crop ? [c.images.crop] : [])];
      lines.push(imgs.map(i => `![${i}](${i})`).join(' '), '');
      if (c.images.partsCut) lines.push(`Parts stop at 12 screens; \`${c.images.full}\` is the whole page.`, '');
      if (!c.facts.length) lines.push('- No facts.');
      for (const rule of [...new Set(c.facts.map(f => f.rule))]) {
        const of = c.facts.filter(f => f.rule === rule);
        lines.push(...of.slice(0, 8).map(f => `- ${f.rule} ${f.what}: \`${f.el}\`${f.text ? ` "${f.text.replace(/\s+/g, ' ').slice(0, 80)}"` : ''}${f.part ? ` (part ${f.part})` : ''}`));
        if (of.length > 8) lines.push(`- ${rule}: ${of.length - 8} more like these in report.json`);
      }
      lines.push('');
    }
  }
  return lines.join('\n');
}
