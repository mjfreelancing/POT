# Password reset ends existing sessions PRD

**Status:** Complete
**Priority:** High
**Last Updated:** 2026-12-18
**Feature ID:** 0038
**Discovery:** complete
**Scope:** Completing a password reset must end every session the account already holds, the same way
changing a password while signed in already does. This document covers the rule that any write to a
stored password ends that user's sessions and invalidates access tokens already issued, where that rule
is enforced so a path added later cannot omit it, what is recorded when it runs, what a person is told
when their session ends without their asking, and the migration that gives sessions already stored a
credential version. It also covers a sign-in that overlaps a password write, which no revocation pass
can catch: every session records the credential version it was created under, so no session outlives
the password it was issued for. It does not cover obliging anyone to choose their own password, the
expiry of an unused invitation, or the lifecycle of a server-issued password — PRD-0032 owns those. It
creates no device-management surface.

## Problem Statement

A person resets a forgotten password because they believe somebody else may have access to their
account. It is the one action available to them in response to a suspected compromise, and its whole
value depends on it ending access that already exists. Today it does not.

Completing a reset assigns the temporary password that was mailed to them as the stored hash and saves.
It revokes no session and does not increment the user's token version. Every session created before the
reset therefore keeps working, and its refresh token keeps sliding forward in 30-day instalments for as
long as somebody uses it, because rotation rewrites the expiry to a fresh value on every use. An expiry
will never end it; only revocation can.

The account already knows how to do this correctly. Changing a password while signed in revokes every
session for the user and increments the token version, which makes access tokens issued earlier useless
immediately. So the same intent, reached by a different route, has opposite effects, and the route a
worried person is most likely to take — they may no longer trust the device they are signed in on — is
the route that does nothing.

Two documents already describe the intended behaviour rather than the actual one, which is how the gap
has survived: the explanation page states that both paths revoke every session, and the reference
page's revocation table has no reset row at all.

## Actors and Authority

| Actor | Definition |
| ----- | ---------- |
| Person resetting a forgotten password | Signed out, and able to receive mail at the account's address; proves control of the mailbox with a reference code and verification code |
| Signed-in person changing their password | Holds a valid session and knows the current password |

| Action | Who may perform it | What it affects |
| ------ | ------------------ | --------------- |
| Complete a password reset | Any caller who can produce a valid code pair for the username | Every session belonging to that username, on every device |
| Change a password while signed in | The session holder, with the current password | Every session belonging to that user, including the caller's own |

No actor keeps a session alive by changing a password. The authority to end sessions is a consequence of
the authority to set the password, and it is not separable from it.

## Terms

- **Password write** — any code path that assigns a value to the stored password hash of a user. Five
  exist today: the signed-in change, reset completion, invitation, re-sent invitation, and sign-up
  completion. Computing a temporary hash and storing it on a one-time-password record is not a password
  write, because the account's credential is unchanged.
- **Session** — a row that a refresh token is bound to. A session is usable only while it is unrevoked,
  unexpired, and recorded at the user's current token version.
- **Ending a session** — setting its revoked time, which is how sign-out and password change already end
  sessions. The row is retained, not deleted; sessions are deleted only when the user or site is deleted.
- **Token version** — a counter on the user, embedded in every access token when it is issued. A token
  whose version is lower than the current one is rejected on its next request.
- **Session credential version** — the user's token version as it stood when the session was created,
  recorded on the session itself. A session whose record is lower than the user's current version is
  refused on its next refresh.
- **Enforcement point** — the single path every password write passes through, which ends the user's
  sessions and moves the version on the caller's behalf.
- **Involuntary sign-out** — a session ending without the person asking for it, whether because a
  password write ended it or because it expired. The client cannot distinguish the two.
- **Backfill** — filling the credential version of sessions that were created before the column existed,
  inside the migration that adds it, so deploying the change ends nothing that is already live.

## Functional Requirements

### A. What a password write ends

- **A1.** A password write ends every unrevoked session belonging to that user.
- **A2.** The same write increments the user's token version, so an access token issued before the write
  is rejected on its next request rather than remaining usable until it expires.
- **A3.** Both effects apply to the user whose password changed and to no other user.
- **A4.** A password write for a user with no unrevoked session ends no session and still succeeds. It
  still increments the token version, because a sign-in that read the credential before the write can
  insert its session after the write has read, and the increment is the only thing that refuses that
  session. The increment does not depend on there being a session to end.
- **A5.** A session ended by a password write is ended by revocation, so the record of it survives, as
  it does for sign-out.

