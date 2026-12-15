---
id: ADR-0063
title: A session is bounded by the credential version it was created under
status: proposed
date: 2026-11-30
area: backend
related-prds: [PRD-0038]
---

# ADR-0063: A session is bounded by the credential version it was created under

**Summary:** In the context of a password write revoking the sessions it can see, facing a sign-in that
overlaps the write and inserts its session after the revocation has read, we decided to record the
user's token version on every session and refuse a refresh once that record falls behind, to achieve a
session that cannot outlive the password it was issued under, accepting that such a row is left
unrevoked until it expires.

## Context and Problem Statement

A password write ends sessions by revoking the rows that exist when it reads them. That read and the
write that follows it are not atomic with a concurrent sign-in: `LoginAsync` reads the user, validates
the password, mints an access token from that read and then inserts a session row, all in one commit.
A write whose revocation read lands before that commit never sees the row.

The result is not a session that fails quietly. The access token it was given carries the version from
before the write and is rejected on its next request, but the refresh token resolves the session, and
rotation mints a token from the user as currently stored and rewrites the expiry to a fresh 30 days. One
refresh later the session is fully live and never expires, and only the next password write ends it.
That is the adversary a password reset exists to remove: someone who still holds the old password and is
retrying sign-in while the reset lands.

A session row records no version of any kind, so nothing at refresh time can tell a session issued from
an overtaken credential read from one issued after the write.

## Decision Drivers

- A password write must end every access obtained with the password it replaced.
- The sign-in path is unauthenticated and hot; it must not acquire a lock or a serialised transaction.
- The rule must hold for every password write path, including one added later.
- The check must be server-side, so a caller cannot avoid it by omitting part of the exchange.

## Considered Options

1. Accept the window and record it as a limitation.
2. Make the user row a concurrency token, so a sign-in that lost the race fails to save.
3. Serialise sign-in and the password write on the user row with a lock or a serialisable transaction.
4. Record the credential version on the session and refuse a refresh once it is behind.

## Decision Outcome

Chosen option: 4. Every session records the user's token version from the read that authenticated the
sign-in which created it, so the number it carries belongs to the credential that was actually checked.
A session is active only while that record equals the user's current version, so a refresh for a session
whose record has fallen behind is refused in the same way a revoked session is refused.

The rule is stated about a session, not about a password write, and it is checked when a session is
used rather than when a password is written. That is what makes it cover a row the write could not see,
and what makes it apply to every write path without any of them naming it.

### Consequences

- Good, because the race is closed rather than narrowed: the racing session dies on its first refresh,
  whichever path performed the write and whichever order the two requests commit in.
- Good, because the sign-in path gains no lock, no serialised transaction and no new failure mode; it
  records one integer it already has in hand.
- Good, because it generalises the rule an access token already follows to the session that mints the
  token, so the system has one idea of a version rather than two.
- Bad, because it costs a column, a migration and a check in the refresh path.
- Bad, because a session whose version has been overtaken is refused rather than revoked: its row keeps
  no revoked time until the retention sweep removes it, and signing out of it cannot be recorded because
  it cannot be resolved. The row grants nothing either way.
- Bad, because it is a second way for a refresh to fail, so anything that counted refresh failures would
  need to treat it as another revocation rather than as an error.

### Confirmation

- Test: a unit fixture on session creation bumps the version between the read and the insert, and
  asserts the session keeps the version from the read rather than the current one.
- Test: a unit fixture on session resolution asserts a session recorded at a lower version is refused,
  and that incrementing the version is what makes the difference.
- Test: the existing refresh coverage asserts the refusal is the unchanged generic authentication error,
  so no caller learns why the session ended.
- Review: a new path that creates a session must record the version, and a new password write must
  increment it. Both are visible as a missing call rather than as a missing list entry.
- Review: the migration that adds the column fills it from each row's owner rather than defaulting it,
  because a defaulted column signs out every existing session on deploy and no test can catch that.

## Pros and Cons of the Options

### Accept the window

- Good: no code, no migration, no new failure mode.
- Bad: a session created by a request that straddled the write survives indefinitely on a password the
  write was meant to replace, which defeats the feature in the situation it exists for.

### Concurrency token on the user row

- Good: closes the window with a mechanism the data layer already understands.
- Bad: it only closes it because sign-in happens to write an audit column on the user row; a sign-in
  that stopped touching that row would lose the protection silently.
- Bad: every write to a user anywhere in the product can now fail on a concurrency conflict, which is a
  wide blast radius for a guarantee this narrow.

### Lock or serialisable transaction on the user row

- Good: correct by construction, with no new column.
- Bad: puts a row lock and a transaction on the unauthenticated sign-in path, needs raw SQL to express
  through the current data layer, and adds a deadlock surface for a race this rare.

### Record the credential version on the session (chosen)

- Good: closes the window exactly, at the point where the result is used, without touching the sign-in
  path's cost or every other write to a user.
- Bad: needs a column, a migration, and a backfill that keeps live sessions alive across the deploy.

## More Information

- Existing rows are given their user's current version when the column is added, so the rule ends no
  session that is already live on the day it ships.
- The version recorded is the one the sign-in already read to validate the password, so the column costs
  no extra query. Reading it again at insert instead would record the version the write had already
  moved to and reopen the window, so it must come from the read that did the validating.
- The access-token half of the same idea is
  [ADR-0036](ADR-0036-access-tokens-are-rejected-once-their-session-or-user-version-changes.md), which
  compares the token's version against the user's on every authenticated request. This record adds what
  happens to the session that mints the next token.
- Refusal is preferred to revoking on the rejected refresh: a refresh that is being refused should not
  also write to the row it is refusing.
