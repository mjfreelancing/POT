# User and Site Deletion PRD

**Status:** Complete
**Priority:** Medium
**Last Updated:** 2026-10-27
**Feature ID:** 0022
**Discovery:** complete
**Scope:** Three deletion actions, all confined to the caller's own site and identity. (1) A site administrator removes another user from their site. (2) A signed-in user removes their own account. (3) A site administrator deletes their whole site. Includes the safeguards that keep a site administrable, the safeguards that keep the platform operable, and the confirmation, authorisation and notification behaviour of all three actions. Cross-tenant operations by a platform administrator are out of scope and are addressed by PRD-0027.

## Problem Statement

There is no supported way to remove a user, and no supported way to retire a site.

A site administrator can disable a user, but disabling is reversible and keeps the account. There is no permanent option, and no way to clear an invitation that was never accepted or an account that is no longer wanted.

A site can also never be closed. Every self-service signup creates a site, and the only current way to remove one — or one of its users — is hand-written database work that must remove dependent records first. That work is error-prone and is not available to the product's own administrators.

At the same time, both operations are dangerous in a way that disabling is not. Removing the wrong account can leave a site with nobody able to administer it, and removing a platform operator can leave the platform with nobody able to operate it. Deleting a site destroys other people's accounts and a tenant's entire financial history. The feature therefore needs explicit safeguards, explicit confirmation, and a clear statement of what is and is not recoverable.

## Actors and Authority

| Actor                  | Definition                                                                                                                  |
| ---------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| Site administrator     | A user holding the `Admin` role in their own site. Only enabled users can sign in, so in practice an enabled administrator. |
| Signed-in user         | Any authenticated user, whatever their role.                                                                                |
| Platform administrator | An account identified by deployment configuration, not by a role in the database.                                           |

| Action              | Who may perform it                                 | What is destroyed                                                      |
| ------------------- | -------------------------------------------------- | ---------------------------------------------------------------------- |
| Remove another user | A site administrator, for a user in their own site | That user's account and everything that identifies them                |
| Remove own account  | The user themselves                                | Their own account, and everything that identifies them                 |
| Delete site         | A site administrator, for their own site           | Every user, session, account, expense, income and setting of that site |

A platform administrator has no additional authority in this feature. Every action here is limited to the caller's own site and identity.

## Terms

- **Enabled administrator** — a user in a site holding the `Admin` role whose status is enabled. Only enabled administrators count anywhere in this document. Disabled, pending and never-activated administrators do not count.
- **Live platform administrator** — a configured platform administrator identifier that belongs to an enabled user. Configured identifiers that do not belong to an enabled user do not count.

## Functional Requirements

### A. A site must always remain administrable

- **A1.** Every site must always retain at least one enabled administrator.
- **A2.** The rule in A1 applies to every path that could remove the last enabled administrator: removing the user, disabling the user, and taking away the `Admin` role.
- **A3.** Only enabled accounts count towards A1. A disabled, pending or never-activated administrator does not satisfy the rule.
- **A4.** A user cannot perform an action on themselves that would breach A1. This covers removing their own account and disabling their own account, but not deleting the whole site (E2).
- **A5.** A site must never be left in existence with no users. Removing the last user is refused; deleting the site removes the site itself and is the permitted alternative.
- **A6.** When an action is refused under A1–A5, the caller is told plainly why, and what they can do instead: promote or enable another administrator first, or — where the caller is the site's only user — delete the whole site.

### B. The platform must remain operable

- **B1.** A configured platform administrator may be removed or disabled only while at least one other live platform administrator exists.
- **B2.** Removing or disabling the last live platform administrator is refused. This includes the last platform administrator attempting to remove or disable themselves.
- **B3.** To remove the last live platform administrator, an operator must first remove them from deployment configuration and redeploy; the account can then be removed through the normal actions in this document.
- **B4.** A platform administrator's site roles are not restricted by these rules. The safeguards in B1–B3 concern the account itself and its enabled state.

### C. Removing another user from the same site

