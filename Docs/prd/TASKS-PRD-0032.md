# TASKS — PRD-0032 Server-issued passwords are temporary

> Temporary delivery plan. Never committed; delete when the PRD is Complete.

- PRD: `Docs/prd/PRD-0032-server-issued-passwords-are-temporary.md`
- Status: In Progress
- Started: 2026-12-19
- Progress: 29/43

## UI testing checkpoints

| After   | What can be tested by hand |
| ------- | -------------------------- |
| Stage 7 | The choose-password page: a sign-up, reset or invitation link opens a page that asks only for the new password and its confirmation. Sign-up ends at "awaiting approval", reset and invitation end signed in. A used, expired or foreign link shows the flow's dead-link message. The sign-up and reset dialogs now say "check your email" instead of code entry. |
| Stage 8 | The users list shows `Expired` for an invitation that lapsed, with re-invite and delete actions; re-invite returns the row to `Pending`. |
| Stage 9 | No new surface — E2E specs only. The final prodlike gate is the checkpoint. |

## Stage 1 — The model can hold an account without a password, and a claimable link

- Goal: add the additive schema shape and app primitives the link work builds on, without changing any flow yet: a `LinkTokenHash` column on the one-time-password row, `OtpReason.Invitation`, `UserStatus.Expired`, an optional `UserEntity.PasswordHash`, and a cryptographically secure URL-safe link token that is stored only as a hash.
- Touches: `Pot.Shared/Enumerations/{UserStatus,OtpReason}.cs`; `Pot.Data/Entities/{OneTimePasswordEntity,UserEntity}.cs`; `Pot.Data/Repositories/Otp/{IOtpRepository,OtpRepository}.cs`; `Pot.App/Features/Auth/` (new link-token generator + hasher) and `Pot.App/Features/Otp/`; every `PasswordHash` consumer (`Pot.AspNetCore/Concerns/Auth/Services/AuthService.cs`, the delete-password `CheckPasswordIsCorrect` checks, `Pot.TestUtils/EntityFactory.cs`); tests in `Pot.Data.Tests/Repositories/Otp/`, `Pot.App.Tests/Features/Auth/`, `Pot.AspNetCore.Tests/Concerns/Auth/Services/`.
- Validation: `dotnet test Pot.Data.Tests/Pot.Data.Tests.csproj --filter "FullyQualifiedName~OtpRepositoryFixture"`; `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~LinkTokenGenerator"`; `dotnet test Pot.AspNetCore.Tests/Pot.AspNetCore.Tests.csproj --filter "FullyQualifiedName~AuthServiceFixture"`.
- Progress: 5/5 complete
- Notes: Schema change, recorded but not yet migrated — the model now carries `LinkTokenHash`, a nullable `PasswordHash` and two new enum values. No migration is generated here: the single migration is created and reviewed once, at Stage 6, so the code and temporary-password columns are dropped in the same migration that introduces the link, as the PRD decides. `PasswordHash` becoming nullable is a mechanical consumer update here; no account can yet actually be passwordless until the flows change.

- [x] 1.1 **Tests (red)** — `OtpRepositoryFixture`: find an active request by token hash; invalidate previous active requests; count failed attempts. A new `LinkTokenGenerator` fixture in `Pot.App.Tests`: at least 128 bits of entropy, URL-safe alphabet, deterministic hashing so the raw value is never the stored value.
- [x] 1.2 **Tests (red)** — `AuthServiceFixture`: a `null` password hash never matches a submitted password and is refused; the change-password and delete-password checks treat a missing hash as no match.
- [x] 1.3 **Green** — add the enums, the `LinkTokenHash` property, the nullable `PasswordHash`, the repository lookups, and the link-token generator + hasher; `IUserPasswordHasher.IsValidPasswordHash` accepts a nullable stored hash and returns `false` for it.
- [x] 1.4 Run the targeted tests and `dotnet format style`/analyzers on the changed files.
- [x] 1.5 Flag the schema change to the developer; no migration is generated yet — it is created and reviewed once, at Stage 6.

