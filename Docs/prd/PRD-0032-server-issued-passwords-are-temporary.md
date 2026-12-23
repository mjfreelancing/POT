# Server-issued passwords are temporary PRD

**Status:** In Progress
**Priority:** High
**Last Updated:** 2026-12-21
**Feature ID:** 0032
**Discovery:** complete
**Scope:** Every path that today mails a server-generated password — sign-up, password reset, invitation
and a re-sent invitation — instead sends a single-use link whose use ends with the person choosing their
own password; no email contains a password. Reset and sign-up links live fifteen minutes and invitation
links seven days. An invitation that is never used expires into a visible `Expired` state an administrator
can re-invite or delete, and the invited person and an administrator are both told. The self-sign-up
approval gate is unchanged. Out of scope: an administrator forcing a password change on any user, and
ending sessions when a password is set, which stays with the delivered session work this document depends
on rather than repeats.

## Problem Statement

POT creates a password for a person, mails it in plain text, and then treats it as the password that person
chose. It happens on four paths — a password reset, a completed sign-up, an invitation and a re-sent
invitation — and the result is the same each time: the account's stored credential is a string that exists
in a mailbox, with no expiry and no obligation to change it.

The risk is not that the mail was intercepted in transit. It is that the password never stops being usable.
Anyone who later reads that mailbox — the recipient, a shared inbox, a forwarding rule, an archive, a
backup, whoever inherits the address — reads a working password, however long ago the mail arrived. Because
nothing marks the credential as temporary, its holder need never choose one of their own, and a system
cannot tell the two apart.

Invitations sharpen this. An administrator types the address by hand, so the password reaches a mailbox that
may belong to somebody else; the first sign-in enables the account, so no approval intervenes (`Pending` is
auto-enabled on login); and if the invitation is never used it remains a working credential for as long as
the record exists. Re-sending invalidates the previous password but starts the same clock again.

The asymmetry is worth naming, because it makes this a defect rather than a preference. POT already treats
every password write — the signed-in change, reset completion, invitation, re-sent invitation and sign-up
completion — as an event that ends the user's sessions and moves their token version. What it still does
not treat as an event is the hand-out itself: nothing records that the password was issued rather than
chosen, and nothing obliges the recipient to replace it.

The answer reached in discovery is to stop issuing the password at all. Each flow mails a single-use link
instead, and using it is what sets the person's own password. The defect — a server-issued string that never
stops working — is removed rather than marked.

## Actors and Authority

| Actor | Definition |
| ----- | ---------- |
| Person claiming a credential | The recipient of a sign-up, password reset or invitation link, able to receive mail at the address they gave or were given |
| Inviting administrator | A site administrator who invites a person and may re-send or delete an invitation |
| Platform administrator | The administrator who approves a completed self-sign-up before the account can sign in |

| Action | Who may perform it | What it affects |
| ------ | ------------------ | --------------- |
| Request a sign-up or a password reset | The person, at the account's address | A single link issued for them |
| Set the password through a link | Whoever holds the live link | The account's password, and the account's status and sessions as the flow decides |
| Invite, re-send, re-invite or delete an invitation | The inviting administrator | The invitation's link and the invited account |
| Approve a completed sign-up | The platform administrator | Whether the account may sign in |

No one may force a password change on another user; that capability is out of scope.

## Terms

- **Link** — the single-use URL carried in a sign-up, reset or invitation email. Using it is the only way
  to set the account's password.
- **Expired** — the user status an invitation reaches when it is not used within its lifetime. It is
  time-based and implicit, distinct from `Disabled`, which is an explicit act.

## Functional Requirements

### A. The temporary credential

- **A1.** On every path that today mails a server-generated password — sign-up, password reset, invitation
  and re-sent invitation — the email carries a single-use link and no password.
- **A2.** A link works once, and only for the person and purpose it was issued for; a used, expired or
  mismatched link is refused.
- **A3.** A refused link shows that it is no longer valid and how to get another, worded per flow: an
  invitation says to ask the person who invited them to send another, and sign-up and reset say to request
  a new link.
- **A4.** A reset or sign-up link lives fifteen minutes; an invitation link lives seven days.
- **A5.** Re-sending an invitation issues a fresh seven-day link and the previous link stops working.
- **A6.** A link's token is a cryptographically secure random value of at least 128 bits of entropy,
  rendered in a URL-safe form, so guessing it is not a practical attack.
- **A7.** A link's token is stored only as a hash, so a copy of the database holds no working link.
- **A8.** The page that claims a link sends no referrer carrying the token and loads no third-party
  resource that could receive it.
- **A9.** Repeated attempts to claim a link are throttled, so a link cannot be tried without bound.

