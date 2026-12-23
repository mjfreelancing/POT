import { type Browser, expect, test as baseTest } from '@playwright/test';

import { collectApiFailures } from '../../helpers/api';

// Covers the login card's in-place view switch. "Sign up" and "Forgot your
// password?" replace the login card with their panel (no modal dialog), and
// "Back to login" returns to the login card. Uses a truly unauthenticated
// context with no data dependencies, so it is parallel-safe.

async function createLoginPage(browser: Browser) {
  const context = await browser.newContext({
    storageState: { cookies: [], origins: [] },
  });
  const page = await context.newPage();
  const apiFailures = collectApiFailures(page);
  await page.goto('/login');
  return { page, apiFailures };
}

baseTest(
  'Sign up replaces the login card and Back to login returns',
  async ({ browser }) => {
    const { page, apiFailures } = await createLoginPage(browser);
    try {
      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toBeVisible();

      await page.getByRole('button', { name: 'Sign up', exact: true }).click();

      await expect(
        page.getByText('Create Account', { exact: true }),
      ).toBeVisible();
      await expect(
        page.getByText('Enter your username and email to get started.', {
          exact: true,
        }),
      ).toBeVisible();
      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toHaveCount(0);
      await expect(page.getByRole('dialog')).toHaveCount(0);

      await page
        .getByRole('button', { name: 'Back to login', exact: true })
        .click();

      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toBeVisible();

      expect(apiFailures).toEqual([]);
    } finally {
      await page.context().close();
    }
  },
);

baseTest(
  'Forgot your password? replaces the login card and Back to login returns',
  async ({ browser }) => {
    const { page, apiFailures } = await createLoginPage(browser);
    try {
      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toBeVisible();

      await page
        .getByRole('button', { name: 'Forgot your password?' })
        .click();

      await expect(
        page.getByText('Reset Password', { exact: true }),
      ).toBeVisible();
      await expect(
        page.getByText(
          'Enter your username to receive a password-reset link',
          { exact: true },
        ),
      ).toBeVisible();
      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toHaveCount(0);
      await expect(page.getByRole('dialog')).toHaveCount(0);

      await page
        .getByRole('button', { name: 'Back to login', exact: true })
        .click();

      await expect(
        page.getByText('Login to your account', { exact: true }),
      ).toBeVisible();

      expect(apiFailures).toEqual([]);
    } finally {
      await page.context().close();
    }
  },
);
