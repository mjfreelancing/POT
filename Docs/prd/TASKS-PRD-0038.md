# TASKS — PRD-0038 Password reset ends existing sessions

> Temporary delivery plan. Never committed; delete when the PRD is Complete.

- PRD: `Docs/prd/PRD-0038-password-reset-ends-existing-sessions.md`
- Status: Planned
- Started: 2026-12-15
- Progress: 0/30

## UI testing checkpoints

| After    | What can be tested by hand                                                                                                  |
| -------- | --------------------------------------------------------------------------------------------------------------------------- |
| Stage 5  | Involuntary sign-out: sign in on two profiles, reset or change the password in one, and the other lands on sign-in with "Your session ended. Sign in again to continue." |
| Stage 6  | Reset confirmation: completing a reset shows "Any other device signed in to your account has been signed out."              |
| Stage 7  | Full two-jar journey in Playwright: reset in one jar signs the other out, generic message shown, confirmation sentence shown |

## Stage 1 — Session-ending password writer (enforcement point)

- Goal: introduce the single enforcement point — an abstraction in Pot.App implemented beside the session service in Pot.AspNetCore — that revokes every unrevoked session for a user and increments the version, saving once when it found sessions and logging the count.
- Touches: Pot.App (abstraction), Pot.AspNetCore (implementation + DI), Pot.AspNetCore.Tests (new fixture).
- Validation: `dotnet test Pot.AspNetCore.Tests/Pot.AspNetCore.Tests.csproj --filter "FullyQualifiedName~SessionEndingPasswordWriterFixture"` from `Source/Server`.
- Progress: 0/3 complete
- Notes: Additive; no existing path changes yet. Tests are red — the fixture names a class that does not exist.

- [ ] 1.1 **Tests (red)** — `Pot.AspNetCore.Tests/Concerns/Auth/Services/SessionEndingPasswordWriterFixture.cs`: another user's sessions untouched (A3); no session found → nothing saved by the point, count zero, version still moves (A4); a session found → revoked as an update and the count returned (A5); the point saves once when it found sessions and logs the count and user (B2, B3, D1, D2); a failed save propagates (B6).
- [ ] 1.2 **Green** — add the abstraction in Pot.App and the implementation in Pot.AspNetCore, register it in DI, implement revoke + increment + save-once + logging.
- [ ] 1.3 Run the targeted test and `dotnet format` the changed files; tick boxes.

## Stage 2 — Reset completion and signed-in change go through the point

- Goal: route the two existing password writes — reset completion (C1) and the signed-in change (C2) — through the point, closing the defect, and prove the reset path end to end.
- Touches: Pot.App (VerifyPasswordResetService), Pot.AspNetCore (AuthService), Pot.App.Tests and Pot.AspNetCore.Tests (fixtures), Pot.AspNetCore.Integration.Tests (PasswordResetFixture add, SessionBoundAccessTokenFixture modify).
- Validation:
  - `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~VerifyPasswordResetServiceFixture"`
  - `dotnet test Pot.AspNetCore.Tests/Pot.AspNetCore.Tests.csproj --filter "FullyQualifiedName~AuthServiceFixture"`
  - `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~PasswordResetFixture|FullyQualifiedName~SessionBoundAccessTokenFixture"`
- Progress: 0/4 complete
- Notes: This is where behaviour changes; the hosted tests are the real proof of reachability (B4). The signed-in path keeps its own save (B5).

- [ ] 2.1 **Tests (red)** — `VerifyPasswordResetServiceFixture` (add): reset calls the point, keeps its own save, and a failed point save leaves the caller's save unrun (C1, B1, B5). `AuthServiceFixture` (modify): the signed-in change calls the point, still revokes and increments, and records the count (C2). Hosted `PasswordResetFixture` (add): sign in, complete a reset, the earlier refresh is refused and the session row survives revoked (A1/C1). `SessionBoundAccessTokenFixture` (modify): a token issued before the write is rejected on its next request (A2).
- [ ] 2.2 **Green** — call the point from `VerifyPasswordResetService` and from `AuthService.ChangePasswordAsync` (replacing its inline revoke/increment), keeping each caller's save.
- [ ] 2.3 Run the targeted tests and `dotnet format` the changed files.
- [ ] 2.4 Tick boxes; summarize and state the UI is unaffected (server-only).

## Stage 3 — Invitation, re-sent invitation and sign-up completion pass through the point

- Goal: route the three credential-creating paths (C3) through the point so no password write is exempt.
- Touches: Pot.App (InviteUserService, ResendInviteService, VerifySignupService), Pot.App.Tests (three fixtures).
- Validation: `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~InviteUserServiceFixture|FullyQualifiedName~ResendInviteServiceFixture|FullyQualifiedName~VerifySignupServiceFixture"`
- Progress: 0/3 complete
- Notes: No session can exist on these paths; the point ends nothing but still moves the version. Invitation and sign-up call it on a new user, re-sent invitation on the existing `Pending` user.

- [ ] 3.1 **Tests (red)** — the three fixtures assert the point is called, no session is written, the version still moves, and each caller still saves once (C3, B1, B5).
- [ ] 3.2 **Green** — call the point from all three services before their single save.
- [ ] 3.3 Run the targeted tests and `dotnet format` the changed files; tick boxes.

## Stage 4 — A session is bounded by the credential version it was created under