## Stage 2 — Sign-up mails a link; claiming sets the password and awaits approval

- Goal: the sign-up email carries a fifteen-minute single-use link and no password; claiming the link creates the account in `Approval` with the person's own password, sends the confirmation email, and a used, expired or mismatched link is refused.
- Touches: `Pot.App/Features/Auth/Signup/Request/*` and `Signup/Complete/*` (reworked into a claim); `Pot.App/Features/Otp/*`; a new claim operation under `Pot.AspNetCore/Features/Auth/Claim/` replacing the `signup/complete` request path; `Pot.RazorComponents/Models/EmailOtpInfo.cs` and `Emails/Signup/*`; a new password-set confirmation email model/template; `Pot.EmailSender` (`EmailType`, dispatch).
- Validation: `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~Signup"`; `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~ScenarioProvisioningFixture"`.
- Progress: 4/4 complete
- Notes: The confirmation email (D4) is introduced here and reused by Stages 3 and 4. Email copy is proposed in this stage and needs owner approval before it ships (D3).

- [x] 2.1 **Tests (red)** — `Pot.App.Tests`: the sign-up email carries a link and no password or code; a successful claim creates an `Approval` account whose hash verifies the submitted password and queues the confirmation email; a used, expired or mismatched token is refused; attempts are throttled.
- [x] 2.2 **Green** — issue the link on request, claim it with the submitted password, build the account, and send the sign-up link email and the confirmation email; wire the claim operation to the endpoint.
- [x] 2.3 Run the targeted tests and `dotnet format` on the changed files; regenerate the committed OpenAPI document (the build rewrites it).
- [x] 2.4 Propose the sign-up email and dead-link copy to the owner for approval.

## Stage 3 — Reset mails a link; claiming sets the password and signs the person in

- Goal: the password-reset email carries a fifteen-minute single-use link and no password; claiming it sets the person's own password, ends existing sessions, and signs them in; the current password stays valid until the claim.
- Touches: `Pot.App/Features/Auth/PasswordReset/Request/*` and `PasswordReset/Verify/*` (reworked into the claim); the claim operation's reset branch; `Pot.RazorComponents/Models/EmailChangePasswordInfo.cs` and `Emails/ChangePassword/*`.
- Validation: `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~PasswordReset"`; `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~PasswordResetFixture"`.
- Progress: 4/4 complete
- Notes: Reuses the Stage 2 claim operation and confirmation email; the reset branch signs in through the existing token/session writer path, and the claim handler signs the person in via `IAuthService`.

- [x] 3.1 **Tests (red)** — `Pot.App.Tests`: the reset email carries a link and no password or code; a claim writes the submitted password hash, ends sessions and moves the token version; the pre-claim password stays valid until the claim (B4); a used, expired or mismatched token is refused.
- [x] 3.2 **Green** — issue the link on request (keeping the enumeration-safe answer for an unknown username), claim it to set the password and end sessions, and sign the person in; send the link email and confirmation email.
- [x] 3.3 Run the targeted tests and `dotnet format` on the changed files; confirm the OpenAPI document regenerates.
- [x] 3.4 Propose the reset email and dead-link copy to the owner for approval.

## Stage 4 — Invitation and re-send mail a seven-day link; claiming enables and signs in

- Goal: the invitation and re-sent invitation emails carry a seven-day single-use link and no password; the invited account exists with no password until claimed, and claiming enables it and signs the person in; re-sending invalidates the previous link.
- Touches: `Pot.App/Features/Users/Invite/*` and `Users/ResendInvite/*`; the claim operation's invitation branch; `Pot.RazorComponents/Models/EmailInvitationInfo.cs` and `Emails/Invitation/*`; the integration `ScenarioProvisioner` and `CapturingEmailWriterExtensions` (read the link instead of a password).
- Validation: `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~Invite"`; `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~ScenarioProvisioningFixture"`.
- Progress: 4/4 complete
- Notes: This is where a real passwordless account first appears (invite creates `PasswordHash = null`). The claim enables `Pending` and signs in, mirroring today's auto-enable on first login. The OTP row still records a throwaway temporary-password hash until Stage 6 drops those columns.

