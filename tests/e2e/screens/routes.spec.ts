import { test, expect, type Page } from '@playwright/test';
import fs from 'node:fs';
import { localizedHeading, localizedPages } from './headings';
import { actor, idOf, language, manifest, pageOf, sizes, visit, wordsOf, type Example } from './demo';

// Require an action-specific visible control, heading or words of the story in addition to the MVC result: without a line
// here, the words the demo's list has for the page. Aliases share the page assertion but get separate navigations, status
// checks and evidence.
const told = Symbol('the words the list has for the page');
type Words = string | typeof told;
type Signal = { selector?: string; text?: Words; value?: Words };
const shows = (text: Words): Signal => ({ text });
const control = (selector: string, value?: Words): Signal => ({ selector, value });
const heading = (text: Words): Signal => ({ selector: 'h1,h2,h3', text });
const signals: Record<string, Signal> = {
  'SystemRoles/AddRole': control('select[name=RoleName]'),
  'ProfileEmails/AdminEmails': control('#raw-user-emails'),
  'MemberOutbox/AdminOutbox': shows('Emails the system has sent to this human.'),
  'Google/Human': heading('Google Sync Audit: ' + manifest.people.volunteer.name),
  'UsersAdmin/AdminDetail': shows(manifest.people.volunteer.email),
  'ConsentReviewQueue/Detail': control('form[action$="/Reject"] button[type=submit]'),
  'ProfileView/ViewProfile': heading(told),
  'FacilitatedMessage/SendMessage': control('form[action^="/Email/SendMessage/"] button[type=submit]'),
  'Calendar/Team': control('#calendar-timezone'),
  'Calendar/Event': heading(told),
  'Calendar/Edit': control('#Title', told),
  'Calendar/EditOccurrence': control('#OverrideStartLocal'),
  'CampAdmin/RolesDrillDown': heading(told),
  'CampAdmin/EditRole': control('input[name=Name]', told),
  'Camp/Details': heading(told),
  'Camp/SeasonDetails': heading(told),
  'Camp/Contact': control('form[action$="/Contact"] button[type=submit]'),
  'Camp/Edit': control('input[name=Name]', told),
  'Container/Index': control('[data-bs-target="#addContainerModal"]'),
  'CityPlanning/ContainerMap': control('#container-sidebar'),
  'EventsAdmin/EditVenue': control('#Name', told),
  'EventsAdmin/EditCategory': control('#Name', told),
  'Events/Edit': control('#Title', told),
  'Events/BarrioSubmit': control('#Title', ''),
  'Events/BarrioEdit': control('#Title', told),
  'EventsModeration/Edit': control('#Title', told),
  'Team/Join': control('form[action$="/Join"] button[type=submit]'),
  'Team/EditTeam': control('input[name=Name]', told),
  'TeamAdmin/Members': control('#human-search-team-add-member'),
  'TeamAdmin/EditPage': control('#IsPublicPage'),
  'TeamAdmin/EarlyEntry': heading('Early Entry'),
  'TeamResources/Index': heading('Resources'),
  'Roles/Owner': heading(told),
  'ShiftAdmin/Index': shows(wordsOf(pageOf('ShiftAdmin/EmailRota'))!),
  'ShiftAdmin/EmailTeamRotas': heading(told),
  'ShiftAdmin/EmailRota': heading(told),
  'Tasks/Team': control('#filter-priority'),
  'Tasks/Details': heading(told),
  'Guide/Document': { selector: '.guide-content h1', text: told },
  'Google/Resource': heading(told),
  'TeamMessage/SendMessage': control('form[action*="/SendMessage/"] button[type=submit]'),
  'Pleo/Entry': heading(told),
  'GovernanceAssemblyAdmin/Edit': control('#Location', told),
  'GovernanceVotesAdmin/Edit': control('input[name="Title[es]"]', told),
  'Cron/Job': heading(told),
  'MailerLiteAdmin/Debug': heading('Audience Debug'),
  'TicketsPlatformAdmin/Index': heading(told),
  'TicketsSalesAdmin/Orders': heading('Ticket orders'),
  'TicketsSupportAdmin/Refunds': heading('Refunds'),
  'TicketsSupportAdmin/Resale': heading('Resale queue'),
  'TicketsSupportAdmin/Cancel': heading('Cancel the event'),
  'TicketsSupportAdmin/Companions': heading('Companion requests'),
  'TicketsSupportAdmin/Report': heading('Sales report'),
  'Newsletter/Confirm': control('main form[method=post] button[type=submit]'),
  'Workgroups/Details': heading(told),
  'Workgroups/Edit': control('input[name=Name]', told),
  'Workgroups/CreateMeeting': control('#meeting-form input[name=Title]', ''),
  'Workgroups/EditMeeting': control('#meeting-form input[name=Title]', told),
  'Workgroups/AddLogEntry': control('form[action$="/Log/Save"] input[name=Title]', ''),
  'Workgroups/EditLogEntry': control('input[name=Title]', told),
  'Workgroups/CreateDocument': control('form[action$="/Documents/Save"] input[name=Title]', ''),
  'Workgroups/EditDocument': control('input[name=Title]', told),
  'DiditFake/Index': heading(told),
  'SurveyAdmin/Check': control('#wording-check'),
  'SurveyAdmin/Edit': control('#survey-builder-form input[name="Title[en]"]', wordsOf(pageOf('SurveyAdmin/Edit'))!),
  'SurveyAdmin/Send': heading(told),
  'SurveyAdmin/Results': control('a[href*="/Export"]'),
  'AdminLegalDocuments/EditLegalDocument': control('input[name=Name]', told),
  'Campaign/Edit': control('input[name=title]', told),
  'Campaign/Detail': heading(told),
  'GrantsAdmin/Program': heading(told),
  'GrantsAdmin/Edit': control('input[name=Name]', told),
  'StoreAdmin/Edit': control('input[name=Name]', told),
  'BudgetAdmin/CategoryDetail': heading(told),
  'Budget/CategoryDetail': heading(told),
  'PreapprovalsAdmin/Program': heading(told),
  'PreapprovalsAdmin/Edit': control('input[name=Name]', told),
  'Preapprovals/Program': heading(told),
  'Expenses/NewLine': control('a[href*="type=Invoice"]'),
  'Expenses/Iban': control('input[name=Iban]'),
  'Expenses/LineEdit': control('input[name=Description]', told),
  'GovernanceVotesAdmin/Peek': heading('Live tally'),
  'TicketBuy/Resale': control('form:has(input[name=directedToken]) button[type=submit]'),
};

