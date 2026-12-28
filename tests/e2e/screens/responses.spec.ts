import { test, expect, type Browser } from '@playwright/test';
import fs from 'node:fs';
import { actor, idOf, manifest, pageOf, sizes, visit, wordsOf } from './demo';

// Supplemental response checks. These are never counted as localized HTML pages.
const pathFor = (action: string) => pageOf(action).url;
const { things } = manifest;
const listed = (action: string) => {
  const { action: name, actor: slug, url: path } = pageOf(action);
  return { action: name, slug, path };
};
// An assembly that is still a draft, and an item on its agenda.
const assembly = '/Governance/Assembly/' + things['assembly:later'];
const motion = things['assembly:later:2'];
const vote = '/Governance/Votes/' + motion;
const title = wordsOf(pageOf('GovernanceVotesAdmin/Edit'))!;
const surveyId = pathFor('SurveyAdmin/Results').split('/').pop()!;
const question = wordsOf(pageOf('Survey/PublicPage'), 'es')!;
type Check = {
  slug: string;
  action: string;
  path: string;
  kind: 'lookup' | 'preview' | 'export' | 'redirect' | 'draft' | 'wrong owner';
  target?: string | RegExp;
  hidden?: string; // words of the story a refused request must not carry
  verify?: (body: string) => void;
};

const finds = (person: string) => (body: string) =>
  expect(JSON.parse(body)).toContainEqual(expect.objectContaining({ userId: idOf(person) }));

const checks: Check[] = [
  { ...listed('TeamAdmin/SearchUsers'), kind: 'lookup', verify: finds('long-name') },
  { ...listed('TeamAdmin/LookupTicket'), kind: 'lookup', verify: finds(pageOf('TicketBuy/Order').actor) },
  { ...listed('Team/GetTeamGoogleResources'), kind: 'lookup',
    verify: body => expect(JSON.parse(body)).toContainEqual(expect.objectContaining({ type: 'Google Group' })) },
  { ...listed('ShiftAdmin/SearchVolunteers'), kind: 'lookup', verify: finds('volunteer') },
  { ...listed('ShiftAdmin/SearchTags'), kind: 'lookup',
    path: pathFor('ShiftAdmin/SearchTags') + '?q=no-such-tag', verify: body => expect(JSON.parse(body)).toEqual([]) },
  ...['AnnouncePreview', 'VotingOpenedPreview'].map(name => ({
    ...listed('GovernanceAssemblyAdmin/' + name), kind: 'preview' as const,
    // These GETs render to a local JSON response without a delivery step.
    verify: (body: string) => {
      const row = JSON.parse(body);
      expect(row.subject).toMatch(/\S/);
      expect(row.html).toContain(wordsOf(pageOf('GovernanceAssemblyAdmin/' + name)));
    },
  })),
  { ...listed('SurveyAdmin/ExportCsv'), kind: 'export',
    verify: body => { expect(body).toContain('response_id'); expect(body).toContain(question); } },
  { ...listed('SurveyAdmin/ExportJson'), kind: 'export',
    verify: body => {
      const data = JSON.parse(body);
      expect(data.SurveyId).toBe(surveyId);
      expect(JSON.stringify(data.Questions)).toContain(question);
      expect(data.Rows.length).toBeGreaterThan(0);
    } },
  // Everybody was invited, so whoever tries it gets their own answer sheet.
  { ...listed('SurveyAdmin/Official'), kind: 'redirect', target: /^\/Survey\/Answer\?t=[\w-]+$/ },
  { slug: 'board', action: 'GovernanceVotes/Start', kind: 'redirect', path: assembly + '/Vote', target: assembly },
  // An item of the assembly whose voting is over.
  { ...listed('GovernanceVotes/Results'), kind: 'redirect', target: pathFor('Governance/Results') + '#item-2' },
  // A draft is never published. Check that the voting flow cannot expose it as a live ballot.
  { slug: 'board', action: 'GovernanceVotes/Item', kind: 'draft', path: assembly + '/Vote/' + motion, target: assembly },
  { slug: 'board', action: 'GovernanceVotes/Summary', kind: 'draft', path: assembly + '/Vote/Summary', target: assembly },
  { slug: 'volunteer', action: 'GovernanceVotes/Details', kind: 'draft', path: vote },
  { slug: 'volunteer', action: 'GovernanceVotes/Results', kind: 'draft', path: vote + '/Results' },
  { slug: 'admin', action: 'GovernanceVotesAdmin/Peek', kind: 'draft',
    path: '/Governance/Votes/Admin/' + motion + '/Peek' },
  { slug: 'coordinator', action: 'DiditFake/Index', kind: 'wrong owner', path: pathFor('DiditFake/Index') },
  { slug: 'coordinator', action: 'Agent/Conversation', kind: 'wrong owner', path: pathFor('Agent/Conversation'),
    hidden: wordsOf(pageOf('Agent/Conversation'))! },
  { ...listed('Events/BulkUploadTemplate'), kind: 'export',
    verify: body => { expect(body).toContain(wordsOf(pageOf('EventsAdmin/EditCategory'))); expect(body).toContain('DurationMinutes'); } },
];