- [x] 4.1 **Tests (red)** — `Pot.App.Tests`: the invitation email carries a seven-day link and no password; an invited user has no password until claimed; claiming sets the password, enables the account and signs in; re-sending issues a fresh link and the previous one stops working.
- [x] 4.2 **Green** — invite and re-send issue invitation links instead of a temporary password, and the claim's invitation branch sets the password, enables the account and signs in.
- [x] 4.3 Update the integration scenario provisioner and the capturing-email link reader; run the targeted tests and `dotnet format`; confirm the OpenAPI document regenerates.
- [x] 4.4 Propose the invitation email copy to the owner for approval.

## Stage 5 — Unused invitations expire into `Expired`, are notified, and can be re-invited

- Goal: an invitation unused after seven days moves the account to `Expired` through the existing background sweep, the invited person is emailed and the administrator sees the state; re-invite returns it to `Pending` with a fresh link; a link past its lifetime is refused at claim time even before the sweep runs.
- Touches: `Pot.App/Features/Otp/*` and the expiry sweep path (`Pot.AspNetCore/Features/Workers/ExpiredOtpCleanupWorker.cs` or an `InvitationExpiryService` it drives); `Pot.App/Features/Users/ResendInvite/*` (allow re-invite from `Expired`); the claim's expiry enforcement.
- Validation: `dotnet test Pot.App.Tests/Pot.App.Tests.csproj --filter "FullyQualifiedName~Expired|Invite"`; `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~PasswordResetFixture"` for the refusal-at-claim path.
- Progress: 4/4 complete
- Notes: An `InvitationExpiryService` (`Pot.App/Features/Users/InvitationExpiry/`) is driven by the sweep ahead of the generic OTP expiry; it moves a lapsed `Pending` account to `Expired` and queues a new `InvitationExpired` email exactly once. Re-invite accepts `Expired` and returns the account to `Pending`. The claim now refuses an active link whose lifetime has passed by comparing `ExpiryUtc` directly, leaving the row active so the sweep can still move the account. No schema change: `Expired` is a stored-by-name enum value.

- [x] 5.1 **Tests (red)** — `Pot.App.Tests`: a `Pending` invitation past its lifetime moves to `Expired` and queues the expiry email; re-invite from `Expired` returns to `Pending` with a fresh link; a claim past the lifetime is refused as expired without waiting for the sweep.
- [x] 5.2 **Green** — drive the invitation expiry and its email from the sweep, extend re-send to re-invite an `Expired` account, and enforce lifetime at claim.
- [x] 5.3 Run the targeted tests and `dotnet format` on the changed files.
- [x] 5.4 Propose the expiry email copy to the owner for approval.

## Stage 6 — Sign-in speaks for accounts with no password; the code and temporary password are retired

- Goal: signing in with a password for an account that has none is answered per the account's state (a live-invitation `Pending` points at its link; an invalidated or `Expired` invitation is told to be re-invited) rather than reading as a wrong password; the six-digit code and temporary-password columns and generators are removed.
- Touches: `Pot.AspNetCore/Concerns/Auth/Services/AuthService.cs` and `Features/Auth/Login/*`; delete `Pot.App/Features/Auth/{OtpGenerator,PasswordGenerator,VerificationServiceBase}.cs` and the code/ref-code plumbing; drop `OtpCode`, `RefCode`, `TempPasswordHash` from `Pot.Data/Entities/OneTimePasswordEntity.cs`; update every remaining reference.
- Validation: `dotnet test Pot.AspNetCore.Tests/Pot.AspNetCore.Tests.csproj --filter "FullyQualifiedName~AuthServiceFixture"`; `dotnet test Pot.AspNetCore.Integration.Tests/Pot.AspNetCore.Integration.Tests.csproj --filter "FullyQualifiedName~LoginFixture"`; `dotnet build pot.sln -c Debug --nologo --verbosity minimal`.
- Progress: 4/4 complete
- Notes: Schema change — the developer added and reviewed `20261221113500_RemoveOtpRefPasswordHashColumns`, which drops the code and temporary-password columns (the link columns were introduced by `AddCredentialLinkToken`, so this is the same-migration step the PRD decided). The login answer must not reveal whether an account exists. Login now returns a `LoginOutcome` (`Success`, `Approval`, `InvitationLink`, `InvitationExpired`) rather than a bare token/null; the retired generators, verification base, code/reference-code plumbing, and the three columns are removed from the model, repository and OTP service. `AuthServiceFixture`, `LoginFixture`, the full server build, the full server suite, and `dotnet format` are all green.

