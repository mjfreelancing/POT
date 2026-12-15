# PRD-0038 Password reset ends existing sessions — Discovery

> Scratch document. Not a PRD and not a durable record. Delete this file once
> `PRD-0038-password-reset-ends-existing-sessions.md` exists and has been approved.

**Feature ID:** 0038
**Last Updated:** 2026-11-25
**Status:** Planning

## Captured input

Raised as item **F-3** of the temporary backlog:

> **F-3 · A completed password reset leaves every existing session valid** — _PRD._
>
> - `AuthService.cs:311` is the only caller of `RevokeAllSessionsForUserAsync`, and it sits in the
>   signed-in password-change path. The reset-completion path revokes nothing and does not increment
>   `User.TokenVersion`, so a stolen session survives the reset the user performed to kill it.
> - **Cost of deferring:** the one action a user takes in response to a suspected compromise does not
>   disconnect the attacker.

The instruction that shaped the scope: _"we need to look at other areas such as signup and inviting
users to see if they also need to force a password reset."_ That survey found four flows that make a
server-generated password the account's stored credential. The obligation to replace such a password —
and the expiry of an unused invitation — is a separate rule and is being decided in PRD-0032. This
document covers only the rule that a change to a password has to end the sessions that predate it.

## Verified findings

- **Two doors, one intent, different outcomes.** A signed-in user changing their password goes through
  `AuthService.ChangePasswordAsync`, which revokes every session at line 311, increments
  `User.TokenVersion` at line 314 and commits once at line 316. A signed-out user who resets a forgotten
  password lands in `VerifyPasswordResetService.VerifyResetAsync`, which assigns
  `user.PasswordHash = otp.TempPasswordHash!` and saves. It revokes nothing and increments nothing.
- **No new password is ever submitted.** `POST /password-reset/verify` takes `Username`,
  `ReferenceCode` and `VerificationCode` and nothing else. The password that becomes the account's
  credential was generated at `OtpService.cs:135`, hashed at 136, and emailed in plain text. This is
  PRD-0032's subject; it is recorded here only because it means the reset path has no "new password"
  that the user chose.
- **A stolen refresh token survives indefinitely.** `AuthService.cs:330` sets the refresh expiry to
  `now.AddDays(RefreshTokenExpiryDays)`, and `AuthSessionService.RotateRefreshToken` (line 78) rewrites
  `ExpiresUtc` to a fresh value on every use. The window therefore slides and never closes, so
  revocation is the only thing that can end a session — an expiry will not do it.
- **`RevokeAllSessionsForUserAsync` has exactly one caller.** `AuthSessionService.cs:90` sets
  `RevokedUtc` on every unrevoked session of the user and returns a count without saving; the caller
  commits. `ChangePasswordAsync` is the only caller in `Source/Server`.
- **A live access token is not the problem; the refresh token is.** Access tokens live 15 minutes
  (`JwtService.cs:14`) and are already rejected when their embedded version is stale, which is what the
  `TokenVersion` increment in `ChangePasswordAsync` is for.
- **`Pot.App` cannot reach the session service.** `VerifyPasswordResetService` lives in `Pot.App`;
  `IAuthSessionService` lives in `Pot.AspNetCore`. The dependency runs the other way, which is the whole
  of the implementation difficulty and the reason question 6 exists.
- **Two documents state the opposite of the code.** `Docs/explanation/authentication.md:73` says every
  session is revoked on both paths, and `Docs/adr/ADR-0036-...md:75` records as a _Bad_ consequence that
  the reset path "touches neither the version nor the sessions". The second is accurate about the code
  and was written by an agent during a documentation re-organisation, so it records an observation
  rather than a decision: no Considered Option in ADR-0036 weighs revoking on reset.
- **`Docs/reference/auth-and-sessions.md` was wrong independently of this feature, and is now
  corrected.** Line 18 described `/password-reset/verify` as taking a new password, which it does not;
  it now names the username and the verification code. The "What revokes what" table at lines 76-84
  still has no password-reset row, which is an omission to fill once question 1 is answered.