/** The code on a ticket of last year's sale. */
async function lastYearsCode(browser: Browser) {
  const page = await actor(browser, 'tickets-admin', sizes.desktop);
  try {
    await page.goto('/Tickets/Admin/Sales/' + manifest.things['sale:last-year'] + '/Orders');
    await page.goto((await page.locator('main a[href*="/Tickets/Admin/Sales/Order/"]').first().getAttribute('href'))!);
    return (await page.locator('main code').filter({ hasText: /^[A-Z0-9]{17}$/ }).first().innerText()).trim();
  } finally {
    await page.context().close();
  }
}

test('Lookups, previews, exports, redirects and private records return the expected response', async ({ browser }, info) => {
  const evidence: unknown[] = [];
  for (const slug of new Set(checks.map(c => c.slug))) {
    const page = await actor(browser, slug, sizes.desktop);
    try {
      for (const row of checks.filter(c => c.slug === slug)) {
        await test.step(row.action, async () => {
          const path = row.path;
          if (row.action === 'TeamAdmin/LookupTicket') {
            const previous = path.replace(/q=.*/, 'q=' + await lastYearsCode(browser));
            expect(await page.evaluate(async url => (await fetch(url)).json(), previous)).toEqual([]);
          }
          const [response, body] = await Promise.all([
            page.waitForResponse(r => r.url() === manifest.url + path && r.request().method() === 'GET', { timeout: 5000 }),
            page.evaluate(async path => (await fetch(path)).text(), path),
          ]);
          const headers = response.headers();
          const negative = row.kind === 'draft' || row.kind === 'wrong owner';
          const missing = negative && !row.target;
          // ASP.NET re-executes the error action for a bare NotFound result.
          expect(headers['x-screen-action']).toBe(missing ? 'Home/Error' : row.action);
          expect(headers['x-screen-actor']).toBe(idOf(slug));
          if (row.target) {
            expect(response.status()).toBe(302);
            if (typeof row.target === 'string') expect(headers.location).toBe(row.target);
            else expect(headers.location).toMatch(row.target);
          } else if (missing) {
            expect(response.status()).toBe(404);
            expect(body).not.toContain(row.hidden ?? (row.kind === 'draft' ? title : 'Fake ID check'));
          } else {
            expect(response.status()).toBe(200);
            expect(headers['content-type']).toContain(row.path.endsWith('.csv') || row.action === 'Events/BulkUploadTemplate'
              ? 'text/csv' : 'application/json');
            if (row.kind === 'export') expect(headers['content-disposition']).toContain('attachment;');
            else expect(headers['x-screen-result']).toBe('JsonResult');
            row.verify!(body);
          }
          evidence.push({
            actor: slug, action: row.action, actual: headers['x-screen-action'], url: row.path,
            status: response.status(), kind: row.kind, target: row.target,
            result: headers['x-screen-result'], type: headers['content-type'],
            outcome: negative ? 'negative' : 'verified',
          });
        });
      }
    } finally {
      await page.context().close();
    }
  }
  fs.writeFileSync(info.outputPath('responses.json'), JSON.stringify(evidence, null, 2));
});

