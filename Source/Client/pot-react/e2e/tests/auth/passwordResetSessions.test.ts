import { expect, test } from '@playwright/test';

import {
  authHeaders,
  collectApiFailures,
  createE2eRequestContext,
} from '../../helpers/api';
import { listExistingUsernames } from '../../helpers/databaseSeed';
import {
  oneTimeCode,
  temporaryPassword,
  waitForMessage,
} from '../../helpers/mail';
import { provisionInvitedViewer } from '../../helpers/provisioning';
import { adminCredentials, viewerCredentials } from '../../helpers/secrets';

// Covers the journey that proves a password reset ends every other session: the identity is provisioned for the
// run, signed in on two devices, signed out deliberately on one (no message), reset from there (the confirmation
// says other devices were signed out), and the other device lands on the sign-in screen with the generic message.

// The journey provisions an identity, signs it in on two devices, completes a reset round-trip and then cleans
// the identity up, so it runs longer than the 60s matrix budget that is tuned for single-session specs.
test.setTimeout(120_000);

test('resetting a password signs every other device out', async ({
  browser,
  playwright,
}) => {
  const account = await provisionInvitedViewer(playwright, 'pw-reset');

  // A second sign-in of the same identity gives the journey its second cookie jar.
  const secondRequest = await createE2eRequestContext(playwright);
  const secondLogin = await secondRequest.post('/api/auth/login', {
    data: { username: account.username, password: account.password },
  });
  expect(secondLogin.ok()).toBeTruthy();
  const secondStorageState = await secondRequest.storageState();
  await secondRequest.dispose();

  const firstContext = await browser.newContext({
    storageState: account.storageState,
  });
  const secondContext = await browser.newContext({
    storageState: secondStorageState,
  });

  const firstPage = await firstContext.newPage();
  const secondPage = await secondContext.newPage();

  const firstFailures = collectApiFailures(
    firstPage,
    failure => failure.url.includes('/auth/refresh') && failure.status === 401,
  );
  const secondFailures = collectApiFailures(secondPage);

  // First device: signed in.
  await firstPage.goto('/dashboard');
  await expect(firstPage).toHaveURL(/\/dashboard$/);

  // Second device: a deliberate sign-out shows no message.
  await secondPage.goto('/logout');
  await expect(secondPage).toHaveURL(/\/login$/);
  await expect(secondPage.getByRole('status')).toHaveCount(0);

  // Second device: reset the password.
  await secondPage
    .getByRole('button', { name: 'Forgot your password?' })
    .click();

  const resetDialog = secondPage.getByRole('dialog');
  await expect(resetDialog).toBeVisible();

  await resetDialog.getByLabel('Username').fill(account.username);
  await resetDialog.getByRole('button', { name: 'Send Reset Code' }).click();

  await expect(resetDialog.getByText('Enter Verification Code')).toBeVisible();

  const message = await waitForMessage({
    to: account.email,
    subjectContains: 'Change Password',
  });
  const verificationCode = oneTimeCode(message);
  const tempPassword = temporaryPassword(message);

  await resetDialog
    .locator('input[data-input-otp]:not([disabled])')
    .pressSequentially(verificationCode);

  await resetDialog.getByRole('button', { name: 'Verify Code' }).click();

  await expect(
    resetDialog.getByText(
      /Any other device signed in to your account has been signed out/,
    ),
  ).toBeVisible();

  // First device: its session was ended by the reset, so a reload lands on sign-in with the generic message.
  await firstPage.goto('/dashboard');
  await expect(firstPage).toHaveURL(/\/login$/);
  await expect(firstPage.getByRole('status')).toHaveText(
    'Your session ended. Sign in again to continue.',
  );

  expect(firstFailures).toHaveLength(0);
  expect(secondFailures).toHaveLength(0);

  await firstContext.close();
  await secondContext.close();

  // Clean up the provisioned identity with the credential the reset created.
  const cleanupRequest = await createE2eRequestContext(playwright);
  const cleanupLogin = await cleanupRequest.post('/api/auth/login', {
    data: { username: account.username, password: tempPassword },
  });

  expect(cleanupLogin.ok()).toBeTruthy();

  const cleanupBody = (await cleanupLogin.json()) as { accessToken?: string };

  expect(cleanupBody.accessToken).toBeDefined();

  const deleteResponse = await cleanupRequest.delete('/api/me', {
    headers: authHeaders(cleanupBody.accessToken!),
    data: { username: account.username, password: tempPassword },
  });

  expect(deleteResponse.ok()).toBeTruthy();

  await cleanupRequest.dispose();

  // The seeded identities are untouched.
  const seededUsernames = await listExistingUsernames([
    adminCredentials.username,
    viewerCredentials.username,
  ]);

  expect(seededUsernames.slice().sort()).toEqual(
    [adminCredentials.username, viewerCredentials.username].sort(),
  );
});