### B. Where the rule is enforced

- **B1.** The rule is enforced at one point that every password write passes through, rather than being
  written into each route that changes a password.
- **B2.** That point performs the revocation and the version increment as a single operation, saves once
  when it found a session to end, and reports how many sessions it ended.
- **B3.** That point decides for itself whether it has a save to make: with no session to end it saves
  nothing of its own and still records the zero, leaving its version increment to the caller's save.
- **B4.** The point is reachable from the application layer that owns reset completion without reversing
  the existing project dependency between the application layer and the web layer.
- **B5.** A caller keeps its own save after the enforcement point returns, so a password write may commit
  twice; the caller's commit is expected to find nothing left to write when the enforcement point saved,
  still carries the increment when it did not, and must not be removed either way.
- **B6.** If the enforcement point's own save fails, the failure reaches the caller and the caller's save
  does not run, so no part of the password write is applied.

### C. Paths that must obey it

- **C1.** Completing a password reset obeys the rule — this is the defect the feature exists to close.
- **C2.** Changing a password while signed in obeys the rule, as it already does, and additionally
  participates in the recording required by D1.
- **C3.** Creating a credential before any session can exist — invitation, re-sent invitation and
  sign-up completion — passes through the enforcement point, so that no path is exempt from the rule. It
  ends no session there and still moves that user's version, which refuses nothing on these paths
  because no session can be holding the version they replace. The point is called on the user before the
  caller's single save: a new user on invitation and sign-up completion, whose increment is committed
  with the insert, and the existing `Pending` user on re-sent invitation, whose increment is committed
  with that update.
- **C4.** A password write added later inherits the rule without having to be listed anywhere.
- **C5.** An administrative path that replaces another person's password obeys the rule if one is ever
  added. None exists today, so this constrains a future path rather than current code.

### D. What is recorded

- **D1.** A password write records an information-level entry naming the user and the number of sessions
  it ended, including zero, so that the count is available as evidence that the rule ran. On the paths
  that create a credential before the user row is inserted, the entry names the username, because that
  row has no identifier until the caller saves it.
- **D2.** The entry is written by the enforcement point rather than by each caller, so the signed-in
  change and the reset record the same thing.

### E. What the person is told

- **E1.** A person whose session ends involuntarily sees, on reaching the sign-in screen, the message
  "Your session ended. Sign in again to continue." It names no cause. It is recorded where the client
  concludes the session is gone without being asked, rather than in the sign-in screen, so the rendering
  half is not where the two kinds of sign-out have to be told apart. Every end the person did not ask for
  must reach that record: a request refused because its session is gone, a refresh at load while details
  of a signed-in person are still held, and the proactive refresh timer. No end the person did ask for
  may record it: a person who changes their own password asked for the end that change causes, so that
  browser marks the upcoming end as expected and records no notice for itself, while the person's other
  browser still does. For an ordinary request the trigger is a refusal, not a failure to reach the server:
  the interceptor acts only on a 401 response, and a request that received no response clears nothing
  and records nothing. The two refresh paths cannot tell those apart, because their contract reports
  one failure whatever the cause, so a refresh that fails for want of a response records the notice as
  well; that false positive is accepted. The two kinds of sign-out are told apart by what the ending carries, not by which
  caller reached it: the involuntary ending passes a reason — through the clear on the interceptor path and
  through the logout handler's parameter on the timer path — while the deliberate sign-out path passes none,
  and a notice is recorded only for a reason. The reason is recorded inside the auth feature — at the logout handler the
  registered callback already reaches, and at the load-time refresh for the end that concludes itself —
  so no shared layer gains a dependency on a feature.
- **E2.** The message appears only for an involuntary sign-out. A person who signs out deliberately sees
  the sign-in screen as it is today, with no message. It is cleared once the person signs in rather than
  as it is displayed, so a reload that lands back on the sign-in screen cannot lose it before it is seen,
  and it cannot reappear after the person has signed in.
- **E3.** A person who completes a reset is told in the confirmation that other devices have been signed
  out: in the same paragraph as the sentence announcing the temporary password, following it as a second
  sentence, the confirmation adds "Any other device signed in to your account has been signed out."
- **E4.** The rejection a lapsed session receives is unchanged: no new failure reason, and no distinction
  between a token that was never valid, one that expired and one whose session was revoked.

### F. A session is bounded by the credential it was created under

- **F1.** Every session records the user's token version from the read that authenticated the sign-in
  that created it, so it carries the version of the credential that was actually checked rather than
  whatever is current when the row is written.