const otherPages: Record<string, Signal> = {
  'TicketsSalesAdmin/Index': shows(wordsOf(pageOf('TicketsPlatformAdmin/Index'))!),
  'TicketsSalesAdmin/Edit': control('#PlatformKey'),
  'TicketsSalesAdmin/Platforms': control('#platform-' + wordsOf(pageOf('TicketsPlatformAdmin/Index'))),
  'GovernanceApplications/Create': control('form[action$="/Applications/Create"] input[name=ConfirmAccuracy]'),
  'Guide/Index': control('a[href="/Guide/GettingStarted"]'),
  'Calendar/Index': control('#calendar-timezone'),
  'Calendar/List': control('#calendar-timezone'),
  'CityPlanning/Index': control('#map-page'),
  'CityPlanning/BarrioMap': control('#map-page'),
  'Legal/Index': control('#legal-tabs'),
  'Home/Index': shows(manifest.people.volunteer.name),
  'Profile/UsersMe': heading(manifest.people.volunteer.name),
  'ShiftProfile/ShiftInfo': control('#stepTitle'),
};
const memberPages = new Set([...localizedPages, ...Object.keys(otherPages)]);

async function startSurvey(page: Page, culture: string) {
  const { url, action } = pageOf('Survey/Public');
  await visit(page, url, action);
  const start = page.locator(`form[action="${url}/Start"]`);
  await start.locator('select[name=Culture]').selectOption(culture);
  await start.locator('button[type=submit]').click();
  await expect(page).toHaveURL(manifest.url + pageOf('Survey/PublicPage').url);
}