- **C1.** Only a site administrator may remove another user, and only a user who belongs to the same site.
- **C2.** A site administrator may remove another administrator. Only the last enabled administrator is protected (A1).
- **C3.** A user may not be removed through this action from outside the caller's site. A user identifier that belongs to another site is treated as not found; the response must not reveal that the user exists.
- **C4.** A user cannot remove themselves through this action. Self-removal is the separate action in section D.
- **C5.** A user may be removed whatever their status: enabled, disabled, or invited but never activated.
- **C6.** Removing a user leaves the site's accounts, expenses and incomes untouched. They belong to the site and remain visible to its remaining users.
- **C7.** Removal is permanent. There is no archive, recycle bin or restore; disabling remains the reversible alternative.
- **C8.** Once a user is removed, the same username may be used again to sign up. No residual record may prevent that signup or interfere with it.
- **C9.** Before the removal is performed, the administrator types the target's username and enters their own current password.
- **C10.** If the password is wrong, the administrator is told it is invalid, inside the same confirmation, without being signed out.
- **C11.** Repeated wrong-password attempts are not limited by this feature. Existing platform-wide protections still apply.
- **C12.** After a successful removal, the removed user's next request is rejected and they land on the login page.
- **C13.** After a successful removal, email notifications are sent to every enabled administrator of the site — including the administrator who performed the removal — and to the removed user's email address.
- **C14.** Notifications are sent only after the removal has succeeded. A notification that cannot be delivered does not undo, block or fail the removal.

### D. Removing your own account

- **D1.** Any signed-in user, whatever their role, may remove their own account.
- **D2.** The action is offered in the user's settings, as a separate block below the settings sections. It is not part of any editable form, so it never interacts with unsaved changes.
- **D3.** The action is refused when the caller is the site's last enabled administrator (A1) or the last live platform administrator (B2).
- **D4.** Before the removal is performed, the user types their own username and enters their own current password.
- **D5.** A wrong password is reported inside the confirmation, without signing the user out (C10).
- **D6.** After a successful removal the user is signed out on this device and returned to the login page with a brief message.
- **D7.** After a successful removal, email notifications are sent to the remaining enabled administrators of the site and to the departing user's email address, as confirmation.

### E. Deleting a whole site

- **E1.** Only an enabled administrator of the site may delete that site. Deleting a site from outside its own administration is out of scope.
- **E2.** A site may be deleted by its only enabled administrator. The restriction in A4 does not apply here; that administrator's own account is removed as part of the site.
- **E3.** Deleting a site is refused when the site contains the last live platform administrator (B2). The site becomes deletable once that administrator is removed from deployment configuration and redeployed (B3).
- **E4.** Deleting a site removes every user, every session, every account, every expense, every income and every setting belonging to that site. Nothing is retained.
- **E5.** Deletion is immediate. There is no grace period, cancellation window or recovery period.
- **E6.** No backup or export is offered as part of the action, and the confirmation states plainly that no backup is taken.
- **E7.** No record counts or summaries are shown before confirming.
- **E8.** Before the deletion is performed, the administrator types the site name, types their own username and enters their own current password.
- **E9.** A wrong password is reported inside the confirmation, without signing the administrator out (C10).
- **E10.** After a successful deletion, every user of that site has their next request rejected, and the administrator who performed the action is returned to the login page with a brief message.
- **E11.** After a successful deletion, email notifications are sent to every enabled administrator of the deleted site, including the administrator who performed the deletion.

### F. Concurrency and record keeping

- **F1.** If two administrators remove the same user at the same moment, the second action reports that the user was not found, and a repeat of a completed removal reports the same. A repeat site deletion is refused before it reaches the deletion: the site and its users are gone, so the request cannot be authenticated.
- **F2.** If a user is signing up or resetting their password at the same moment they are removed, the removal wins. Requests that follow it report that the user was not found.
- **F3.** Each removal and deletion is logged server-side. No durable, queryable audit record is created.
- **F4.** Removal is one user at a time. Bulk removal and "remove all disabled users" are not provided.
- **F5.** No removed data is retained for any period beyond the removal itself.

## Requirement Coverage

Where each requirement is met, so a reader can go from the statement to the test that holds it. Server
paths are relative to `Source/Server/`; client paths to `Source/Client/pot-react/`.