## Draft problem statement

Draft, written to be corrected.

A user resets their password because they believe somebody else may have access to their account. It is
the one action available to them in response to a suspected compromise, and the one action whose value
depends entirely on it ending access that already exists. It does not. The reset replaces the password,
saves, and returns success; every session created before the reset stays valid, and its refresh token
keeps sliding forward in 30-day instalments for as long as somebody uses it.

The account already knows how to do this correctly. The signed-in change-password path revokes every
session and increments the version that makes already-issued access tokens useless. So the same intent,
reached through a different route, has opposite effects — and the route a worried user is most likely to
take, because they may no longer trust the device they are signed in on, is the route that does nothing.

## Scope sketch

**Appears in scope**

- What a completed password reset must end: every auth session for the user, and the version increment
  that invalidates access tokens already issued.
- Whether the rule is stated once, for any change to a stored password, so that a third path cannot be
  added later without inheriting it — rather than listed per route, which is how the gap arose.
- Whether the reset request itself, or any other credential-establishing administrative action, is
  subject to the same rule.
- What the user is told, in the interface and in the reset confirmation email, about other devices
  having been signed out.
- Where the revocation seam lives, given that the reset service and the session service are in
  different projects and the dependency cannot be reversed.
- The documents that become wrong or that stop being accurate: the ADR-0036 consequence bullet, the
  explanation page, the revocation table in the reference page, and the `AuthService` header comment
  that enumerates the global-revoke paths. The reference page's description of the reset request is
  already corrected, because it described something the endpoint never did.
- Automated coverage: a reset that completes must leave no refreshable session behind. No such test
  exists today.

**Appears out of scope**

- Obliging the user to choose their own password after a reset, or after an invitation or sign-up, and
  the expiry of an unused invitation — PRD-0032, which owns the whole lifecycle of a server-issued
  password.
- The OTP attempt counter that is never persisted on failure, so verification can be retried without
  limit — a separate backlog item.
- Logout leaving a session active when it cannot resolve the refresh token, and a replayed rotated
  token not revoking its session — a separate backlog item.
- A session-management screen listing and ending individual devices — no such surface exists and this
  document does not create one.
- The absence of an absolute lifetime on refresh tokens — a real weakness, but a distinct decision about
  how long a session may live rather than about what ends one.

## Clarifications

Settled before the rounds by the scope decision, so no question is spent on them:

- **This is not a policy choice.** The reset path is inconsistent with the change-password path it
  duplicates, and no document argues for the inconsistency. It is treated as a defect to close.
- **It is a separate PRD from PRD-0032.** Revocation needs no product decision and no schema change;
  forcing a change of password needs both. It does need one small client change — a sign-in message
  after an involuntary sign-out — but not the surface PRD-0032 will require. Bundling them would hold
  the security fix behind the larger discussion.
- **The migration question does not arise here.** Nothing in this feature needs a new column, so none is
  requested. If an answer to the rounds implies one, that will be raised before it is written.

Nothing else was unclear enough to change what the rounds ask.

## ROUND 1 — Functional requirements

> Answer inline after each `Answer:`. `unknown` is a valid answer, `n/a` drops the question, and
> `your call` accepts the recommendation. Add notes under `Other:` for a freeform answer.

### 1. What must a completed reset end?

- (a) Every session for the user, plus a `TokenVersion` increment — recommended, because it is what
  `ChangePasswordAsync` already does and it is the only thing that stops a refresh token that has no
  absolute lifetime
- (b) Every session, without the version increment — leaves live access tokens usable for up to 15
  minutes, which is the gap the version exists to close
- (c) Only sessions on other devices, sparing the current one — the reset is anonymous, so there is no
  current session to spare

Answer: A

### 2. Is the rule written once or per route?

- (a) Once: any write to the stored password ends every session and increments the version, enforced at
  a single seam so a future path cannot omit it — recommended, because listing routes is exactly how
  the reset path came to omit it
- (b) Per route: add the revocation to the reset path and leave `ChangePasswordAsync` as it is
- (c) Once, but as a rule stated in a document that reviewers must apply to new code — no enforcement