- Goal: record the user's token version on every session and refuse a refresh whose recorded version has fallen behind (F1–F4); prove the refusal is the unchanged generic error (E4).
- Touches: Pot.Data (entity + migration, developer-generated), Pot.AspNetCore (sign-in capture + refresh check), Pot.AspNetCore.Tests (AuthSessionServiceFixture), Pot.AspNetCore.Integration.Tests (RefreshFixture, SessionBoundAccessTokenFixture).
- Validation:
  - `dotnet test Pot.AspNetCore.Tests/Pot.AspNetCore.Tests.csproj --filter "FullyQualifiedName~AuthSessionServiceFixture"`
  - `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~RefreshFixture|FullyQualifiedName~SessionBoundAccessTokenFixture"`
- Progress: 0/4 complete
- Notes: The schema change needs a developer-named and developer-reviewed migration (never generated unasked); the backfill fills existing rows from their owner's current version. The migration's one-time fill is only provable by hand (PRD group G) at close-out.

- [ ] 4.1 **Ask the developer** to add the migration for the new session credential-version column with the owner-version backfill; wait for it and review.
- [ ] 4.2 **Tests (red)** — `AuthSessionServiceFixture` (modify): the interleaving fixture records the version from the sign-in's read with no second user read, and a session recorded below the current version is refused (F1, F2). Hosted `RefreshFixture` (modify): an overtaken-version refresh is refused in the status and body it is refused with today (F2, E4). `SessionBoundAccessTokenFixture` (modify): a session at its owner's current version is accepted; one below is refused (F4).
- [ ] 4.3 **Green** — add the column to the session entity, capture the version from the sign-in read into the session, and compare the recorded version on refresh.
- [ ] 4.4 Run the targeted tests and `dotnet format` the changed files; tick boxes.

## Stage 5 — The involuntary sign-out notice (client)

- Goal: record the generic "Your session ended" notice on every involuntary end and none on a deliberate sign-out (E1, E2), reusing the existing once-only notice.
- Touches: `src/concerns/auth` (token provider, logout manager), `src/features/auth` (AuthContext, AccessTokenContext), client tests (token provider modify; AuthContext and AccessTokenContext add).
- Validation: `npm run test -- tests/concerns/auth/authTokenProvider.test.ts tests/features/auth/contexts/AuthContext.test.tsx tests/features/auth/contexts/AccessTokenContext.test.tsx` from `Source/Client/pot-react`.
- Progress: 0/3 complete
- Notes: The reason travels through the clear on the interceptor path and through the logout handler's parameter on the timer path; the load-time refresh records on its own.

- [ ] 5.1 **Tests (red)** — token-provider test: a failed refresh clears tokens and forwards the reason. AuthContext test: a proactive refresh failure records the notice before clearing, and a deliberate sign-out records none. AccessTokenContext test: a load-time refresh failure with a signed-in person's details held records the notice; with none held it does not.
- [ ] 5.2 **Green** — thread a reason through `clearTokens` → logout manager → `AuthContext.logout`, record the notice only for a reason, and record at the load-time refresh that concludes itself.
- [ ] 5.3 Run the targeted tests and lint/format the changed files; tick boxes; ask about the dev E2E suite.

## Stage 6 — The reset confirmation says other devices were signed out (client)

- Goal: add the second sentence to the reset confirmation (E3).
- Touches: `src/features/auth/passwordReset/components/SuccessMessage.tsx`, client test (SuccessMessage add).
- Validation: `npm run test -- tests/features/auth/passwordReset/components/SuccessMessage.test.tsx` from `Source/Client/pot-react`.
- Progress: 0/3 complete
- Notes: The server behaviour already exists from Stage 2; this is the surface that says it.

- [ ] 6.1 **Tests (red)** — SuccessMessage test asserts the confirmation says other devices were signed out.
- [ ] 6.2 **Green** — add the sentence to the confirmation.
- [ ] 6.3 Run the targeted test and lint/format; tick boxes; ask about the dev E2E suite.

## Stage 7 — End-to-end journey (client E2E)

- Goal: prove the whole journey across two cookie jars in Playwright, with the temporary password read from the mail sink.
- Touches: `e2e/tests/auth/passwordResetSessions.test.ts` (add).
- Validation: `npm run e2e:preflight`, then run the new spec in the dev config (opt-in; see the delivery skill) from `Source/Client/pot-react`.
- Progress: 0/2 complete
- Notes: The server prerequisite (Stage 2) and the client surfaces (Stages 5–6) must be in place first. The prodlike matrix runs once at completion, not here.

- [ ] 7.1 **Tests (red)** — the two-jar spec: one sign-in per jar over a provisioned identity; reset in one jar signs the other out with the generic message; the reset confirmation shows the new sentence.
- [ ] 7.2 **Green** — fix whatever the journey exposes and run the spec green.

## Completion

- [ ] C.1 Cross-reference every PRD requirement (A1–A5, B1–B6, C1–C5, D1–D2, E1–E4, F1–F4) and record where each is met
- [ ] C.2 Server: full build with analysis warnings cleared, plus the full suite
- [ ] C.3 Client: production build and full unit suite
- [ ] C.4 Client E2E prodlike matrix
- [ ] C.5 Coverage of every new or changed line and branch
- [ ] C.6 Manual test plan group G (the migration backfill) — executed by the human against the built stack, results recorded in the PRD
- [ ] C.7 PRD bookkeeping: requirement table, verification evidence, `Complete`, index row, delete this file
- [ ] C.8 Flip ADR-0063 to `accepted` and amend the documents the PRD made wrong; regenerate the ADR index

## Deferred / follow-up

- PRD-0032 (server-issued passwords are temporary) — a separate PRD, out of scope here.
- The migration's one-time backfill is proven only by hand (PRD group G), not by any suite.