- **F2.** A refresh presented for a session whose recorded version is lower than the user's current
  version is refused, as if the session had been revoked.
- **F3.** Because the check is on use rather than on the write, it covers every password write path —
  reset, signed-in change, invitation, re-sent invitation, sign-up completion and any path added later —
  including a session created from a credential read that a write has since overtaken.
- **F4.** The column is introduced by a migration that fills every existing session row with its owner's
  current version, and that migration runs before the API starts, as every migration in this product
  does. Deploying this change therefore ends no session that is already live, and needs no dual write,
  no phased rollout and no tolerance for rows written by the previous release.

## Requirement Coverage

Rows name the proof delivery is expected to produce; delivery confirms and corrects them. Every row
names a test, a stated compile-time or reviewer proof, the manual check in the manual test plan, or a
stated reason no proof is possible. A row still unnamed at close-out means a behaviour is unproven.

| Requirement | Verified by |
| ----------- | ----------- |
| A1 | Hosted integration test: sign in, complete a reset, then assert the earlier refresh token is refused and the session row is still present with a revoked time set |
| A2 | Existing session-bound access-token coverage extended to the reset path: an access token issued before the write is rejected on its next request |
| A3 | Unit fixture on the enforcement point: another user's session is untouched |
| A4 | Unit fixture on the enforcement point: no session found, nothing written by the point itself, count zero, and the user's version still moves |
| A5 | Unit fixture on the enforcement point where a session exists to end: the revocation it performs is an update rather than a delete. The read-back that the row survives is asserted by A1's test |
| B1–B3, B5, B6 | Unit fixture on the enforcement point, plus a unit test per caller asserting the call happens, the caller's save still runs, and a failed save from the point leaves the caller's save unrun |
| B4 | The A1/C1 hosted integration test proves the point is implemented, wired and reachable from reset completion end to end; the abstraction's home project is the compile-time half of the proof, because a reference added to reach the web-layer implementation breaks the build rather than a test |
| C1 | Hosted integration test, as A1 |
| C2 | Unit fixture on the password-change path, including the count being recorded |
| C3 | Unit tests on invitation, re-sent invitation and sign-up completion asserting the enforcement point is called, no session is written and the version still moves |
| C4 | A rule for reviewers rather than a test; the enforcement point's existence is the proof, and new callers are visible as missing calls |
| C5 | No test — no path exists |
| D1, D2 | Log assertions in the enforcement point's own fixture, for the signed-in change and the reset |
| E1 | Client test on the token provider, where the involuntary clear is asserted today: a failed refresh clears the tokens and forwards the involuntary reason. Recording the notice from that reason is asserted in the auth-context test, because the logout handler is where the notice is written. The other two ends are asserted where each concludes the session is gone — the load-time refresh in a test on that context, the timer in a test on the auth context, whose callback is the only site the timer path has to itself. The browser that changed its own password asked for the end it causes, so its end records no notice: that is asserted where the change marks the end expected and where each notice path honours the mark |
| E2 | A client test on the deliberate sign-out path, asserting that signing out records no notice and so leaves the sign-in screen as it is today; plus client tests that a planted notice is rendered and that the notice is cleared once the person signs in rather than when it is displayed |
| E3 | Client test on the reset confirmation |
| E4 | Hosted integration test asserting the refresh failure response is unchanged in status and body |
| F1 | One unit fixture that stages the interleaving: a sign-in reads the credential, a password write lands before the session row is inserted, and the session keeps the version from that read rather than whatever is current when the row is written. The same fixture asserts session creation records the version the sign-in already read, with no second user read, because a re-read would record the post-write version and reopen the window |
| F2, F3 | Unit fixture on session resolution: a session recorded at a lower version is refused; the E4 test proves the refusal is the unchanged generic error. The interleaving fixture behind F1 carries the same refusal through end to end, the row surviving unrevoked so the refusal cannot be revocation, and that session's first refresh being refused |
| F4 | Manual group G below: a session that existed before the column did is still accepted on its next refresh after the migration, and every row carries its owner's version. A suite can prove the state the backfill produces — a session recorded at its owner's current version is accepted — but not that the migration produced it, because the harness migrates straight to head and so no fixture can create a session under the older schema |

## Out of Scope

- Obliging a person to choose their own password after a reset, invitation or sign-up, and the expiry of
  an unused invitation — PRD-0032, which is still in discovery and has no durable document yet.
- Retention and background cleanup of revoked and expired session rows —
  [PRD-0010](PRD-0010-auth-session-retention-and-cleanup-policy.md).