Answer: A

### 3. Does an administrative password change fall under the same rule?

- (a) Yes: any service that replaces a stored password ends that user's sessions — recommended, because
  otherwise the rule holds only for the paths that happen to exist today
- (b) No: only the two user-facing paths
- (c) Only if and when such an administrative path is added

Answer: A

### 4. What does the person whose session was ended see?

- (a) The ordinary rejection, with a message on the sign-in screen saying the password was changed, so
  they know why they were signed out — recommended, because a silent ejection is indistinguishable from
  a fault and the person may be the attacker wondering what happened
- (b) The ordinary rejection with no explanation
- (c) Nothing special; whatever the client already does on a failed refresh

Answer: A

### 5. Is the message different for the person who performed the reset?

- (a) No: the reset is anonymous, so a completed reset has no signed-in person to notify; the
  confirmation tells them other devices were signed out — recommended
- (b) The reset confirmation says nothing about sessions
- (c) The confirmation lists the devices that were ended

Answer: A

### 6. Where does the revocation live, given the projects?

- (a) An abstraction in `Pot.App` describing "end every session for this user", implemented beside the
  existing session service in `Pot.AspNetCore` — recommended, because it keeps reset logic where it is
  and gives both credential paths one seam
- (b) Move reset completion out of `Pot.App` into the auth service layer in `Pot.AspNetCore`
- (c) Have the app service work on `IAuthSessionRepository` directly

Answer: A

### 7. Does the rule reach the reset request as well as its completion?

- (a) Only on completion: the password does not change until the code is verified — recommended
- (b) Also when a reset is requested, ending sessions before the code is entered
- (c) On both, but only the second is treated as a security event

Answer: A

### 8. What is recorded when sessions are ended?

- (a) An information-level log naming the user and the number of sessions revoked, as
  `ChangePasswordAsync` does — recommended, because the count is the only signal that the rule ran
- (b) Nothing
- (c) A full audit record of each session ended, kept for later inspection

Answer: A

### 9. What is the automated proof?

- (a) A test that signs in, resets the password, and asserts the earlier refresh token is refused and
  that a token issued before the reset is rejected — recommended
- (b) A test that only asserts `RevokeAllSessionsForUserAsync` was called
- (c) No new test; existing coverage is judged sufficient

Answer: A

### 10. Are there flows that deliberately keep a session alive across a password change?

- (a) None known; if one exists it should be named before the rule is enforced — recommended
- (b) The current device should keep working after the user sets a new password
- (c) Unknown

Answer: A

## ROUND 2 — Clarifications

Four follow-ups from the ROUND 1 answers. All ten came back as the recommendation, so these check the
consequences rather than re-asking the decision.

### 11. How does the person who was signed out learn why?

Answer 4 asks for a sign-in message saying the password was changed. The refresh endpoint cannot say
that today: `AuthService.cs:258` returns `CreateAuthError()`, which at `:346-353` is the same "Invalid
username or password" an unknown refresh token gets. A revoked session and an expired one therefore look
identical to the client.

- (a) The server returns a distinct reason for a refresh token whose session was revoked, and the client
  shows it — most informative, but it tells a caller their token was once valid, and it adds a failure
  reason to the refresh contract
- (b) The client shows a fixed "you were signed out, which happens after a password change" only where
  it can tell a reset just completed — no contract change, but the message is wrong when a token merely
  expired
- (c) A generic "your session ended, sign in again" that names no cause — recommended, because it adds
  no enumeration hint and no contract change, and it still stops the ejection reading as a fault
- (d) Nothing; withdraw answer 4 and leave the rejection silent

Answer: C

### 12. Does the number of revoked sessions get logged, and does that change the change-password path?

The option chosen for answer 8 claimed `ChangePasswordAsync` already logs this. It does not: line 311
discards the count with `_ =`, and `RevokeAllSessionsForUserAsync` logs only the user id. Nothing records
how many sessions a password change ended. The question, restated without that error:

- (a) Both paths log the count, so `ChangePasswordAsync` changes too — recommended, because a silent rule
  is the one that gets removed by accident, and the two paths then behave identically
- (b) Only the reset path logs the count, leaving `ChangePasswordAsync` as it is — smaller change, but the
  two paths stay observably different, which is what this PRD set out to end
- (c) Neither logs it; the existing entry log naming the user is enough

Answer: A

### 13. Does a seam that every password write passes through include the invitation and sign-up flows?

Answers 2 and 3 put the rule on any write to a stored password. Three flows write one before any session
exists: `InviteUserService.cs:84`, `ResendInviteService.cs:72` and `VerifySignupService.cs:174`. Ending
the sessions of a user who has none is a no-op, so the effect is nil — but the obligation is not.

- (a) Yes, they pass through the seam and it is a no-op — recommended, because an exemption is a route a
  future path can hide behind, and the seam stays one thing
- (b) No: the seam covers only paths that replace an existing password, and the distinction is stated
- (c) Yes for invitation and re-send, which can hit an account that has signed in, but not for sign-up

Answer: A

### 14. Does one seam end the sessions and increment the version, or are there two?

Answer 6 names the abstraction "end every session for this user", which is revocation alone. Answer 1
also requires a `TokenVersion` increment, which is a write to `User` and its own save. Answer 2 promises
a seam a future path cannot omit, so the two effects have to be reachable from one call or the promise
is not kept.

- (a) One seam takes the user and does both — revoke, increment, save once — recommended, because it is
  what `ChangePasswordAsync:305-316` already does in sequence and it leaves nothing for a caller to forget
- (b) Two seams: one revokes sessions, a second increments the version, and the PRD requires callers to use
  both — more granular, and the thing answer 2 was trying to prevent
- (c) One seam revokes and returns, and the caller increments the version in its own transaction

Answer: A

## ROUND 3 — Clarifications

Two consequences of the ROUND 2 answers that change the code shape rather than the decision.

### 15. Does a deliberate sign-out show the same message as an involuntary one?

Answer 11 asks for a message naming no cause, which is a new client surface: nothing distinguishes the
two ways a session ends today. A refresh failure reaches `authTokenProvider.clearTokens()`, which calls
`logoutManager.logout()` with no reason, and a person clicking Sign out reaches the same `AuthContext`
handler. Both land on the sign-in page identically.

- (a) Only an involuntary sign-out shows it — recommended, because "your session ended, sign in again"
  immediately after someone clicked Sign out reads as a fault; `clearTokens()` gains a reason, the
  refresh-failure path passes one, and the sign-out path does not
- (b) Every sign-out shows it — no signal to carry, but the message appears where it is untrue
- (c) Only when a reset was completed in the same browser — narrowest, and it misses the case the
  message exists for: a session on another device

Answer: A

### 16. What does the seam do when there is no user row yet?

Answer 14 has the seam save, and answer 13 has the invitation and sign-up flows call it. In invitation
the account does not exist yet — `InviteUserService.cs:97` is where it is first persisted — so a seam
that increments the version and saves would be acting on an entity nothing is tracking.

- (a) It acts only when it found a session to revoke: no sessions, nothing changed, no save — recommended,
  because an account that has never signed in has no token to invalidate and the invitation path then
  inserts an untouched entity
- (b) It always increments and saves, and the invitation and sign-up flows call it after the row exists,
  moving those calls below their respective save
- (c) It never saves: it revokes, increments and returns the count, and every caller saves — contradicts
  answer 14, and is how both current call sites already work

Answer: A

## ROUND 4 — Clarifications

One follow-up. Answers 14 and 16 together decide where the save happens, and both call sites already end with
their own save after everything else has succeeded.

### 17. Does the seam save, and do the callers keep their own save?

Answer 14 chose one seam that revokes, increments and saves once. Answer 16 then made that save conditional on
having found a session to revoke. Both call sites already save at the end — `ChangePasswordAsync:316` and
`VerifyPasswordResetService:92` — so a seam that saves means two saves per password write, the second finding
nothing to write. The reset path's save is also the only thing that persists the one-time password as used, and
the user and one-time-password repositories share one `DbContext`, so whichever save runs first commits the
`Used` status too.