- [x] 6.1 **Tests (red)** — `AuthServiceFixture`/`LoginFixture`: a passwordless account with a live invitation is answered as "use your invitation link", a passwordless `Expired` account as "invitation lapsed, ask to be re-invited", and neither reads as "invalid username or password". The `AuthServiceFixture` tests were run red (failed on `IsSuccess`) before the branch, then green; the `LoginFixture` tests passed once the migration dropped the columns.
- [x] 6.2 **Green** — branch login on the account's state for passwordless accounts, remove the retired generators and verification base, and drop the retired columns.
- [x] 6.3 Ask the developer to add and review the single migration that introduces the link and drops the retired columns; run the targeted tests, the full server build, and `dotnet format`. Migration `20261221113500_RemoveOtpRefPasswordHashColumns` added and reviewed by the developer; `LoginFixture` 4/4, full suite 1332 passed, build 0 errors, format clean.
- [x] 6.4 Regenerate and confirm the committed OpenAPI document.

## Stage 7 — Client: the choose-password page and the changed sign-up, reset and invitation hooks and copy

- Goal: a link opens one claim page per flow that asks only for the new password and its confirmation; no referrer carries the token and no third-party resource loads; the sign-up and reset dialogs switch from code entry to "check your email" guidance; request-time copy states the fifteen-minute lifetime.
- Touches: `Source/Client/pot-react/src/routes/AppRoutes.tsx` (anonymous claim routes); a new `features/auth/claim/` page + form; `api/hooks/useSignup.ts`, `usePasswordReset.ts`, and a new claim hook; `features/auth/signup/*` and `features/auth/passwordReset/*` dialogs and flows; remove `features/auth/shared/components/OtpVerificationForm.tsx` and its types; tests under `Source/Client/pot-react/tests/`.
- Validation: `npm run test -- <changed spec files>` from `Source/Client/pot-react`; `npm run type:check`; `npm run lint`.
- Progress: 4/4 complete
- Notes: The claim page sets `Referrer-Policy: no-referrer` and loads no third-party resource (A8). Per-flow dead-link copy (A3) lives here and is recorded in the PRD `## Copy` section. Copy needs owner approval (D3). Scope addition: the login page now renders the Stage 6 `InvitationLink`/`InvitationExpired` sign-in outcomes (the server returned them as HTTP 200 with a message, and the client type/`LoginPage` still only knew `Success`/`Approval`), so E1 reads correctly in the UI.

- [x] 7.1 **Tests (red)** — the claim page renders only the password + confirmation fields and submits the token and password; each flow's success and dead-link outcomes render their copy; the dialogs show "check your email" and no code entry. Dialog tests were written against the old code path and fail until the dialogs switch; claim-page and login-status tests are new coverage.
- [x] 7.2 **Green** — build the claim page and routes, the claim hook, and rework the sign-up and reset dialogs and hooks; remove the OTP verification form. Also handle the new login sign-in statuses.
- [x] 7.3 Run the client tests, type check and lint; fix everything reported. 181 test files / 1022 tests pass; `tsc -b` clean; `eslint` clean.
- [x] 7.4 Propose the client request-time and dead-link copy to the owner for approval — recorded in the PRD `## Copy` section.

## Stage 8 — Client: the users list shows `Expired` with re-invite and delete