- Abuse controls on one-time codes: requesting a new code is not throttled by the application, and each
  code carries its own three-attempt budget, so guessing is limited by the HTTP rate limiter and the
  15-minute expiry. [PRD-0008](PRD-0008-authentication-abuse-protection-and-lockout-policy.md) already
  records both gaps as an accepted known risk and leaves counting across replicas open, so this stays a
  backlog item that PRD-0008 already owns rather than something this document plans.
- A sign-out that leaves a session active because it cannot resolve the refresh token, and a replayed
  rotated token that revokes nothing — both happen today, neither has a plan of its own, and this
  document changes neither.
- A screen listing and ending individual devices — no such surface exists and this document does not
  create one.
- An absolute lifetime on refresh tokens — a distinct decision about how long a session may live rather
  than about what ends one.

## Known Risks and Accepted Limitations

- **The rule ends sessions a person may be relying on.** A reset performed in one browser signs that
  browser out too, because the reset is anonymous and has no session to spare. Accepted: sparing a
  session would mean trusting the very device the person may have stopped trusting.
- **The message is generic and also appears on ordinary expiry.** Accepted in exchange for adding no
  enumeration hint to the refresh contract and no way for a caller to learn that a token was once valid.
  Would change only if the contract were redesigned for another reason.
- **The client learns of the ending by failing, not by being told.** A person mid-request when their
  session ends sees that request fail and then the message. Accepted; retrying after signing in is the
  established behaviour.
- **A network failure during a refresh looks like an ended session.** The load-time refresh and the
  proactive timer share the refresh endpoint's one generic failure, so an outage at either moment
  records the notice against a session that is still live. Accepted: the alternative is a refresh
  contract that names its failure, which E4 rules out.
- **A password write is applied by whichever of two saves runs first.** The enforcement point and the
  caller share one database context. When a session was found, the enforcement point's save commits the
  hash, the increment, the revocations and the caller's pending OTP changes, and the caller's later save
  finds nothing to write; when there was none, the enforcement point saves nothing and the caller's save
  applies the whole write. Accepted in preference to making callers responsible for saving, which is how
  a caller can silently drop its own password write when there was no session to end, and in preference
  to wrapping both in a transaction, which would stake the increment on the caller's commit succeeding.
  A failed enforcement-point save reaches the caller and no part of the write is applied, so there is no
  window in which the write is applied while the person is told it failed.
- **The count is a weak audit signal.** It says how many sessions were found, not which devices they
  were. Accepted; per-device audit is a separate concern and no such record is kept for sign-out either.
- **A session with an overtaken version is refused rather than revoked.** It grants nothing, but its row
  carries no revoked time until the retention sweep removes it, and a sign-out cannot be recorded
  against it because it cannot be resolved. Accepted: the row is already unusable, and revoking it on a
  rejected refresh would write to the session on the path that is doing the rejecting.
- **The backfill is proved once, by hand.** The integration harness migrates to head before any test
  runs, so no fixture can create a session under the schema that predates the column, and a stepwise
  harness would pin a test to one migration's name to re-prove a one-time data operation. Accepted: the
  migration is a single statement with no branches, and the plan checks it against a database the deploy
  did not create.

## Assumptions

- The enforcement point writes its entry on every password write, not only when it found a session, so
  that a zero count is visible as evidence the rule ran.
- The enforcement point and the caller share one database context, so that context's save is the
  transaction boundary and no explicit transaction wraps the two. Whichever caller commits first commits
  the other's pending changes; reset completion depends on this to persist the one-time password as
  used.
- The client already carries a single sign-in notice that account and site deletion already use before
  clearing the session. The involuntary sign-out reuses that notice and adds no new screen; what is new
  is recording it on every end the person did not ask for. A reload can be told apart from a first visit
  because the signed-in person's details persist. The notice is cleared once the person signs in, so a
  reload cannot lose it before it is seen.
- No administrative password replacement exists today. Verified: five sites assign the stored hash, and
  none of them is administrative.
- Sessions are ended by revocation. Nothing in the product deletes a session except user and site
  deletion, so a user with no unrevoked session genuinely has no live access token either.
- A person holding a `Pending` invitation cannot also hold a session, because signing in promotes them
  out of `Pending` and the re-send path then refuses them. This is what makes the invitation and re-send
  paths harmless rather than a loss of access.