| Requirement | Verified by                                                                                                                                                                                                                                                                                                                                                                         |
| ----------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| A1          | `DeleteUserFixture.Should_Refuse_Removing_The_Sites_Only_Enabled_Administrator`; `SiteAdministrabilityFixture` refusing to disable the last enabled administrator and to take away their `Admin` role; `DeleteAccountFixture.Should_Refuse_The_Sites_Only_Enabled_Administrator`                                                                                                    |
| A2          | The same three paths, one fixture each: removal by another administrator, disabling yourself, and removing your own `Admin` role in `SiteAdministrabilityFixture`                                                                                                                                                                                                                   |
| A3          | `DeleteUserFixture.Should_Refuse_Removing_The_Only_Enabled_Administrator_When_The_Other_Administrator_Is_Disabled`                                                                                                                                                                                                                                                                  |
| A4          | `DeleteUserFixture.Should_Refuse_Deleting_Yourself_From_The_User_List`; `SiteAdministrabilityFixture.Should_Refuse_Disabling_Yourself_As_The_Sites_Only_Enabled_Administrator`; `DeleteAccountFixture.Should_Refuse_The_Sites_Only_Enabled_Administrator`. The site-deletion exception is `DeleteSiteFixture.Should_Remove_The_Site_And_Its_Users_And_Leave_Another_Site_Untouched` |
| A5          | `DeleteUserFixture.Should_Refuse_Removing_The_Sites_Only_Enabled_Administrator` — the last user is necessarily that site's only enabled administrator, so the one refusal covers both rules                                                                                                                                                                                         |
| A6          | The refusal message is asserted verbatim in `DeleteUserFixture`, `DeleteAccountFixture` and `DeleteSiteFixture`: "This is the site's only enabled administrator. Promote or enable another administrator first."                                                                                                                                                                    |
| B1          | `DeleteUserFixture.Should_Allow_Removing_A_Platform_Administrator_When_Another_Remains`                                                                                                                                                                                                                                                                                             |
| B2          | `DeleteUserFixture.Should_Refuse_Removing_The_Last_Enabled_Platform_Administrator`; `DeleteAccountFixture.Should_Refuse_The_Last_Enabled_Platform_Administrator`                                                                                                                                                                                                                    |
| B3          | `DeletionSweepFixture.Should_Count_Only_Enabled_Platform_Administrators` — a configured identifier that does not belong to an enabled user does not count, so removing it from configuration and redeploying is what makes the account removable                                                                                                                                    |
| B4          | `SiteAdministrabilityFixture.Should_Allow_Removing_The_Admin_Role_From_A_Platform_Administrator`                                                                                                                                                                                                                                                                                    |
| C1          | `DeleteUserFixture.Should_Reject_An_Anonymous_Request`, `Should_Reject_A_Caller_Without_The_User_Management_Permission` and `Should_Return_Not_Found_For_A_User_In_Another_Site`; `UserActions.test.tsx` hides the action without the permission                                                                                                                                    |
| C2          | `UserDeleteChecker` applies no rule to the target's role — its administrator rule is the last enabled one, refused by `Should_Refuse_Removing_The_Sites_Only_Enabled_Administrator`. No fixture removes a second administrator as a positive case                                                                                                                                   |
| C3          | `DeleteUserFixture.Should_Return_Not_Found_For_A_User_In_Another_Site`                                                                                                                                                                                                                                                                                                              |
| C4          | `DeleteUserFixture.Should_Refuse_Deleting_Yourself_From_The_User_List`; `UserActions.test.tsx` "hides the action menu for the current user"                                                                                                                                                                                                                                         |
| C5          | `DeleteUserFixture.Should_Remove_The_User_And_Reject_Their_Access_Token`, `Should_Remove_A_Disabled_User` and `Should_Remove_A_Pending_User_Who_Never_Activated`                                                                                                                                                                                                                    |
| C6          | `DeleteUserFixture.Should_Leave_The_Sites_Accounts_Expenses_And_Incomes_In_Place`                                                                                                                                                                                                                                                                                                   |
| C7          | `DeletionSweepFixture.Should_Remove_A_User_With_Sessions_And_One_Time_Codes` deletes the rows outright; no archive table, restore endpoint or client action exists                                                                                                                                                                                                                  |
| C8          | `DeleteUserFixture.Should_Allow_The_Same_Username_To_Be_Invited_Again_After_Removal`                                                                                                                                                                                                                                                                                                |
| C9          | `DeleteUserFixture.Should_Reject_A_Request_Without_A_Password`, with the confirmation's own tests in `tests/features/userSettings/delete`                                                                                                                                                                                                                                           |
| C10         | `DeleteUserFixture.Should_Refuse_A_Wrong_Password_Without_Removing_The_User`; `DeleteAccountAction.test.tsx` "keeps the confirmation open with the refusal and stays signed in"                                                                                                                                                                                                     |
| C11         | `DeleteUserFixture.Should_Report_Every_Repeated_Wrong_Password_As_Invalid`                                                                                                                                                                                                                                                                                                          |
| C12         | `DeleteUserFixture.Should_Remove_The_User_And_Reject_Their_Access_Token`                                                                                                                                                                                                                                                                                                            |
| C13         | `DeleteUserServiceFixture.Should_Notify_The_Deleted_User_And_Every_Enabled_Administrator`, with its recipient-naming cases                                                                                                                                                                                                                                                          |
| C14         | `DeleteUserServiceFixture.Should_Still_Succeed_When_A_Notification_Cannot_Be_Submitted`                                                                                                                                                                                                                                                                                             |
| D1          | `DeleteAccountFixture.Should_Allow_A_Viewer_To_Delete_Their_Own_Account` and `Should_Allow_An_Administrator_To_Delete_Their_Own_Account_When_A_Peer_Remains`                                                                                                                                                                                                                        |
| D2          | `DangerZone.test.tsx` "keeps its actions collapsed until the zone is opened" and "lists the account action first for a user who cannot manage the site"                                                                                                                                                                                                                             |
| D3          | `DeleteAccountFixture.Should_Refuse_The_Sites_Only_Enabled_Administrator` and `Should_Refuse_The_Last_Enabled_Platform_Administrator`; `AccountDeleteCheckerFixture` proves which refusal is reported when both apply                                                                                                                                                               |
| D4          | `DeleteAccountFixture.Should_Reject_A_Request_Without_The_Confirmation_Values` and `Should_Refuse_A_Username_That_Does_Not_Match`; `DeleteAccountAction.test.tsx` "enables the confirmation only once the username and password are typed"                                                                                                                                          |
| D5          | `DeleteAccountFixture.Should_Refuse_A_Wrong_Password`; `DeleteAccountAction.test.tsx` keeps the confirmation open and the user signed in                                                                                                                                                                                                                                            |
| D6          | `DeleteAccountFixture.Should_Remove_The_Callers_Account_And_Clear_The_Refresh_Cookie`; `e2e/tests/settings/accountDeletion.test.ts`                                                                                                                                                                                                                                                 |
| D7          | `DeleteOwnAccountServiceFixture.Should_Notify_The_Caller_And_The_Remaining_Administrators`, `Should_Not_Notify_The_Caller_Twice_When_They_Are_Also_An_Administrator` and `Should_Address_The_Callers_Copy_To_Them_As_A_Requested_Deletion`                                                                                                                                          |
| E1          | `DeleteSiteFixture.Should_Reject_An_Anonymous_Request` and `Should_Reject_A_Caller_Without_The_Site_Management_Permission`                                                                                                                                                                                                                                                          |
| E2          | `DeleteSiteFixture.Should_Remove_The_Site_And_Its_Users_And_Leave_Another_Site_Untouched` — the acting administrator's own account goes with the site                                                                                                                                                                                                                               |
| E3          | `DeleteSiteFixture.Should_Refuse_A_Site_Holding_The_Last_Enabled_Platform_Administrator` and `Should_Allow_Deleting_A_Site_When_The_Platform_Administrator_Is_Elsewhere`                                                                                                                                                                                                            |
| E4          | `DeletionSweepFixture.Should_Remove_A_Site_With_Every_Dependent_Record`; `DeleteSiteFixture.Should_Remove_The_Site_And_Its_Users_And_Leave_Another_Site_Untouched`                                                                                                                                                                                                                  |
| E5          | No test — immediacy is the absence of a grace period, a cancellation or a recovery endpoint, and there is none of each                                                                                                                                                                                                                                                              |
| E6          | `DeleteSiteAction.test.tsx` "states that no backup is taken and offers no backup or export"                                                                                                                                                                                                                                                                                         |
| E7          | `DeleteSiteAction.test.tsx` "shows no record counts before confirming"                                                                                                                                                                                                                                                                                                              |
| E8          | `DeleteSiteFixture.Should_Refuse_A_Site_Name_That_Does_Not_Match`, `Should_Refuse_A_Username_That_Does_Not_Match` and `Should_Reject_A_Request_Without_The_Confirmation_Values`; `DeleteSiteAction.test.tsx` "enables the confirmation only once the site name, username and password all match"                                                                                    |
| E9          | `DeleteSiteFixture.Should_Refuse_A_Wrong_Password`; `DeleteSiteAction.test.tsx` keeps the confirmation open with the refusal                                                                                                                                                                                                                                                        |
| E10         | `DeleteSiteFixture.Should_Remove_The_Site_And_Its_Users_And_Leave_Another_Site_Untouched` rejects both the caller's and a colleague's next request; `e2e/tests/settings/siteDeletion.test.ts`                                                                                                                                                                                       |
| E11         | `DeleteSiteServiceFixture.Should_Notify_Every_Enabled_Administrator_Of_The_Site`                                                                                                                                                                                                                                                                                                    |
| F1          | `DeleteUserFixture.Should_Report_Not_Found_When_The_User_Is_Deleted_Twice`; `DeleteSiteFixture.Should_Reject_A_Repeat_Deletion_Because_The_Callers_Session_Is_Gone`                                                                                                                                                                                                                 |
| F2          | `DeletionSweepFixture.Should_Remove_A_User_With_Sessions_And_One_Time_Codes` removes a code issued before the removal. No test interleaves two requests inside one transaction; the ordering is the accepted limitation recorded in Known Risks                                                                                                                                     |
| F3          | `DeleteUserFixture.Should_Log_The_Removal_Server_Side`, `DeleteAccountFixture.Should_Log_The_Deletion_Server_Side` and `DeleteSiteFixture.Should_Log_The_Deletion_Server_Side`                                                                                                                                                                                                      |
| F4          | No test — the API exposes no bulk operation, and `UserActions.test.tsx` offers one action per row                                                                                                                                                                                                                                                                                   |
| F5          | `DeletionSweepFixture` deletes every dependent row in the same transaction; nothing reads a removed row afterwards                                                                                                                                                                                                                                                                  |