### B. Setting the password

- **B1.** Clicking a link opens the claim step for the flow that issued it — one step that asks only for
  the new password and its confirmation; no current or previous password is asked for.
- **B2.** A newly invited or newly signed-up account has no password until the person sets one; setting it
  is the only way such an account gains one.
- **B3.** Setting the password through a reset link signs the person in; through an invitation link it
  enables the account and signs the person in; through a sign-up link the account remains awaiting a
  platform administrator's approval before sign-in.
- **B4.** Requesting a password reset does not invalidate the account's current password; it stays valid
  until the person sets the new password through the link.

### C. Invitation expiry and its visible state

- **C1.** An invitation expires unused after seven days; the account moves to a new `Expired` status and
  stays visible in the user list, distinguishable from a live invitation, with re-invite and delete actions.
- **C2.** Re-inviting an expired invitation returns it to `Pending` with a fresh seven-day link.
- **C3.** When an invitation expires, the invited person is told by email and an administrator is shown in
  the interface that an invitation expired unused.
- **C4.** A link is refused at the moment it is used once its lifetime has passed, whether or not the
  background sweep has yet run; this is the enforcement point for A2 and A4.
- **C5.** The account's move to `Expired` and the notifications in C3 are driven by the existing background
  sweep on its cadence, with no person's action required.

### D. Emails and copy

- **D1.** No email contains a password; the sign-up, invitation and password-change (reset) emails each
  carry the link.
- **D2.** Both the request-time guidance and the email state that the link is valid for fifteen minutes.
- **D3.** The copy for the emails, the confirmation email, the per-flow dead-link messages, the
  no-password sign-in messages and the request-time guidance is proposed during delivery and approved by
  the owner before the work ships.
- **D4.** Using a link and setting a password is followed by an email to the account's address confirming
  that the password was set.

### E. Refusals

- **E1.** Signing in with a password for an account that has none does not read as a wrong password. A
  `Pending` account with a live invitation is pointed at its link; a `Pending` account whose invitation was
  invalidated, or an `Expired` account, is told the invitation lapsed and to ask to be re-invited.

## Copy

The copy below is the D3 surface. Entries are marked **Delivered** once the wording is in the product;
the client-only entries are filled in as the client work lands, so this section is the one place to review
and approve every message before the work ships.

### Emails

Every link email carries the single-use link as the button **Choose your password** (reset: **Choose a
new password**), states its lifetime and that it can be used once, and never contains a password. Below
the button each email prints the raw link after "Or copy this link into your browser:" so a recipient who
does not want to click can copy and inspect it.

| Email | Delivered | Copy |
| ----- | --------- | ---- |
| Sign-up link | Yes | Header **Verify Your POT Account** — "Complete your signup". Body: "Hello `{Username}`, use the link below to choose your password and complete signup." Link **Choose your password**. "The link is valid for 15 minutes and can be used once." "If you did not request this, you can ignore this email." |
| Password-reset link | Yes | Header **Reset Your Password** — "Password reset request". Body: "Hello `{DisplayName}`, use the details below to reset the password for this account." (Account / Site / Requested-at table.) Link **Choose a new password**. "The link is valid for 15 minutes and can be used once." "If you did not request this, you can ignore this email." |
| Invitation link | Yes | Header **You've Been Invited to POT** — "Your account is ready". Body: "Hello `{DisplayName}`, `{InvitedByLabel}` has created an account for you on the site `{SiteName}`. Use the link below to choose your password and activate your account." Link **Choose your password**. "Your username is `{Username}`. The link is valid for 7 days and can be used once." "If you did not expect this invitation, you can ignore this email." |
| Password-set confirmation | Yes | Header **Your Password Is Set** — "Your account password was changed". Body: "Hello `{DisplayName}`, the password for `{Username}` has been set." Then, by flow: invitation and reset — "You can now sign in with your new password."; sign-up — "Your account is awaiting a platform administrator's approval. You'll receive an email when it is activated." |
| Invitation expired | Yes | Header **Your Invitation Has Expired** — "The invitation to join was not used". Body: "Hello `{DisplayName}`, the invitation to join the site `{SiteName}` has expired without being used. Ask the person who invited you to send another invitation if you still want to join." "Your username is `{Username}`." |

### Sign-in messages for an account with no password

| Situation | Delivered | Copy |
| --------- | --------- | ---- |
| `Pending` account with a live invitation | Yes | "This account has no password yet. Use the link from your invitation email to choose your password and sign in." |
| `Pending` account with no live invitation, or an `Expired` account | Yes | "Your invitation has lapsed. Ask the person who invited you to send a new invitation." |

### Claim refusals (server messages the client renders)