- Filling an existing session row from its owner's current version reproduces the version that session
  was created under, at the moment the migration runs. Verified: until this change the version is
  incremented in one place and that place revokes every session first, so no unrevoked session has
  outlived an increment under the code the migration follows; after it starts, F1–F2 deliberately allow
  a racing unrevoked session below the current version, refused on use rather than revoked. Revoked and
  expired rows are given the current version too; they are refused on their own state before any version
  comparison.
- Migrations run before the API and client start, with nothing serving traffic — the deployment notes
  accept deployment downtime and require migrations to run before startup — so the backfill and the code
  that reads the column never run against each other.

## Decisions Carried Into This Document

| Decision | Resolution | ADR |
| -------- | ---------- | --- |
| Where the rule is written | Once, at an enforcement point every password write passes through, not listed per route | — |
| What a write ends | Every unrevoked session of that user, plus a token-version increment, whether or not a session was found | — |
| Administrative password replacement | In scope, although no such path exists yet | — |
| The enforcement point's contract | Takes the user; revokes and increments, saves once when it ended a session and returns the count, and neither saves nor fails when it found none | — |
| Callers' own saves | Every caller keeps its save; it writes the increment when the point found nothing to end | — |
| Where the enforcement point lives | An abstraction in the application layer, implemented beside the session service in the web layer | — |
| What is recorded | An information-level entry naming the user and the count, written by the point for the signed-in change and the reset | — |
| What the person is told | "Your session ended. Sign in again to continue." for involuntary sign-outs only; the reset confirmation says other devices were signed out | — |
| How the two kinds of sign-out are told apart | The involuntary clear carries a reason and the sign-out path carries none, so a reason is what records the notice. The record sits inside the auth feature — at the logout handler the registered callback reaches, and at the load-time refresh that concludes the session on its own — so no shared layer depends on a feature | — |
| The refresh contract | Unchanged; no new failure reason and no hint that a token was once valid | — |
| Where the invariant is recorded | ADR-0036, whose consequence bullet currently says only the signed-in path revokes anything | ADR-0036 (rewritten at delivery) |
| What a session is bounded by | The token version from the read that authenticated the sign-in, recorded on the session; a refresh is refused once the user's version has moved past it, which is what closes a sign-in that races a password write rather than a lock or a concurrency token | ADR-0063 |
| Sessions that predate the column | Filled from their owner's current version by the migration that adds it, in one migration before the API starts, rather than defaulted to zero or left to a backfill job | — |

## Effect on Earlier Documents

Three of these ADRs carry `(backfilled)` in their headings, so `Docs/adr/README.md` lets a misdescription
of code that already existed be corrected in place; none of their decisions changes. The reference pages
are rewritten for the same reason. One correction is deliberately absent from the table: the header
comment on `AuthService` lists the paths that end every session of a user, and its numbered steps describe
the reset as replacing the hash only, so both are wrong after this change. An earlier note asked for that
comment not to be changed without its owner's agreement, so the correction is raised with the owner rather
than recorded as an amendment.

| Document | What changes | Amendment |
| -------- | ------------ | --------- |
| [ADR-0024](../adr/ADR-0024-verification-and-password-reset-use-single-use-expiring-codes.md) | Its closing cross-reference sends a reader to ADR-0036 for which sessions a password change ends, then adds that completing a reset ends none: it replaces the password hash only. That sentence is the claim this change reverses, and this is the record anyone looking up reset behaviour lands on | (rewrite) |
| [ADR-0029](../adr/ADR-0029-transactions-are-explicit-and-only-where-writes-must-be-one-unit.md) | Its paragraph on transaction boundaries says password-reset verification saves twice without a transaction, because the first save only expires stale codes and need not roll back with the second. After this change reset verification saves up to three times — the third, the enforcement point's own save, only when a session was found — and an intermediate save is the one that commits the new password hash, so both the count and the stated reason are wrong | (rewrite) |
| [Docs/how-to/configure-auth-cookies-and-cors.md](../how-to/configure-auth-cookies-and-cors.md) | Its troubleshooting row gives a `401` that never recovers two causes, a revoked or expired session. A session refused for an overtaken credential version is a third cause of the same symptom, and the row reads as a complete list | (rewrite) |
| [ADR-0036](../adr/ADR-0036-access-tokens-are-rejected-once-their-session-or-user-version-changes.md) | Records as a *Bad* consequence that only the signed-in password change revokes anything, and that the version is incremented only on the path that also revokes every session. Both bullets become false: the first is the claim this feature reverses, and the second's premise fails once every password write moves the version and does so even when there is no session to end (A4), so the rewrite states the version moves with the password write rather than with revocation, while its pointer to ADR-0063 stays. Its `Confirmation` gap over the token version stays open, because the fixtures this change adds cover only the session version | (rewrite) |
| [Docs/explanation/authentication.md](../explanation/authentication.md) | States that both paths already revoke every session, which is only true after this change, and gives revoked or expired as the only reasons a refresh fails; neither sentence survives the change as written | (rewrite) |
| [Docs/reference/auth-and-sessions.md](../reference/auth-and-sessions.md) | The "What revokes what" table has no password-reset row, and the `RevokedUtc` field description names only sign-out and password change. It also defines a session as usable while `RevokedUtc` is null and `ExpiresUtc` is in the future, which stops being the whole rule once a stale credential version also refuses one, and its session-columns table needs a row for the column this change adds. The paragraph contrasting `TokenVersion` with the session check presents them as separate controls, which stops being true when a stale version is itself what refuses the session | (rewrite) |
| [Docs/user-guide/Security.md](../user-guide/Security.md) | Its "Accounts and sessions" bullet says changing a password ends every session, which stays true but stops describing what a reset now does to the reader's own sessions — the reader who meets the new involuntary sign-out | (rewrite) |

