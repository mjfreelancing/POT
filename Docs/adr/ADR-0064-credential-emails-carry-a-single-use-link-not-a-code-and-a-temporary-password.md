---
id: ADR-0064
title: Credential emails carry a single-use link, not a code and a temporary password
status: proposed
date: 2026-12-19
area: backend
related-prds: [PRD-0032]
supersedes: [ADR-0024]
superseded-by: []
---

# ADR-0064: Credential emails carry a single-use link, not a code and a temporary password

**Summary:** In the context of local accounts where POT mails a server-generated password on four paths,
facing the risk that a plaintext password in a mailbox never stops working, we decided to replace the
mailed password with a single-use, expiring link whose use ends with the person setting their own password,
to achieve that no server-issued password exists at all, accepting that the link is a secret in a URL.

## Context and Problem Statement

Sign-up, password reset, invitation and re-sent invitation all mail a password that the server generated.
Nothing marks it temporary, nothing expires it, and nothing obliges the recipient to replace it, so a
working password sits in a mailbox indefinitely. ADR-0024 chose this shape — a single-use code to prove the
mailbox plus a temporary password — and explicitly rejected a token in a URL as "nothing secret in a URL".
[PRD-0032](../prd/PRD-0032-server-issued-passwords-are-temporary.md) broadened the scope from invitations
to all four flows and reached the opposite conclusion, which this record makes binding.

## Decision Drivers

- A server-issued password must not remain a working credential forever.
- The mailbox must still be proven to belong to the person, without revealing whether an account exists.
- One mechanism should serve all four flows.

## Considered Options

1. Status quo, plus a forced-change flag: keep ADR-0024's code and temporary password, and add an
   obligation to change the password at first sign-in.
2. Single-use link with no temporary password: the mail carries one link; using it proves the mailbox and
   collects the person's own password. Chosen.
3. Code without a password: keep the six-digit code to prove the mailbox, drop the mailed password, and
   have the code-entry page collect the new password. No secret in a URL, but still a code to transcribe.

## Decision Outcome

Chosen option: 2. The link removes the mailed password entirely rather than marking it, the link itself
proves the mailbox, and one click replaces a code plus a password. The link's token is a long random value
stored server-side as a hash, against the request — not signed claims — because single-use, expiry and
re-send invalidation all need that state; sign-up and reset already hold it on the one-time-password row,
and invitations gain the same. Reset and sign-up links live fifteen minutes; invitation links live seven
days.

### Consequences

- Good, because no server-issued password exists to expire, force-change or read out of a mailbox; the
  person's own password is the only one the account ever stores.
- Good, because one step replaces two things to type, and the mailbox proof and the password collection
  happen in the same action.
- Good, because a claim is followed by a confirmation email, so the person learns if someone else used
  their link.
- Bad, because a link is a secret in a URL and can leak into browser history, server logs and referrer
  headers. It is bounded by single-use, a short lifetime, not logging the token, storing only its hash, a
  no-referrer claim page, and a throttled claim step.
- Bad, because a seven-day invitation link is a standing door until used; it is single-use and its expiry
  is now visible and notified.

### Confirmation

- Test: hosted integration tests read the link from the mail sink and claim it; a used or expired link is
  refused, and a reset link signs the person in while a sign-up link still awaits approval.
- Instruction: `.github/instructions/server.instructions.md` — no endpoint may return or log a link token.
- Review: no email may contain a password, and no link token may appear in a log entry or a referrer.

## Pros and Cons of the Options

### Status quo plus a forced-change flag

- Good: keeps the code mechanism and "nothing secret in a URL".
- Bad: the mailed password still exists for a window, and the flag, its clearing and its enforcement are
  new state on every user; the defect is marked, not removed.

### Single-use link (chosen)

- Good: the defect is removed, not marked; one mechanism, one step.
- Bad: a secret in a URL, bounded as above.

### Code without a password

- Good: no secret in a URL, and the defect is removed.
- Bad: two items to understand and a code to transcribe, where the link does the same job in one click.

## More Information

- The decision ADR-0024 made, and the option it rejected: [ADR-0024](ADR-0024-verification-and-password-reset-use-single-use-expiring-codes.md).
- Which sessions are ended by a password write, unchanged by this record: [ADR-0036](ADR-0036-access-tokens-are-rejected-once-their-session-or-user-version-changes.md).
- How passwords are stored, unchanged by this record: [ADR-0023](ADR-0023-passwords-are-hashed-with-the-framework-hasher.md).
