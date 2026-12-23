import { expect } from '@playwright/test';

import { test as adminTest } from '../../fixtures/auth';

// Covers the MODAL dialog interaction
// contract on the shadcn Dialog (src/components/ui/dialog.tsx, built on Radix
// Dialog). Unlike the always-open CREATE SHEETS covered by mobileSheetsDialogs.test.ts
// (modal={false}, NO onOpenChange — closed only via the form's Cancel or by
// navigating back), these dialogs open from a trigger and CAN be closed three
// ways:
//   - Escape (Radix Dialog Root closes on Escape unless onEscapeKeyDown is
//     prevented — always enabled for these dialogs);
//   - backdrop click (the Root is modal by default and these DialogContent
//     usages do NOT pass the custom `modal` prop, so onPointerDownOutside is
//     undefined and Radix's default outside-pointer-down close applies);
//   - an explicit footer action (Cancel).
//
// Catalog targets:
//   1.   UserRoleDialog (src/features/users/components/UserRoleDialog.tsx),
//        opened from a user row's "Open menu" -> "Change Role". Desktop-only
//        here (the mobile user-card grid opens the SAME dialog via its own
//        "Open menu" — structurally identical; the desktop table is the
//        primary target). Asserts the dialog reflects the SELECTED
//        user's username, then closes via Escape AND via its explicit "Cancel"
//        footer button. Read-only (never submits "Update Role").
//
//   2.   Settings "Unsaved Changes" guard (POTSettingsSheet.tsx) — covered by
//        the "settings Unsaved Changes dialog" test at the bottom of this file.
//        The v3-parity contract (restored after the shadcn v4 ui migration made
//        DialogContent render a close ✕ by default): NO ✕ close button
//        (showCloseButton={false}), a backdrop click does NOT close it
//        (onInteractOutside prevented), but Escape closes it — only the footer
//        actions (Keep Editing / Discard Changes / Save Changes) resolve the
//        pending navigation.
//
// The sign-up and forgot-password flows used to open as modal dialogs here; they
// are now inline panels that replace the login card (see
// auth/loginViewSwitch.test.ts).
//
// Parallel-safe: read-only (no mutations) across all 4 projects.

const isMobileProject = (testInfo: import('@playwright/test').TestInfo) =>
  testInfo.project.name.startsWith('mobile');

adminTest(
  'Change Role dialog opens from a user row menu; Escape and Cancel close it',
  async ({ page }, testInfo) => {
    adminTest.skip(
      isMobileProject(testInfo),
      'Desktop users table + row menu; mobile user cards open the same dialog via their own menu',
    );

    await page.goto('/users');

    // e2e_viewer is a canonical seed user; its row menu is available because
    // the acting user (e2e_admin) is not the row's user (self-row has no menu).
    const row = page.getByRole('row').filter({ hasText: 'e2e_viewer' });
    await expect(row).toBeVisible();

    const openDialog = async () => {
      await row.getByRole('button', { name: 'Open menu' }).click();
      await page
        .getByRole('menuitem', { name: 'Change Role', exact: true })
        .click();

      const dialog = page.getByRole('dialog');
      await expect(dialog).toBeVisible();
      return dialog;
    };

    // Open -> the dialog reflects the SELECTED user's username.
    const dialog = await openDialog();
    await expect(
      dialog.getByRole('heading', { name: 'Change Role', exact: true }),
    ).toBeVisible();
    await expect(
      dialog.getByText(/Update the role assignment for e2e_viewer/),
    ).toBeVisible();

    // Close via Escape.
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();

    // Reopen -> close via the explicit Cancel footer button.
    const reopenedDialog = await openDialog();
    await reopenedDialog
      .getByRole('button', { name: 'Cancel', exact: true })
      .click();
    await expect(reopenedDialog).toBeHidden();
  },
);

adminTest(
  'settings "Unsaved Changes" dialog: no ✕, backdrop click does not close, Escape closes',
  async ({ page }) => {
    // Deliberately never SAVES the dirty settings form — the guard is resolved
    // with Escape and the page is torn down, so no server mutation occurs and
    // this is safe on every project (unlike the chromium-only userSettings
    // tests that mutate the shared e2e_pwchange identity).
    await page.goto('/dashboard');

    // Open the user menu, then the POT Settings sheet.
    await page.getByRole('button', { name: 'e2e_admin' }).click();
    await page.getByRole('menuitem', { name: 'Settings' }).click();
    await expect(page.getByText('POT Settings', { exact: true })).toBeVisible();

    // Open "User Details" and dirty the Display Name field (no save).
    await page.getByRole('button', { name: /User Details/ }).click();
    const displayNameInput = page.getByLabel('Display Name', { exact: true });
    await expect(displayNameInput).toBeVisible();
    await displayNameInput.fill('unsaved-guard-check');

    // Attempting to close while dirty opens the Unsaved Changes guard dialog.
    await page
      .getByRole('button', { name: 'Close POT settings', exact: true })
      .click();
    const dialog = page.getByRole('dialog', {
      name: 'Unsaved Changes',
      exact: true,
    });
    await expect(dialog).toBeVisible();
    await expect(
      dialog.getByRole('heading', { name: 'Unsaved Changes', exact: true }),
    ).toBeVisible();

    // Contract 1 — forced-choice: no close ✕ (only the footer actions
    // Keep Editing / Discard Changes / Save Changes).
    await expect(
      dialog.getByRole('button', { name: 'Close', exact: true }),
    ).toHaveCount(0);
    await expect(
      dialog.getByRole('button', { name: 'Keep Editing', exact: true }),
    ).toBeVisible();
    await expect(
      dialog.getByRole('button', { name: 'Discard Changes', exact: true }),
    ).toBeVisible();

    // Contract 2 — a backdrop click does NOT dismiss it (v3 parity).
    await page
      .locator('[data-slot="dialog-overlay"]')
      .click({ position: { x: 5, y: 5 } });
    await expect(dialog).toBeVisible();

    // Contract 3 — Escape dismisses the guard (v3 parity), but the sheet stays
    // open on the dirty section (nothing was saved).
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await expect(page.getByText('POT Settings', { exact: true })).toBeVisible();
  },
);