// Files and images, apart from the translated pages: the allowed request gets the file, anyone else nothing.
const signatures: Record<string, number[]> = {
  'image/png': [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a],
  'image/jpeg': [0xff, 0xd8, 0xff],
  'application/pdf': [0x25, 0x50, 0x44, 0x46, 0x2d],
};
// The exports are checked above.
const files = manifest.pages.filter(p => p.kind === 'File' && !checks.some(c => c.action === p.action));
const fileFor = (action: string) => files.find(r => r.action === action)!.url;
type Refusal = { slug: string; action: string; path: string; answer: 'missing' | 'denied' };
const refusals: Refusal[] = [
  { slug: 'coordinator', action: 'Expenses/Attachment', path: fileFor('Expenses/Attachment'), answer: 'missing' },
  { slug: 'coordinator', action: 'Expenses/AttachmentView', path: fileFor('Expenses/AttachmentView'), answer: 'missing' },
  { slug: 'coordinator', action: 'Issues/Screenshot', path: fileFor('Issues/Screenshot'), answer: 'missing' },
  { slug: 'volunteer', action: 'Pleo/Receipt', path: fileFor('Pleo/Receipt'), answer: 'denied' },
  { slug: 'finance-admin', action: 'Pleo/Receipt', path: fileFor('Pleo/Receipt').replace(/[^/]+$/, 'no-such-receipt'),
    answer: 'missing' },
  { slug: 'volunteer', action: 'Store/InvoicePdf', path: fileFor('Store/InvoicePdf'), answer: 'denied' },
  { slug: 'anonymous', action: 'TicketCode/Code', path: '/Tickets/Code/not-a-minted-token', answer: 'missing' },
  // The open vote's tally is embargoed until it closes.
  { slug: 'volunteer', action: 'GovernanceVotes/ResultsCsv', path: pathFor('GovernanceVotes/Details') + '/Results.csv',
    answer: 'missing' },
];

function startsWith(body: Buffer, magic: number[]) {
  return magic.every((byte, i) => body[i] === byte);
}

test('Files and images reach the allowed request only', async ({ browser }, info) => {
  expect(files.map(f => f.action).sort()).toEqual(['Expenses/Attachment', 'Expenses/AttachmentView',
    'GovernanceVotes/ResultsCsv', 'Issues/Screenshot', 'Pleo/Receipt', 'Store/InvoicePdf', 'TicketCode/Code']);
  const evidence: unknown[] = [];
  for (const slug of new Set([...files.map(f => f.actor), ...refusals.map(r => r.slug)])) {
    const page = await actor(browser, slug, sizes.desktop);
    try {
      for (const route of files.filter(f => f.actor === slug)) {
        await test.step(route.action, async () => {
          const response = await page.request.get(route.url, { maxRedirects: 0 });
          const headers = response.headers();
          const body = await response.body();
          const type = headers['content-type'].split(';')[0];
          expect(response.status(), route.url).toBe(200);
          expect(headers['x-screen-action']).toBe(route.action);
          expect(headers['x-screen-result']).toMatch(/^File/);
          if (type === 'text/csv') {
            const header = body.toString('utf8').replace(/^\uFEFF/, '').split('\n')[0].trim();
            expect(header).toBe('Vote,' + wordsOf(pageOf('Governance/Results')));
          } else {
            expect(Object.keys(signatures)).toContain(type);
            expect(startsWith(body, signatures[type]), route.url).toBe(true);
          }
          evidence.push({ actor: slug, action: route.action, url: route.url, status: response.status(), type,
            size: body.length, outcome: 'verified' });
        });
      }
      for (const row of refusals.filter(r => r.slug === slug)) {
        await test.step(row.action + ' refused', async () => {
          const response = await page.request.get(row.path, { maxRedirects: 0 });
          const headers = response.headers();
          const body = await response.body();
          if (row.answer === 'denied') {
            expect(response.status(), row.path).toBe(302);
            expect(new URL(headers.location, manifest.url).pathname).toBe('/Account/AccessDenied');
          } else {
            expect(response.status(), row.path).toBe(404);
            // ASP.NET re-executes the error action for a bare NotFound result.
            expect(headers['x-screen-action']).toBe('Home/Error');
          }
          expect(headers['content-type'] ?? '').not.toMatch(/^(image|application\/pdf|text\/csv)/);
          expect(Object.values(signatures).some(magic => startsWith(body, magic))).toBe(false);
          evidence.push({ actor: slug, action: row.action, url: row.path, status: response.status(),
            answer: row.answer, outcome: 'negative' });
        });
      }
    } finally {
      await page.context().close();
    }
  }
  fs.writeFileSync(info.outputPath('files.json'), JSON.stringify(evidence, null, 2));
});