| Outcome | Delivered | Copy |
| ------- | --------- | ---- |
| Link used, mismatched or unknown | Yes | "This link is no longer valid." |
| Link past its lifetime | Yes | "This link has expired." |
| Too many attempts | Yes | "Too many attempts. Please request a new link." (retry in 5 minutes) |
| Sign-up username taken | Yes | "Username is taken. Choose another name." |

### Request-time guidance (the sign-up and reset dialogs)

Both dialogs switch to a **Check Your Email** step after the request is sent. The step shows a `Done`
button and no start-over link, since the request is complete.

| Flow | Delivered | Copy |
| ---- | --------- | ---- |
| Sign-up | Yes | Subtitle: "We sent you an email with a link to choose your password." Detail: "The link is valid for 15 minutes and can be used once." |
| Password reset | Yes | Subtitle: "We sent you an email with a link to reset your password." Detail: "The link is valid for 15 minutes and can be used once." |

### Per-flow dead-link messages (the claim page)

The claim page shows one title per flow — sign-up "Choose your password", reset "Choose a new
password", invitation "Choose your password" — and renders these refusals in place of the form.

| Flow | Outcome | Delivered | Copy |
| ---- | ------- | --------- | ---- |
| Sign-up | Link used, mismatched or unknown | Yes | "This link is no longer valid. Request a new sign-up link to try again." |
| Sign-up | Link past its lifetime | Yes | "This link has expired. Request a new sign-up link to try again." |
| Sign-up | Too many attempts | Yes | "Too many attempts. Request a new sign-up link to try again." |
| Password reset | Link used, mismatched or unknown | Yes | "This link is no longer valid. Request a new password-reset link to try again." |
| Password reset | Link past its lifetime | Yes | "This link has expired. Request a new password-reset link to try again." |
| Password reset | Too many attempts | Yes | "Too many attempts. Request a new password-reset link to try again." |
| Invitation | Link used, mismatched or unknown | Yes | "This link is no longer valid. Ask the person who invited you to send another invitation." |
| Invitation | Link past its lifetime | Yes | "This invitation has expired. Ask the person who invited you to send another invitation." |
| Invitation | Too many attempts | Yes | "Too many attempts. Ask the person who invited you to send another invitation." |
| Sign-up | Username taken | Yes | "Username is taken. Choose another name." |

## Requirement Coverage