A row that says "No test" is a requirement nothing asserts. It is kept rather than hidden so a reviewer can
see which behaviour is held only by the design.
## Out of Scope

- Cross-tenant operations performed by a platform administrator: deleting a user in another site, deleting another site, and promoting an administrator in another site. These are specified and delivered by PRD-0027 (platform administration).
- Operator assistance for a site that has lost its administrators, including inviting a user into that site on the operator's behalf. This is specified and delivered by PRD-0027 (platform administration).
- Any override of the last-administrator rule by a platform administrator. This is addressed by PRD-0027 (platform administration).
- Bulk removal.
- Soft delete, archiving, anonymisation or a permanent "disabled" state.
- A durable audit history, export or retention period.
- A backup, export or summary step before deleting a site.
- Password re-entry limits specific to these actions.
- Notifying users of a site when another user is removed, beyond the recipients listed in C13.
- **Proactive UI indication of refusal reasons.** It would be preferred if the Users list and the settings blocks showed up front that a user or site cannot be removed, or that an account cannot be disabled, based on the platform administrator and last-administrator rules. This is not required here: the server refuses the action and returns an actionable message, which is sufficient for now. A pre-emptive indicator is separate future work.

The items above that name PRD-0027 are specified and delivered there. The rest are separate future work, outside both this document and PRD-0027.

