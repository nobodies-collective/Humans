import { test as setup } from '@playwright/test';
import { authFile } from '../helpers/auth';
import { actor, sizes } from './demo';

setup('sign in for the existing access checks', async ({ browser }) => {
  for (const slug of ['volunteer', 'coordinator', 'shifts-admin', 'consent-admin', 'teams-admin']) {
    const page = await actor(browser, slug, sizes.desktop);
    await page.context().storageState({ path: authFile(slug) });
    await page.context().close();
  }
});