| Requirement | Verified by |
| ----------- | ----------- |
| A1 | `Pot.App.Tests` (email content carries no password), hosted integration (mail sink), E2E |
| A2 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests` |
| A3 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests`, E2E |
| A4 | `Pot.App.Tests` |
| A5 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests` |
| A6 | `Pot.App.Tests` |
| A7 | `Pot.Data.Tests`, `Pot.App.Tests` |
| A8 | `Pot.AspNetCore.Integration.Tests`, E2E |
| A9 | `Pot.AspNetCore.Integration.Tests`, `Pot.App.Tests` |
| B1 | `tests` (client), E2E |
| B2 | `Pot.AspNetCore.Integration.Tests` |
| B3 | `Pot.AspNetCore.Integration.Tests`, E2E |
| B4 | `Pot.AspNetCore.Integration.Tests` |
| C1 | `Pot.AspNetCore.Integration.Tests`, `tests` (client), E2E |
| C2 | `Pot.AspNetCore.Integration.Tests`, E2E |
| C3 | `Pot.App.Tests` (mail queued), E2E |
| C4 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests` |
| C5 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests`, E2E |
| D1 | `Pot.App.Tests`, E2E |
| D2 | `tests` (client), E2E |
| D3 | owner sign-off during delivery |
| D4 | `Pot.App.Tests` (mail queued), E2E |
| E1 | `Pot.App.Tests`, `Pot.AspNetCore.Integration.Tests` |

## Out of Scope

- An administrator forcing a password change on any user — a future PRD of its own.
- Password strength or composition rules beyond what exists today.
- Ending sessions when a password is set — the delivered session work, which this document depends on.
- Account recovery for someone who ignores a link until it expires — the existing reset path: they ask for
  another.
- Hashing stored verification codes — moot: the code is removed entirely, so the option deferred from the
  telemetry work no longer has a subject.

## Known Risks and Accepted Limitations

- **A link is a secret in a URL** — it can leak into browser history, server logs and referrer headers. It
  is accepted because it is single-use, short-lived, and replaced by the person's own password; it is
  bounded by not logging the token and by not leaking it through a referrer. This is the reversal of
  ADR-0024's "nothing secret in a URL", recorded in ADR-0064.
- **A seven-day invitation link is a standing door until used** — accepted because it is single-use and its
  expiry is now visible and notified; a re-send replaces it.
- **One-time-password rows are never purged** — link rows accumulate exactly as code rows do today.
- **A reset request leaves the current password valid until the new one is set** — accepted because revoking
  it on request would let anyone who knows the account's address lock the real user out; the response to a
  suspected compromise is completing the reset, which ends sessions.
- **Invitations that exist at deploy time are invalidated** — their stored password is cleared and no link
  is issued, so a person holding a still-unused mailed invitation is locked out until an administrator
  re-sends the invitation, which issues a fresh link. Accepted because grandfathering would keep the exact
  credential this PRD removes.

## Assumptions

- The account can exist before it has a password, so the stored password becomes optional until the person
  sets one. This is a schema change the owner reviews as a migration.
- The invitation link's token and expiry need a storage home of their own — invitations do not create a
  one-time-password row today — and the schema change that gives them one is part of the migration the
  owner reviews.
- The link's random token is long enough that guessing it is not a practical attack.
- No code path other than the link sets the password on the four flows.

## Decisions Carried Into This Document

| Decision | Resolution | ADR |
| -------- | ---------- | --- |
| The four credential flows mail a single-use, expiring link — a long random token stored server-side as a hash — instead of a code and a temporary password | Chosen over ADR-0024's codes-plus-temporary-password | ADR-0064 |
| The emailed six-digit code is retired, and its two stored columns are dropped in the same migration | Chosen over keeping the code | — |
| Reset and sign-up links live fifteen minutes; invitation links live seven days | Chosen over one lifetime for all | — |
| An unused invitation expires the account into a new `Expired` status; re-invite returns it to `Pending` with a fresh link | Chosen over a `Disabled` account with a marker, and over a separate invitation record | — |
| Self-sign-up still requires a platform administrator's approval before sign-in | Kept as today | — |
| A reset link signs the person in once the password is set; the invitation link enables and signs the person in | Chosen over leaving them to sign in | — |
| An administrator forcing a password change on any user | Out of scope; a future PRD | — |
| The account exists before it has a password, so the stored password is optional until one is set | Consequence of the above; the owner reviews the migration | — |
| A reset request leaves the current password valid until the new password is set through the link | Kept as today (product rule); completing the reset ends sessions | — |
| Invitations issued before the migration are invalidated — their stored hash is cleared and no link is issued — and an administrator re-sends them, which issues a fresh link | Chosen over grandfathering the mailed password | — |

## Effect on Earlier Documents

| Document | What changes | Amendment |
| -------- | ------------ | --------- |
| ADR-0024 | It says verification and reset prove control with single-use codes and end in a temporary password sent by email, and it rejects a token in a URL. This PRD replaces the code and the temporary password with a link | (superseded by ADR-0064 at close-out) |
| PRD-0038 | Its problem statement and its `Password write` term say completing a reset assigns the temporary password that was mailed; reset completion is now the person setting their own password through the link, still a password write | (amend the two passages) |
| PRD-0035 | Its Out Of Scope defers hashing stored verification codes to this PRD; this PRD removes the code entirely, so the option is overtaken and should be dropped when that document moves forward | (drop the deferred option) |
| PRD-0031 | Its A4 mail readers (`oneTimeCode()` and `temporaryPassword()`) and its "How an invited user gets their credential" decision row become stale because the temporary password no longer exists | (update to the link) |

## Manual Test Plan

### Suites this delivery adds or changes

| Behaviour covered | Suite | Change |
| ----------------- | ----- | ------ |
| Link issuance, single-use, expiry, per-flow sign-in and enable, `Expired` status transitions, the notification on expiry | `Source/Server/Pot.App.Tests` | modify |
| One-time-password repository lookups for the token | `Source/Server/Pot.Data.Tests` | modify |
| Sign-up, reset, invite, re-send and link-claim HTTP contracts, with the scenario provisioner reading the link instead of codes | `Source/Server/Pot.AspNetCore.Integration.Tests` | modify |
| The choose-password page and the changed sign-up, reset and invitation hooks and copy | `Source/Client/pot-react/tests` | modify |
| The sign-up, reset and invitation journeys (link → password → the flow's outcome), invitation expiry and re-invite, the dead-link messages and the email copy (no password, link present, fifteen-minute wording), with the mail helper updated to read the link and all related tests reviewed and updated | `Source/Client/pot-react/e2e` | modify |

**Not required** — the hosted integration suite and the E2E suite cover every behaviour a manual pass
would check, including the rendered email copy through the mail sink; the only remaining human step is
approving that copy, which D3 makes a delivery review rather than a check a test plan can execute.

## Amendments

None.

## Verification Evidence

Pending — delivery fills this in at close-out, from the stage plan.