## Known Risks and Accepted Limitations

- **Mutual removal.** If two administrators remove each other at the same moment, each check can pass before either removal completes, leaving the site with no users. The likelihood is considered extremely low. No additional complexity is added for it here; a future capability for a platform administrator to add or promote a user in the site is the intended remedy, specified by PRD-0027.
- **Notification delivery.** Notifications are best effort. A delivery failure is visible in logs but is not reported to the administrator and does not affect the removal.
- **Stale configuration.** A configured platform administrator identifier that does not belong to an enabled user is ignored when counting live platform administrators (see Terms). Configuration hygiene is an operator responsibility.
- **Orphaned site.** When the only enabled administrator of a site is also the last live platform administrator, that site cannot be deleted until the administrator is removed from deployment configuration and redeployed (E3, B3). Removing the configuration entry restores the administrator's ability to delete the site. Where the administrator is unavailable, the site can only be resolved by the platform administration feature specified by PRD-0027, which can add a user to the site or delete it on the operator's behalf.
- **Relaxed platform protection.** B1 allows a platform administrator to be disabled or removed when another live platform administrator exists. This replaces the current behaviour, where a configured platform administrator can never be disabled.
- **Refusals are discovered on submission.** The client does not predict whether an action will be refused. A user who cannot be removed, or a site that cannot be deleted, is only learned when the server refuses the request, and the caller then reads the message. The refusal is authoritative and actionable, so the experience is correct but reactive; a pre-emptive indicator is recorded in Out of Scope.
- **The signup and password-reset race with a removal.** A one-time code issued for a username is removed with the user, so a signup or reset already in flight cannot complete after the removal. Two requests that interleave inside the same transaction are not serialised against each other; the removal wins by ordering rather than by locking.
- **The browser specs for self-deletion and site deletion consume seeded identities.** Each destroys the account or site it is signed in with, so the E2E database must be reseeded after a run. Both run on one project only, with retries disabled, and fail with a reseed instruction when the identity is missing.