- (a) The seam saves and every caller keeps its own save — recommended, because it is what answer 16 already
  describes, the caller's save then writes nothing, and no caller can lose its password write when the seam
  finds nothing to revoke
- (b) The seam mutates and returns the count, and every caller saves once as both do today — one save per
  request, and the reset path keeps its save where the outcome is already known, but it reopens answer 14,
  which rejected this shape believing it was not what the code did
- (c) The seam saves and the callers stop saving — one save per request, but a completed reset for a user with
  no open session would persist neither the new password nor the `Used` status of the code, so the reset would
  report success and change nothing

Answer: A

## Open Questions

None yet. Anything answered `unknown` moves here with enough context to stand on its own.

## PRD Review

**Review date:** 2026-12-01
**Review outcome:** Revise before approval

### Approval blocker: Existing users must increment the token version when no session is found

The delivery PRD requires every password write to increment the user's token version, but it also
describes a complete no-op for the no-session case.

These rules need to be separated:

- A new entity that does not yet exist has no sessions and no credential version to invalidate. A
  no-op is appropriate for invitation and sign-up creation.
- An existing user with no currently found session still needs `TokenVersion` incremented, because a
  sign-in can read the old version and insert a session after the password write's session query.

The no-op should therefore apply to a user/entity that cannot have pre-existing sessions, not to an
existing user with a zero session count.

### Approval blocker: Add migration and backfill requirements

The delivery PRD requires every session to carry the user's token version, but it does not state the
migration and backfill deliverables needed to introduce that column.

Before approval, the delivery PRD should make explicit that:

- The session table receives a required credential-version column.
- Existing sessions are backfilled to the user's current version at deployment so the deployment does
  not end sessions that were already live.
- A migration is required.
- The migration/backfill is tested against an existing session and a session created after the change.
- Any alternative that avoids this schema change is described as such and resolved explicitly.

The associated architecture decision is currently proposed. It should be reviewed and approved alongside
the PRD or explicitly accepted by the delivery decision.

### Approval blocker: Add an explicit concurrent sign-in proof

The coverage plan proves session creation and refresh-time refusal separately. It does not yet prove
the adversarial interleaving that the feature is specifically meant to close:

1. Sign-in reads credential version V.
2. A password write increments the credential to V+1.
3. Sign-in inserts a session afterward.
4. The first refresh of that session is refused.

Before approval, the implementation should include one deterministic integration or concurrency test
that exercises this ordering. If an exact concurrent test is too nondeterministic, add a focused
fixture that stages the same state and commits in the same order, and make that fixture an explicit
requirement.

### Clarification: Define save and transaction semantics

The delivery PRD says the enforcement point saves and every caller also keeps its own save, so a
password write can commit twice.

This is not specific enough to approve as a reliability contract. The PRD should specify:

- Whether the save is conditional on an existing user/session.
- Whether the enforcement save is expected to persist password, OTP-used, and session changes in the
  same database context and transaction.
- How failure differs between the enforcement save and the caller save.
- Whether a caller save is permitted to find no pending changes.
- Whether `SaveAsync` on the shared context is itself the transaction boundary or whether an explicit
  transaction is required.

The implementation should not rely on whichever `SaveAsync` happens to run first being a sufficient
atomicity guarantee.

### Clarification: Define exact user-facing text

The delivery PRD defines only the meaning of the involuntary sign-out message and reset confirmation,
not their exact copy.

Before approval, record the exact approved text or a small, reviewable copy contract. Include:

- The generic session-ended message shown on the sign-in screen.
- Whether ordinary refresh expiry uses the same message.
- Deliberate sign-out behavior.
- The reset confirmation sentence or paragraph.

### Clarification: Carry an involuntary sign-out reason through the client

The current client routes both refresh failure and deliberate logout to the same local logout path.
The PRD needs a concrete mechanism that distinguishes them if involuntary and deliberate sign-out
must produce different behavior.

