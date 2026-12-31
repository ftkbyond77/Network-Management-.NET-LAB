import { expect, test } from '@playwright/test';
import { sendTraffic, sendsTraffic, setting } from './platform';

test('send test traffic', async ({ request }) => {
  test.skip(!sendsTraffic, 'Only for an empty test platform.');
  await sendTraffic(request);
});

test('plain http leads to https', async ({ request, baseURL }) => {
  test.skip(!baseURL!.startsWith('https:') || !process.env['WEB_PORT'], 'Needs the address of plain http.');
  const answer = await request.get(`http://${new URL(baseURL!).hostname}:${process.env['WEB_PORT']}/overview`, { maxRedirects: 0 });
  expect(answer.status()).toBe(307);
  expect(answer.headers()['location']).toMatch(/^https:.*\/overview$/);
});

test('sign in', async ({ page }) => {
  await page.goto('/bandwidth');
  await expect(page).toHaveURL(/\/login\?returnUrl=/);

  await page.getByLabel('User name').fill(setting('ADMIN_USER'));
  await page.getByLabel('Password').fill('not the password');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toContainText('Check the user name and password');

  await page.getByLabel('Password').fill(setting('ADMIN_PASSWORD'));
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/bandwidth$/);
  await page.context().storageState({ path: 'test-results/session.json' });
});