async function verify(page: Page, route: Example, culture: string) {
  const { action, actor: slug, url } = route;
  if (action === 'Survey/PublicPage') await startSurvey(page, culture);
  const response = await visit(page, url, action);
  const headers = response.headers();
  expect(headers['x-screen-actor'], slug).toBe(idOf(slug));
  expect(headers['x-screen-culture'], url).toBe(culture);
  const partial = headers['x-screen-result'] === 'PartialViewResult';
  if (!partial) await expect(page.locator('html')).toHaveAttribute('lang', culture);
  const resource = !route.template && localizedPages.includes(action)
    ? await localizedHeading(page, action, culture)
    : undefined;
  const signal = resource ? heading(resource.expected)
    : signals[action] ?? otherPages[action] ?? (route.shows ? shows(told) : undefined);
  const words = (said: Words) => said === told ? wordsOf(route, culture)! : said as string;
  expect(signal, action + ' needs a page-specific assertion').toBeDefined();
  const content = page.locator((await page.locator('main').count()) ? 'main' : 'body').first();
  if (signal.selector) {
    let element = page.locator(signal.selector).filter({ visible: true });
    if (signal.text) element = element.filter({ hasText: words(signal.text) });
    await expect(element.first(), url).toBeVisible();
    if (signal.value !== undefined) await expect(element.first()).toHaveValue(words(signal.value));
  } else {
    await expect(content, url).toContainText(words(signal.text!), { useInnerText: true });
  }
  const visible = await content.innerText();
  // Ignore IANA time zones such as America/New_York and constant names in setup instructions.
  const keys = [...new Set(visible.match(/(?<![\/\w])[A-Z][a-z][A-Za-z0-9]+_[A-Z][A-Za-z0-9_]{3,}\b/g) ?? [])];
  return { resource, assertion: JSON.stringify(signal, (_, said) => said === told ? words(told) : said), status: response.status(), actual: headers['x-screen-action'], result: headers['x-screen-result'],
    lang: await page.locator('html').getAttribute('lang'), cultureHeader: headers['x-screen-culture'], keys,
    heading: (await content.locator('h1,h2').first().textContent({ timeout: 500 }).catch(() => ''))?.trim() };
}

const routes = manifest.pages.filter(route => route.kind === 'Page' && (route.template || memberPages.has(route.action)));
const samples = new Set(['Camp/Details', 'Team/Join', 'Calendar/Event', 'Survey/PublicPage',
  'Tasks/Details', 'Workgroups/Details', 'Ticket/Attendees', 'Expenses/LineProofs', 'Profile/Me', 'Shifts/Index']);

for (const slug of new Set(routes.map(route => route.actor))) {
  test('Verified screens for ' + slug, async ({ browser }, info) => {
    test.setTimeout(900_000);
    const page = await actor(browser, slug, sizes.desktop);
    const rows: unknown[] = [];
    const failures: string[] = [];
    const examples = routes.filter(route => route.actor === slug);
    const locales = !process.env.SCREEN_ENGLISH_ONLY && examples.some(r => r.audience === 'Public') ? manifest.cultures : ['en'];
    const evidence = info.outputPath(slug + '-screens.json');
    let active = 'en';
    try {
      for (const culture of locales) {
        await page.goto('/Camps', { waitUntil: 'domcontentloaded' });
        await language(page, culture);
        active = culture;
        for (const route of examples) {
          if (route.audience === 'Restricted' && culture !== 'en') continue;
          const name = culture + ' ' + route.url;
          await test.step(name, async () => {
            const row = { ...route, culture };
            try {
              const facts = await verify(page, route, culture);
              if (samples.has(route.action) && (culture === 'en' || (culture === 'es' && route.action === 'Team/Join')))
                await page.screenshot({ path: info.outputPath(culture + '-' + route.url.split('/')[1] + '-'
                  + route.action.replace('/', '-') + '.png'), animations: 'disabled' });
              rows.push({ ...row, ...facts, outcome: 'verified' });
            } catch (error) {
              const reason = String(error).split('\n').slice(0, 7).join(' ').slice(0, 480);
              if (failures.length < 3)
                await page.screenshot({ path: info.outputPath('failure-' + failures.length + '.png') }).catch(() => {});
              rows.push({ ...row, outcome: 'blocked', reason });
              failures.push(name + ' ' + reason);
            }
          });
        }
        fs.writeFileSync(evidence, JSON.stringify(rows, null, 2));
      }
    } finally {
      fs.writeFileSync(evidence, JSON.stringify(rows, null, 2));
      if (active !== 'en') {
        await page.goto('/Camps', { waitUntil: 'domcontentloaded' });
        await language(page, 'en');
      }
      await page.context().close();
    }
    expect(failures).toEqual([]);
  });
}

test('Every address that names a record has one in the story', () => {
  expect(manifest.gaps).toEqual([]);
});