The mechanism should cover:

- Proactive refresh failure.
- Reactive refresh failure.
- Concurrent API calls while refresh is failing.
- A user clicking Sign out.
- Account or site deletion paths that already set explicit session notices.
- Avoiding stale or repeated session notices.

This should be implemented without changing the refresh response contract or adding a reason that
reveals whether a token was once valid.

## ROUND 5 — Clarifications from the PRD review

Five of the six review items need a decision here. The sixth is already answered by client code that
exists, and one item turns out to be a defect rather than a missing sentence: answer 16 generalised a
no-op past the case it was argued from, and the reading the delivery PRD carried leaves open the race
the feature exists to close.

### 18. Does a password write with no session to revoke still increment the token version?

Answer 16 chose "no sessions, nothing changed, no save", argued from the invitation flow, where the
account does not exist yet. The delivery PRD carried that into B3 ("it changes nothing when it found no
session to end") and into the coverage row for A4 ("nothing saved, count zero"), while A2 says the same
write increments the version and `ChangePasswordAsync:314` increments unconditionally today.

The generalisation loses the case F2 and F3 exist for. A user with no open session resets their password.
Someone holding the old one read the user at version V before the reset and inserts a session after it.
With the version unchanged at V, the session's recorded version equals the user's current version, so its
first refresh is accepted and the reset protected nothing. The increment is the only thing that refuses
that session, and it matters precisely because no session was found to revoke.

- (a) The seam always increments, the save stays conditional on having revoked something, and the caller's
  own save — which B5 already requires of every caller — persists the increment — recommended, because it
  closes the race without the seam having to know whether the account is new, and the invitation path then
  persists a row that differs from today's only in its version
- (b) The seam increments and saves unconditionally, and the invitation and sign-up calls move below their
  own insert — uniform, but those flows then write the user row twice
- (c) Keep the no-op as written and accept that only a reset that found a session is protected — smallest
  change, and leaves the case above open

Answer: A

### 19. Is the column's migration and backfill a stated requirement, or delivery's business?

The PRD says no session may end on deployment, but it says so only in Assumptions ("Existing session rows
can be given their user's current version in the same change that adds the column"), and no requirement,
coverage row or deliverable names a migration. ADR-0063 weighs the same thing from the cost side only.

The repository never generates a migration without an explicit request, so a requirement that does not
mention one leaves the backfill to whoever runs the deploy.

- (a) Add a requirement that the session row gains the version column through a migration that fills every
  existing row with its owner's current version, plus a coverage row naming a test that starts from a
  session created before the column existed — recommended, because the backfill is the difference between
  a deployment that ends every live session and one that ends none
- (b) Leave it in Assumptions and let delivery decide — less prose, and the same risk
- (c) Rely on ADR-0063 alone, since its option already names "a backfill that keeps live sessions alive
  across the deploy" — keeps the PRD about behaviour, but a reader of the PRD alone never learns a
  migration is owed

Answer: How would things change if the PRD could assume the migration would be run at during a scheduled maintenance window.

**Answering that.** It changes less than it looks, because the deployment blueprint already concedes both halves.
`Docs/Azure/Azure-Deployment-Notes.md:122-126` accepts downtime outright ("Cold starts and deployment downtime are
acceptable"), and `:138-142` already requires migrations to run before API and client startup. A window is therefore not
an assumption to invent; it is a written premise, and it is exactly the environment in which a backfill is cheap.

What the window genuinely removes is the **mixed-version hazard**: with the application stopped, no old-code session can
be created while new code is serving, so the rollout needs no dual write, no phased migration and no tolerance for rows
that predate the column. That is a real simplification and it belongs in the PRD's rollout wording.

What it does not change is the **decision**, for two reasons. First, "deployment downtime is acceptable" concedes
availability, not the ending of every signed-in person's session — those are different concessions, and the blueprint
makes only the first. Second, migrations running before startup is precisely why the backfill is nearly free: one
statement in the migration that adds the column, executed with nothing serving traffic. Dropping it saves no work and
spends a one-off, product-visible surprise — everybody signs in again after the deploy.

So the answer stays (a), with two refinements the window earns:

- the requirement names the mechanism as well as the outcome: the column arrives through an EF migration that fills every
  existing row with its owner's current version, and that migration runs before the API starts, which the deployment
  already guarantees;
- the coverage row starts from a session row with no version at all, as one created before the column existed, and asserts
  its next refresh is accepted.

If the one-off re-login is preferred instead, that is a legitimate product choice, but it must become a Decision row of
its own — "sessions that existed before this deployment end with it" — rather than remaining an assumption that quietly
says the opposite.

### 20. Is the race proved by one fixture, or by two rows that compose in the reader's head?

The coverage row for F1 stages the ordering — the version moves between the read that authenticated the
sign-in and the insert, and the session keeps the version from the read — and the row for F2 and F3 proves
a session recorded below the current version is refused. Neither asserts that the racing session's first
refresh is refused; that conclusion is left to a reader joining two rows.

- (a) Extend the F1 row into one fixture that stages the interleaving and then asserts that session's first
  refresh is refused — recommended, because the ordering is only stageable at unit level and the join is
  three lines in a fixture that already exists
- (b) Add a hosted integration test that inserts a session one version behind and asserts the refusal —
  closest to the review's wording, and it re-proves what the F2 row already proves
- (c) Name the composition in the PRD instead of testing it — no new test, and the proof stays an argument

Answer: A

### 21. What does the caller report when its save fails after the seam has committed?

Today `VerifyPasswordResetService:92` commits once, and that save persists the hash, the `Used` status and
anything else tracked. Once the seam saves, the seam's save is the one that commits the password, because
the new hash is already tracked when it runs; the caller's save then has nothing left to write. B5
describes that as "the second commit writes nothing", which is true of its content and not of its failure.

- (a) Accept it and state it in Known Risks: a failure in the caller's save after the seam committed
  reports a failure for a reset that already took effect — recommended, because the alternative is taking
  the save away from the seam, which is the shape answer 17 rejected, and the window is a commit with
  nothing pending
- (b) Take the save away from the seam and let each caller commit everything once, as both do today —
  removes the window and reopens where the save lives
- (c) Have the caller treat its own save failure as success once the seam has saved — removes the false
  report by suppressing a real one

Answer: A

### 22. What exact words does the person read?

E1 fixes the meaning ("their session ended and they must sign in again", naming no cause) and E3 fixes the
confirmation's content, but neither carries copy. A reviewer cannot approve wording that does not exist,
and the client already has a place to put it: `sessionNotice.ts` holds one message shown once on the sign-in
page, and `SuccessMessage.tsx:19` is the sentence E3 extends.

- (a) Approve this copy: notice "Your session ended. Sign in again to continue."; and after the reset
  confirmation's temporary-password sentence, "Any other device signed in to your account has been signed
  out." — recommended, because it matches the plain, cause-free tone of the sentence it sits beside
- (b) Leave the copy to delivery under E1 and E3 — no PRD prose, and the words are chosen by whoever
  writes the component
- (c) Supply different words here

Answer: A

### Items needing no question

- **The client's involuntary-sign-out plumbing (review item 6).** The mechanism exists:
  `sessionNotice.ts` exposes `setSessionNotice` and `takeSessionNotice`, the second clearing as it reads so
  the message cannot repeat, and `LoginPage` renders it. Account and site deletion already use it before
  clearing the session. What the change adds is one call in `authTokenProvider.clearTokens()` and the cause
  that distinguishes it from the deliberate paths, which E1, E2 and E4 already require and answer 15
  already decided. No behaviour is left open; only the wiring.
- **Ordinary expiry and deliberate sign-out (part of review item 5).** Known Risks already accepts that the
  message is generic and also appears on ordinary expiry, and E2 already says a deliberate sign-out shows
  nothing. Only the wording was open, which is question 22.
- **The concurrent-sign-in proof's second half (part of review item 3).** That a session below the current
  version is refused is already the F2 row; only the composition is open, which is question 20.