- Goal: an account whose invitation expired is shown as `Expired`, distinguishable from a live invitation, with re-invite and delete actions; re-invite returns it to `Pending`.
- Touches: `Source/Client/pot-react/src/data/siteUser.ts` (status enum), `features/users/components/{UserStatusBadge,UserActions,UserMobileCard}.tsx` and `UsersTable.tsx`/`UserCardGrid.tsx`; the resend hook; tests under `Source/Client/pot-react/tests/`.
- Validation: `npm run test -- <changed spec files>` from `Source/Client/pot-react`; `npm run type:check`; `npm run lint`.
- Progress: 0/3 complete
- Notes: Re-invite reuses the resend-invitation mutation the server now allows from `Expired`.

- [ ] 8.1 **Tests (red)** — an `Expired` user renders a distinct badge and offers re-invite and delete; re-invite success returns the row to `Pending`.
- [ ] 8.2 **Green** — add the status value, badge styling and actions; surface re-invite for `Expired`.
- [ ] 8.3 Run the client tests, type check and lint; fix everything reported.

## Stage 9 — E2E: the mail helper reads the link and the journeys follow it

- Goal: the E2E mail helper reads the link instead of a code or password, and the sign-up, reset and invitation journeys (link → password → the flow's outcome), invitation expiry and re-invite, the dead-link messages and the email copy are exercised end to end.
- Touches: `Source/Client/pot-react/e2e/helpers/mail.ts` (add a link reader, retire the code/password readers), the sign-up/reset/invitation specs, the expiry and re-invite specs, and any spec that read a temporary password or code.
- Validation: `npm run e2e:preflight` then `npm run e2e:all:dev` from `Source/Client/pot-react` (dev gate); the prodlike gate runs at completion.
- Progress: 0/3 complete
- Notes: This stage changes no product code; the prodlike suite is the completion gate and replaces the per-stage dev-E2E question here.

- [ ] 9.1 **Tests (red)** — update the mail helper and rewrite the journeys against the new product behaviour (they fail against the old product until Stages 1–8 land).
- [ ] 9.2 **Green** — run the dev E2E suite and fix what the journeys surface.
- [ ] 9.3 Record the run evidence; report the result.

## Completion

- [ ] C.1 Cross-reference every PRD requirement (A1–A9, B1–B4, C1–C5, D1–D4, E1) and record where each is met
- [ ] C.2 Server: full build with analysis warnings cleared (never edit a migration; suppress selectively) and the full suite
- [ ] C.3 Client: production build (`npm run build`) and the full unit suite
- [ ] C.4 Client E2E: the prodlike matrix
- [ ] C.5 Coverage of every new or changed line and branch
- [ ] C.6 Manual test plan `Not required` — walk its suite table and confirm each named suite is written and passing
- [ ] C.7 PRD bookkeeping: requirement table, verification evidence, `Complete`, index row, delete this file
- [ ] C.8 Flip ADR-0064 to `accepted`, amend the documents it made wrong, and regenerate the ADR index

## Deferred / follow-up

- Copy approval (D3) — proposed in Stages 2–4 and 7; owner approves before the work ships.
- The single migration (add `LinkTokenHash`/nullable `PasswordHash`/enum values, drop the code and temporary-password columns) — generated and reviewed by the developer, never by the agent.
- Rename the OTP vocabulary after this PRD is Complete — `OneTimePasswordEntity` → `CredentialLinkEntity`, `OtpReason` → `CredentialLinkReason`, `OtpStatus` → `CredentialLinkStatus`, `IOtpService`/`OtpService` → `ICredentialLinkService`/`CredentialLinkService` (or `CredentialLinkIssuer`), `UserOtpData` → `IssuedCredentialLink`, `ExpiredOtpCleanupWorker` → `ExpiredCredentialLinkWorker`. Needs its own small migration (table rename + enum values stored by name), and a light touch-up of ADR-0064's "one-time-password row" phrase. Out of PRD-0032 scope; owner to schedule.