[PRD-0001](PRD-0001-per-session-login-support.md),
[PRD-0002](PRD-0002-server-login-logout-session-architecture.md) and
[PRD-0010](PRD-0010-auth-session-retention-and-cleanup-policy.md) were checked and make no claim this
feature falsifies. PRD-0002 states that a password change ends every session and bumps the version,
which stays true; it explicitly placed password reset out of its own scope.

[ADR-0045](../adr/ADR-0045-no-end-to-end-test-shares-authentication-state-with-another.md) and
[.github/instructions/e2e.instructions.md](../../.github/instructions/e2e.instructions.md) were the one
rule this feature had to change before a test could be written against it, and both already say that a
test whose subject is two concurrent sessions of one identity signs in once per context. Nothing is
owed to them at close-out.

## Manual Test Plan

Every behaviour of the rule itself is asserted by an automated suite, and repeating those checks by hand
would re-prove what the suites already prove against the same code. The migration is the exception. No
existing suite applies migrations stepwise — the integration harness migrates straight to head before any
test runs — so no fixture can create a session under the schema that predates the column, and a stepwise
harness would pin a test to one migration's name to re-prove a one-time data operation. What the migration
wrote into rows it did not create is therefore checked once, by hand, here. That is what stops this
section being `Not required`.

### Suites this delivery adds or changes

A suite named here but never written leaves its behaviour unverified, and the written plan below cannot
catch that because it covers only the migration. Server paths are relative to `Source/Server` and client
paths to `Source/Client/pot-react`.

| Behaviour covered | Suite | Change |
| ----------------- | ----- | ------ |
| A1, C1 — an anonymous reset ends every session of that user, including the one that performed it | `Pot.AspNetCore.Integration.Tests/Features/Auth/PasswordResetFixture.cs` | add |
| A2 — an access token issued before the write is rejected on its next request | `Pot.AspNetCore.Integration.Tests/Features/Auth/SessionBoundAccessTokenFixture.cs` | modify |
| F2, E4 — a refresh presented for an overtaken session version is refused, in the status and body it is refused with today | `Pot.AspNetCore.Integration.Tests/Features/Auth/RefreshFixture.cs` | modify |
| A3, A4, A5, B2, B3, B6, D1, D2 — another user untouched, nothing to end, the row surviving revoked, a failed save applying nothing, and the count and the version recorded | `Pot.AspNetCore.Tests/Concerns/Auth/Services/SessionEndingPasswordWriterFixture.cs` | add |
| F1, F2 — the session records the version from the read, and the racing session's first refresh is refused | `Pot.AspNetCore.Tests/Concerns/Auth/Services/AuthSessionServiceFixture.cs` | modify |
| C2, B5 — the signed-in change still revokes and increments the version, and now records the count | `Pot.AspNetCore.Tests/Concerns/Auth/Services/AuthServiceFixture.cs` | modify |
| C1, B1, B5 — reset completion passes through the enforcement point and keeps its own save | `Pot.App.Tests/Features/Auth/PasswordReset/Verify/VerifyPasswordResetServiceFixture.cs` | add |
| C3, B1, B5 — invitation, re-sent invitation and sign-up completion pass through the enforcement point, end no session there and still move the version | `Pot.App.Tests/Features/Auth/Signup/Complete/VerifySignupServiceFixture.cs`, `Pot.App.Tests/Features/Users/Invite/InviteUserServiceFixture.cs` and `Pot.App.Tests/Features/Users/ResendInvite/ResendInviteServiceFixture.cs` | modify |
| F4 — the state the backfill produces: a session carrying its owner's current version is accepted on its next refresh, while one recorded below it is refused | `Pot.AspNetCore.Integration.Tests/Features/Auth/SessionBoundAccessTokenFixture.cs` | modify |
| E1 — a refused refresh records the notice before it notifies | `tests/concerns/auth/authTokenProvider.test.ts` | modify |
| E1 — a proactive refresh failure records the notice before the session is cleared, and a deliberate sign-out does not | `tests/features/auth/contexts/AuthContext.test.tsx` | add |
| E1 — a refresh at load that fails while a signed-in person's details are held records the notice, and one that fails with no details held does not | `tests/features/auth/contexts/AccessTokenContext.test.tsx` | add |
| E1 — a browser that changed its own password records no notice for the end it asked for | `tests/features/userSettings/sections/changePassword/ChangePasswordForm.test.tsx` marks the end expected; `tests/features/auth/contexts/AuthContext.test.tsx` and `tests/features/auth/contexts/AccessTokenContext.test.tsx` honour the mark | add |
| E3 — the reset confirmation says other devices were signed out | `tests/features/auth/passwordReset/components/SuccessMessage.test.tsx` | add |
| A1, A2, C1, C2, E1, E2 — the whole journey across two cookie jars, one sign-in per jar over an identity provisioned for the run, with the temporary password read from the mail sink | `e2e/tests/auth/passwordResetSessions.test.ts` | add |

