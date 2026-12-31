import { expect, test } from '@playwright/test';
import { sendTraffic, sendsTraffic } from './platform';

const pages = [
  ['overview', 'Overview'], ['interfaces', 'Network interfaces'], ['devices', 'Devices'], ['live', 'Live view'], ['traffic', 'Traffic monitor'],
  ['bandwidth', 'Bandwidth'], ['connections', 'Connections'], ['analytics', 'Traffic analytics'], ['anomalies', 'Anomaly detection'],
  ['security', 'Security testing'], ['system', 'System monitoring'], ['settings', 'Settings'],
  ...['hash', 'password', 'encryption', 'tls', 'pentest', 'attacks'].map((topic) => [`simulation?topic=${topic}`, 'Security simulation']),
];

for (const [path, title] of pages) {
  test(`${title} (/${path}) loads without errors`, async ({ page }) => {
    const problems: string[] = [];
    page.on('pageerror', (error) => problems.push(error.message));
    page.on('response', (response) => {
      if (response.status() >= 400) problems.push(`${response.status()} ${response.url()}`);
    });

    await page.goto(`/${path}`);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(title);
    await expect(page.getByRole('progressbar')).toHaveCount(0);
    await page.waitForTimeout(500);

    if (process.env['SCREENSHOTS'])
      await page.screenshot({ path: `${process.env['SCREENSHOTS']}/${path.replace(/\W+/g, '-')}.png` });

    // On a phone nothing may be cut off at the side.
    await page.setViewportSize({ width: 390, height: 844 });
    // Polls, because the menu slides away first.
    await expect.poll(() => page.evaluate(() => {
      const content = document.querySelector('mat-sidenav-content')!;
      return content.scrollWidth - content.clientWidth;
    }), 'content wider than the screen').toBeLessThanOrEqual(1);
    if (process.env['SCREENSHOTS'])
      await page.screenshot({ path: `${process.env['SCREENSHOTS']}/${path.replace(/\W+/g, '-')}-phone.png` });

    expect(problems).toEqual([]);
  });
}

test('traffic arrives live', async ({ page, request }) => {
  test.skip(!sendsTraffic, 'Needs test traffic.');
  await page.goto('/live');
  await expect(page.getByText('Live updates are not connected.')).toHaveCount(0);

  await expect(async () => {
    await sendTraffic(request);
    await expect(page.locator('app-kpi', { hasText: 'Incoming' }).locator('.value')).toHaveText('8.0 Mbit/s', { timeout: 1000 });
  }).toPass({ timeout: 15_000 });
  await expect(page.getByRole('cell', { name: 'www.example.com' }).first()).toBeVisible();
  await expect(page.getByRole('region', { name: 'Packets' })).toContainText('192.0.2.10:50000');
});

test('charts can be read as a table', async ({ page }) => {
  test.skip(!sendsTraffic, 'Needs test traffic.');
  await page.goto('/bandwidth');
  await page.getByRole('button', { name: 'Show table' }).click();
  await expect(page.getByRole('columnheader', { name: 'Incoming', exact: true })).toBeVisible();
  await expect(page.locator('app-time-chart tbody tr').first()).toContainText('bit/s');
});

test('search finds connections of a port', async ({ page }) => {
  test.skip(!sendsTraffic, 'Needs test traffic.');
  await page.goto('/overview');
  const search = page.getByRole('textbox', { name: 'Find an IP address or port' });
  await search.fill('nonsense');
  await search.press('Enter');
  await expect(page.getByText('Enter a full IP address or a port number.')).toBeVisible();

  await search.fill('443');
  await search.press('Enter');
  await expect(page).toHaveURL(/connections\?port=443/);
  await expect(page.locator('table.data tbody tr').first()).toContainText(':443');
});

test('a security test runs and shows its result', async ({ page }) => {
  await page.goto('/security');
  await page.getByLabel('Test', { exact: true }).click();
  await page.getByRole('option', { name: 'Ping', exact: true }).click();
  await page.getByRole('button', { name: 'Start test' }).click();

  await expect(page.locator('.summary')).toContainText('4 of 4 pings were answered', { timeout: 20_000 });
  await expect(page.getByRole('link', { name: 'Download report' })).toBeVisible();
});