## Assumptions

- Every site is created with an enabled administrator, and that administrator cannot be disabled or removed. A site with no enabled administrator therefore cannot arise through the product.
- Only enabled users can authenticate, so only enabled users can reach any of these actions.
- The product already delivers email, so the notifications above reuse that mechanism with new message content.

## Decisions Carried Into This Document

| Decision                                          | Resolution                                                           | ADR                                                                                          |
| ------------------------------------------------- | -------------------------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| Removal type                                      | Permanent hard delete; disabling remains the reversible alternative  | [ADR-0008](../adr/ADR-0008-cascades-are-restricted-and-deletion-is-an-explicit-ordered-sweep.md) |
| Financial data on user removal                    | Belongs to the site and stays                                        | —                                                                                            |
| Username after removal                            | Reusable immediately                                                 | —                                                                                            |
| Removable account states                          | Enabled, disabled and never-activated                                | —                                                                                            |
| Last remaining user                               | Never removable                                                      | —                                                                                            |
| Last enabled administrator                        | Protected against removal, disabling and role removal                | —                                                                                            |
| Administrator removing an administrator           | Allowed; only the last enabled one is protected                      | —                                                                                            |
| Self-removal                                      | Any signed-in user, subject to the administrator safeguards          | —                                                                                            |
| Site deletion                                     | In scope; only by the site's own enabled administrator               | —                                                                                            |
| Lone administrator deleting the site              | Allowed; their own account is removed with the site                  | —                                                                                            |
| Site holding the last live platform administrator | Not deletable until that administrator is removed from configuration | —                                                                                            |
| Site deletion recoverability                      | Immediate; no backup, no grace period, no counts                     | —                                                                                            |
| Confirmation                                      | Target name plus the actor's current password                        | —                                                                                            |
| Wrong password                                    | Reported in place; the actor stays signed in                         | —                                                                                            |
| Notification channel                              | Email, with new message content                                      | —                                                                                            |
| Audit                                             | Server log only                                                      | —                                                                                            |
| Bulk removal                                      | Not provided                                                         | —                                                                                            |
| Retention                                         | None                                                                 | —                                                                                            |

## Manual Test Plan

The automated suites are the gate for every requirement in this document, and each one runs on every change:

- **The deletion rules and the endpoints that enforce them** — `DeleteUserFixture`, `DeleteAccountFixture`, `DeleteSiteFixture` and `SiteAdministrabilityFixture` in `Pot.AspNetCore.Integration.Tests`, backed by each application-layer checker's own fixture.
- **The data layer** — the user and site sweeps, their dependent counts, and the one-time codes they remove, against a real database.
- **The client** — the danger zone, the shared destructive confirmation, and the Users list menus, in `tests/features/userSettings/delete` and `tests/features/users`.
- **The browser journeys** — `e2e/tests/users/userDeletion.test.ts`, `e2e/tests/settings/accountDeletion.test.ts` and `e2e/tests/settings/siteDeletion.test.ts`.

Two checks stay with a person, because no suite reaches them: how a confirmation feels in a small viewport, and whether a message arrives in a real inbox. The scenarios this section used to carry — every refusal, every removable account state, the platform-administrator permutations, session teardown and the confirmation copy — are asserted by the suites above, so they were replaced rather than kept as a parallel checklist.

### G1 — Destructive confirmations on a phone width

1. Start the stack with the Docker task `docker-start-client-server`.
2. Sign in as an administrator and open each of the three confirmations: Delete User… on the Users list, the delete block in Settings, and Delete this site.
3. At a phone width, and again in a short landscape viewport, check each one: the initial focus, that the destructive action starts disabled, that a mismatched value keeps it disabled, and that both actions disable while the request runs.

Expected: Cancel holds the focus when the dialog opens; the destructive action enables only once every value matches; the content scrolls instead of clipping in a short viewport; the backdrop does not dismiss.

### G2 — An invitation reaches a real inbox

1. Point the server at a mail sink you can read, and invite a throwaway user whose address you control.
2. Read the message, then sign in as that user with the password it carries.

Expected: the message arrives, names the site and the administrator who sent the invitation, and the temporary password it carries signs the invited user in.

### Results

| ID  | Check                                      | Result | Notes |
| --- | ------------------------------------------ | ------ | ----- |
| G1  | Destructive confirmations on a phone width | Pass   |       |
| G2  | An invitation reaches a real inbox         | Pass   |       |