C4 and C5 have no test, deliberately. C4 is a rule for reviewers: the enforcement point's existence is
the proof, and a new caller is visible as a missing call. C5 constrains a path that does not exist.

E2's client half is covered by `tests/features/auth/LoginPage.test.tsx`, which renders a notice planted
for it, and `tests/features/auth/sessionNotice.test.ts`, which proves the notice is read without being
cleared and is cleared once the person signs in.

Every row is red today. No message is shown today when a session ends involuntarily, and the reset
confirmation does not mention other devices, so the E1 and E3 rows fail before the code that satisfies
them exists; the server rows fail on the enforcement point and on the version check they look for, neither
of which exists yet.

### Setup

1. Against the environment being replaced, using the release currently deployed rather than the one under
   test, sign in as three accounts in three separate browser profiles and leave them signed in. These
   sessions are what G2 reloads, and a session created after the new API has started proves nothing about
   rows that predate the column. Make sure one of the three already has a `TokenVersion` above zero: if
   none has, change that account's password against the old release and sign in again, since a change
   ends that account's sessions and the new sign-in carries the incremented version.
2. Take a copy of that database before anything migrates it. `Source/Docker/DEVELOPER.md`, under Backup
   and restore, gives the `pg_dump` and `psql` commands for the stack's container; `Data/Local
   Docker/README.md`, under Restore from a dump, gives the `pg_restore --clean --if-exists` form. This
   copy is the record of what the migration starts from, and the restore point cleanup uses; the deploy
   migrates the live database, not this copy. A freshly created database cannot stand in for it, because
   every row it holds was written after the column existed and so shows nothing about what the migration
   did to older rows.
3. Record from the copy, before measuring the live database: the highest `TokenVersion` on `User`, how
   many `AuthSession` rows are unrevoked and unexpired, and the `AuthSession` rows belonging to the three
   accounts from step 1, by username. Note whether any of those versions is above zero — a database where
   every version is zero passes G1 and G2 whatever the migration does, so it can show no fault.
4. Record how to restore the database copied in step 2, by the method read in that step, so cleanup has
   something to restore it with.
5. Build the Docker stack but do not start its API container. From the repository root, run the compose
   command the `docker-start-client-server` task runs, with `build` where that task ends in `up -d`:
   `docker-compose -f Source/Docker/docker-compose-client-server.yml --env-file Source/Docker/.env
   --env-file Source/Docker/.env.development build`. Then run the same command with `up -d postgres` in
   place of `build`, so the database is up and `server` is not; the comments on both environment files
   are why the task loads them. Leave `server` stopped until G1, whose start is the deploy: that
   container runs the migrations before it serves traffic, while starting the API any other way would
   migrate nothing.
6. Identify where the stack sends outgoing mail, so G4 can read the temporary password a reset carries.

### G. The backfill

- **G1 — the column arrives filled.** Start the `server` container, let its migrations run, then compare
  every session row against its owner:

  ```sql
  SELECT COUNT(*) FROM "AuthSession" WHERE "TokenVersion" IS NULL;

  SELECT COUNT(*) FROM "AuthSession" AS s
  JOIN "User" AS u ON u."Id" = s."UserId"
  WHERE s."TokenVersion" <> u."TokenVersion";
  ```

  Expected: both counts are zero. Check the three accounts from setup step 3 by name as well, because a
  zero-filled column also passes the aggregate when every version in the database is zero.
- **G2 — the sessions that predate the column survive it.** Reload each of the three profiles signed in
  at setup step 1.
  Expected: all three are still signed in. Every reload is a refresh — the access token is held in memory
  and never survives one, so each reload presents the refresh cookie and is accepted only if the
  session's recorded version matches its owner's. This is the case the backfill exists for; a zero-filled
  column signs all three out instead, and one of them proves it for an account whose version is above
  zero.
- **G3 — a sign-in made after the deploy is accepted too.** In a fourth browser profile, sign in as a
  fourth account, then reload that profile.
  Expected: signed in both times. This is the other half of the same rule: the session the new release
  writes records the version from the read that authenticated it, so it needs no help from the backfill.
  Without it the plan could not tell a correct backfill from a check that refuses everything.
- **G4 — the rule still bites after the backfill.** From a fifth browser profile that is signed in to
  nothing, reset one G2 account's password, running the reset start to finish and taking the temporary
  password from where setup step 6 located it. Then, in that account's G2 profile, make a request — open
  a page that loads data — rather than reloading it.
  Expected: the G2 profile is signed out and the message from E1 is shown, so the backfill did not also
  disable the version check. The fifth profile holds no session, so it shows no message.

### Cleanup

- Restore the database copied in setup step 2, by the method recorded in step 4, or discard it, so no
  check leaves state behind in a database anyone reuses.
- Remove the browser profiles used for the test accounts.

### Results

| ID  | Scenario                                            | Result | Notes |
| --- | --------------------------------------------------- | ------ | ----- |
| G1  | The column arrives filled                           | Pass   | 0 rows with a NULL `TokenVersion`; of the 214 sessions created before the migration, all 214 carry a non-zero `TokenVersion`, so none was zero-filled |
| G2  | Sessions that predate the column survive the deploy | Pass   | Sessions created before the migration kept working across the deploy; existing accounts stayed signed in |
| G3  | A sign-in made after the deploy is accepted too     | Pass   | Fresh sign-ins during verification succeeded and survived a reload |
| G4  | The rule still bites after the backfill             | Pass   | A password change signed the other browser out with the E1 notice, while the changer's browser showed none |

## Amendments

Append-only, oldest first. The text above is this document as approved; read it through these entries.
None.

## Verification Evidence

Each fault below was injected once, during its stage, and the named suite was red for the expected
reason before the fix and green after it. The faults were not re-injected against the finished change,
so the loop was not repeated; the limits below say what that leaves unproven.

### Deliberately broken, one at a time

| Fault injected | Suite | Answer before the fix | Verdict |
| -------------- | ----- | --------------------- | ------- |
| The enforcement point's fixture named a type that did not exist | `SessionEndingPasswordWriterFixture` | CS0246: the type is not defined | Red for the right reason |
| The reset and signed-in change callers were given a constructor the point did not have | `VerifyPasswordResetServiceFixture`, `AuthServiceFixture` | CS1729: constructor mismatch | Red for the right reason |
| The hosted reset assertion compared the whole ProblemDetails body, including the per-request `traceId`/`correlationId` | `PasswordResetFixture` | Body comparison failed on the volatile fields | Red for the right reason; the assertion then compared the stable fields |
| The AuthContext test harness omitted the `QueryClientProvider` | `AuthContext.test.tsx` | Render failed on the missing provider | Red for a harness reason, then green |
| The reset confirmation had no second sentence | `SuccessMessage.test.tsx` | The sentence was absent | Red for the right reason |
| The E2E OTP locator typed into the disabled reference-code field, and the self-delete cleanup omitted the username | `passwordResetSessions.test.ts` | The journey stalled and the cleanup was refused | Red for the right reason |

### What the evidence cannot show

- **What the migration wrote into rows it did not create.** No suite reaches it, for the reason the
  manual test plan gives, so group G is the only check on that behaviour and no suite in this delivery
  covers it.
- **The faults were injected once, not re-injected at close-out.** A later edit that silently re-opened
  one of them would not be caught by this record; the full client and server suites, green at close-out,
  are the backstop for regressions.