test('a public target needs proof of ownership', async ({ page }) => {
  const name = `Target ${Date.now()}`;
  await page.goto('/security');
  await page.getByLabel('Name', { exact: true }).fill(name);
  // An address, so this works without internet. Adding a target does not contact it.
  await page.getByLabel('Domain or IP address').fill('8.8.8.8');
  await page.getByRole('button', { name: 'Add target' }).click();

  await expect(page.getByRole('heading', { name: 'Prove that 8.8.8.8 is yours' })).toBeVisible();
  await expect(page.getByText('_netmgmt-challenge.8.8.8.8')).toBeVisible();

  page.on('dialog', (dialog) => void dialog.accept());
  const row = page.getByRole('row', { name });
  await row.getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
});

test('two-factor setup shows a code to scan', async ({ page }) => {
  await page.goto('/settings');
  await page.getByRole('button', { name: 'Set up two-factor sign-in' }).click();
  const image = page.getByAltText('QR code for the authenticator app');
  await expect(image).toBeVisible();
  expect(await image.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(100);
});

test('simulations react to input', async ({ page }) => {
  await page.goto('/simulation?topic=hash');
  await page.getByLabel('Text A', { exact: true }).fill('abc');
  await expect(page.getByLabel('Hash of text A')).toHaveText('ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad');

  await page.getByRole('link', { name: 'Passwords and brute force' }).click();
  await page.getByRole('button', { name: 'Start attack' }).first().click();
  await expect(page.getByText('Found "cat"')).toBeVisible();

  await page.getByRole('link', { name: 'Encryption and signatures' }).click();
  await page.getByRole('button', { name: 'Encrypt' }).click();
  await page.getByRole('button', { name: 'Decrypt' }).click();
  await expect(page.getByText('Decrypted: Meet me at 9')).toBeVisible();
  await page.getByRole('button', { name: 'Change one bit on the way' }).click();
  await page.getByRole('button', { name: 'Decrypt' }).click();
  await expect(page.getByText('Refused.')).toBeVisible();

  await page.getByRole('link', { name: 'Web attacks and phishing' }).click();
  await expect(page.getByText('Broken in: signed in as admin')).toBeVisible();
  await page.getByRole('switch', { name: 'Use parameters' }).click();
  await expect(page.getByText('Sign-in refused.')).toBeVisible();
});

test('dark colours stay after a reload', async ({ page }) => {
  await page.goto('/overview');
  await page.getByRole('button', { name: 'Use dark colours' }).click();
  await page.reload();
  await expect(page.getByRole('button', { name: 'Use light colours' })).toBeVisible();
  if (process.env['SCREENSHOTS'])
    for (const path of ['overview', 'live', 'security', 'simulation']) {
      await page.goto(`/${path}`);
      await page.waitForTimeout(1500);
      await page.screenshot({ path: `${process.env['SCREENSHOTS']}/${path}-dark.png` });
    }
});

test('a device can be added and deleted', async ({ page }) => {
  const name = `Test ${Date.now()}`;
  await page.goto('/devices');
  await page.getByLabel('Name', { exact: true }).fill(name);
  await page.getByLabel('IP address', { exact: true }).fill('not an address');
  await page.getByLabel('Type').fill('Server');
  await page.getByRole('button', { name: 'Add device' }).click();
  await expect(page.getByText('Enter a full IP address')).toBeVisible();

  await page.getByLabel('IP address', { exact: true }).fill(`127.0.${Date.now() % 250}.${1 + Math.floor(Math.random() * 250)}`);
  await page.getByRole('button', { name: 'Add device' }).click();
  const row = page.getByRole('row', { name });
  await expect(row).toBeVisible();

  page.on('dialog', (dialog) => void dialog.accept());
  await row.getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
});

test('the console starts capture and refuses other commands', async ({ page, request }) => {
  test.skip(!sendsTraffic, 'Needs test traffic.');
  await sendTraffic(request);
  await page.goto('/overview');
  await page.getByRole('button', { name: 'Capture console' }).click();
  const command = page.getByRole('textbox', { name: 'Command' });
  const output = page.getByRole('log', { name: 'Output' });

  await command.fill('ipconfig');
  await command.press('Enter');
  await expect(output).toContainText('Unknown command "ipconfig"');

  await command.fill('start 1 tcp port 443');
  await command.press('Enter');
  await expect(async () => {
    await sendTraffic(request);
    await expect(output).toContainText('Capturing on Test adapter, filter: tcp port 443.', { timeout: 1000 });
  }).toPass({ timeout: 15_000 });
});
