# Pending work

**Status:** temporary working list. One bullet per open item, in the order worth tackling them. Delete
this file once the list is empty; a finished item is deleted rather than marked done.

**Where the detail went.** This list replaces four root-level working documents that were written by
earlier agents and are now deleted: `ADR-REVIEW-EDITS.md`, `DECISIONS-TO-DISCUSS.md`,
`DOCS-REORGANISATION-PLAN.md` and `DOCS-WORK-LISTS.md`. Their full text stays in git:

```powershell
git show 23ba03ba:ADR-REVIEW-EDITS.md
```

Every item keeps the label it had in those files (`F-n` for a review finding, `DD-n` for a decision
brief), so a detail that is not repeated here can be looked up by searching that commit.

**Kinds of change.** Each item says which it needs:

| Kind             | Meaning                                                                    |
| ---------------- | -------------------------------------------------------------------------- |
| **Direct edit**  | A correction that changes no behaviour; no PRD needed.                     |
| **PRD**          | Changes behaviour or code, so it goes through discovery and delivery.      |
| **Owner only**   | Needs a human: a portal, a credential, a database, or a decision I cannot make. |
| **Ask first**    | The work is clear but where it belongs, or which route it takes, is not. |

**Open PRDs are not repeated here.** Requirements that already have a PRD live in
[Docs/prd/README.md](Docs/prd/README.md); this file only holds what has no PRD and no other home.

**One exception.** [Section 5](#5-the-queue-after-prd-0038-is-approved) records the order of the work
that follows PRD-0038, including PRDs that do not exist yet. It is there because that order was decided
in conversation, which leaves no trace once the session ends.

---

## 1. Security and correctness in the code

- **F-3 · A completed password reset leaves every existing session valid** — *PRD-0038, discovery open.*
  - `AuthService.cs:311` is the only caller of `RevokeAllSessionsForUserAsync`, and it sits in the
    signed-in password-change path. The reset-completion path revokes nothing and does not increment
    `User.TokenVersion`, so a stolen session survives the reset the user performed to kill it.
  - **Cost of deferring:** the one action a user takes in response to a suspected compromise does not
    disconnect the attacker.
  - **Raised as [PRD-0038](Docs/prd/PRD-0038-password-reset-ends-existing-sessions-discovery.md).** The
    survey it prompted found four flows — reset, sign-up, invitation and re-sent invitation — that make a
    server-generated password the stored credential, and none obliges the recipient to replace it. That
    obligation, and the expiry of an unused invitation, went to
    [PRD-0032](Docs/prd/PRD-0032-server-issued-passwords-are-temporary-discovery.md), which was broadened
    from invitations alone. This item keeps only the revocation rule, which matters because a refresh
    token has no absolute lifetime: `AuthService.cs:330` sets 30 days and
    `AuthSessionService.RotateRefreshToken` rewrites `ExpiresUtc` on every use.
  - **Must change with this PRD, not before it.** Two places describe today's behaviour accurately and
    become wrong the moment this PRD lands, so each is edited as part of it rather than now:
    `Docs/adr/ADR-0036-access-tokens-are-rejected-once-their-session-or-user-version-changes.md:75-79`
    records the gap as a *Bad* consequence, and `AuthService.cs:70-72` enumerates the global-revoke paths
    as only `ChangePasswordAsync` and a future logout-all. Editing either today would make it wrong in
    the opposite direction until the code catches up.

- **F-4 · Logout can leave the session active** — *PRD.*
  - `AuthService.cs:194-227` revokes the session only when it can resolve the refresh token *and* the
    handler identified the user; `Features/Auth/Logout/Handler.cs` skips the service entirely when
    `GetMeInfoAsync` returns null, then clears the cookie anyway.
  - On the interceptor-failure path the client clears the token before it posts `/auth/logout`, which
    is the case that lands in that branch.
  - A replayed, already-rotated refresh token is refused but does not revoke the session, so there is
    no theft signal. The intended behaviour was PRD-0002's OQ-4, which was never implemented.
  - **Cost of deferring:** a logout the user believes happened may not have.

- **F-6 · Sign-up answers `UsernameTaken`, which undermines password-reset's anti-probing** — *PRD.*
  - `VerifySignupService.cs:43-56,109,155` and `RequestSignupService.cs:49-56` return a distinct
    `OutputStatus.UsernameTaken`. Password reset goes to trouble to avoid telling a caller whether a
    username exists; sign-up tells them.
  - **Cost of deferring:** the enumeration protection has a hole next to it, in the flow an attacker
    would use instead.
  - **Ask yourself first:** is the sign-up answer deliberate? Telling a new user their chosen username
    is taken is genuinely useful, so this may be an accepted trade-off that simply needs recording.

- **F-7 · Throttling of one-time code requests is weaker than ADR-0024 describes** — *PRD.*
  - The attempt limit is enforced. `VerificationServiceBase` increments `AttemptCount` and sets
    `Failed` on the third wrong code, and both verify services call `SaveAsync` on every outcome,
    because the invalid, expired and too-many-attempts outputs are `EnrichedResult.Success` carrying
    a status rather than failures. `OtpService.HasReachedRateLimitAsync` therefore does trip.
  - The account-level count is the weak part: `CountFailedRequestsForUsernameAsync` filters on the
    code's `CreatedUtc` within five minutes of the failure, and a code lives fifteen minutes, so
    failures made more than five minutes after issue are never counted.
  - Requesting a new code has no application-layer throttle. `AddOtpDataForUserAsync` invalidates the
    previous active code and issues a fresh one, so every request brings a new three-attempt budget.
  - The HTTP rate limiter is the only throttle on requests, and its counters are per replica while the
    API allows up to ten (ADR-0032, "Known scale-out risks"), so ten replicas give roughly ten times
    the configured allowance.
  - ADR-0024 now describes the limits as they actually run, and its More Information records the three
    gaps above, so the defect is documented rather than hidden behind an accepted record.
  - No test references `AttemptCount` or the too-many-attempts result, so the limit's real behaviour
    is unproven either way.
  - **Cost of deferring:** guessing is bounded by three attempts per code, three failed codes per five
    minutes and the HTTP request limit, which is weaker than ADR-0024 and DD-08 assumed, but not
    unlimited.

- **F-8 · API failures never reach the query library** — *PRD.*
  - Hooks return failures as values, so TanStack Query's error state, retries and error boundaries
    never see them and a failed query is cached as a success-shaped value. `retry` is configured in
    exactly one place (`useMe.ts:24`, `false`).
  - The same mechanism means a 429 is never retried, which ADR-0053 turns into a rule — but nothing
    configures or tests the rule.
  - **Cost of deferring:** the framework's error machinery is decorative on every screen, and a rule
    the ADRs state has no enforcement.

- **F-9 · The auth axios instance never gets the timeout** — *Direct edit, small.*
  - `src/api/authClient.ts:16` calls `axios.create()` while the module graph is still being evaluated.
    `src/api/axios.ts:10-16` sets `axios.defaults.timeout` from `VITE_API_TIMEOUT_MS` (30 s in `.env`),
    but it runs from `src/main.tsx:14`, after that. `axios.create()` snapshots `axios.defaults` at the
    moment it is called, so the auth instance keeps the library default of `0` — no timeout.
  - Not a guess: reproduced against the pinned axios 1.20.0 (`axios.create()` then setting
    `axios.defaults.timeout` leaves the instance at `0`). `authClient` is reached from `main.tsx` through
    `@/concerns` → `concerns/auth/authTokenProvider.ts` → `@/api/services/authService`, so the import
    definitely happens first.
  - Every other request does have the 30 s timeout. Only the auth instance — the refresh path that
    everything else queues behind — can wait indefinitely.
  - **Cost of deferring:** a hung refresh looks like a frozen app with no error to show, and it is the one
    call whose hanging blocks all others.

- **F-11 · The role-assignment transaction does not protect the last-admin check** — *PRD.*
  - `Pot.App/Features/Users/UpdateRoles/UpdateUserRolesService.cs:46` opens a transaction at the default
    Read Committed level, runs the pre-update checks, then saves once at line 78 and commits at line 80.
    The last-admin guard,
    `Pot.App/Features/Users/UpdateRoles/EntityChecks/Checks/CheckRemovingAdminLeavesAnAdministrator.cs`,
    counts administrators inside that window. Two concurrent requests removing two different admins can
    both see a count above one and both commit.
  - Not reproduced; the shape is unambiguous from the code.
  - **Cost of deferring:** the system can be left with no administrator, which is recoverable only by
    hand.

- **F-10 · Importing one site's export into another site may fail on the `RowId` unique index** —
  *PRD.*
  - `Pot.Data/Entities/EntityBase.cs:5` declares `[Index(nameof(RowId), IsUnique = true)]`, which spans
    every site, while `Pot.App/Features/Maintenance/Import/ImportDataService.cs` reads and writes `RowId`
    as part of the row payload. A second site importing an export that already exists therefore collides
    on a value it has no way to change.
  - Structurally verified; not reproduced.
  - **Cost of deferring:** the one flow that uses it is an owner-only recovery path, so the first
    person to hit it is already having a bad day.

## 2. Contract and test coverage

- **F-12 · The OpenAPI contract declares `429` on no endpoint** — *PRD.*
  - `contracts/openapi/v1.json` has no `"429"` response at all, although every grouped endpoint can
    return one.
  - **Cost of deferring:** a client generated from the contract cannot see throttling coming, and
    ADR-0053's rule is invisible in the published surface.

- **F-13 · The prodlike Playwright config has drifted from the dev config** — *Direct edit.*
  - Three of its four projects run test files the dev config deliberately excludes:
    - `edge` (`playwright.prod.config.ts:87-98`) lacks `**/dashboard/quickActions.test.ts`, which
      `playwright.config.ts:159-166` excludes with the reasoning that it collides when run on two
      projects against one shared database. `edge` runs `browserName: 'chromium'`, so the reasoning holds
      identically.
    - `mobile-chrome` and `mobile-safari` (`playwright.prod.config.ts:100-124`) lack both
      `**/dashboard/quickActions.test.ts` and `**/rendering/shortLandscapeScroll.test.ts`, which
      `playwright.config.ts:170-200` excludes — the latter because it overrides the viewport to a short
      landscape size and so is a desktop layout.
  - No `expect` block, so web-first assertions use Playwright's 5 s default instead of the dev config's
    10 s (`playwright.config.ts:61-65`, whose comment says cold-browser first loads exceed 5 s). The
    prodlike config *does* already match the dev config's 60 s per-test `timeout`
    (`playwright.prod.config.ts:9-11`) — so this is the one value that was carried over and the assertion
    timeout that was not.
  - The `**/feedback/errorBoundary.test.ts` ignore is **not** drift: the prodlike config excludes it from
    all four projects on purpose, because a built client serves hashed chunk names
    (`playwright.prod.config.ts:76-82`). Leave it.
  - **Cost of deferring:** the suite that is the completion gate (ADR-0041) runs a different selection
    than the one the tests were written against, and can reuse rows across projects.

- **F-14 · Two Setting index problems** — *Direct edit, needs a database look first.*
  - `IX_Setting_Global_Category_Key` can never match a row. The migration creates it as
    `CREATE UNIQUE INDEX … ON "Setting" ("Category", "Key") WHERE "SiteId" IS NULL`
    (`20251005015830_AddSettingEntity.cs:64-69`), but `SettingEntity.SiteId` is a non-nullable `int`
    (snapshot line 439-440), so no row can have a null one. It costs a write on every setting change and
    enforces nothing.
  - The sibling `IX_Setting_SiteId_Category_Key` (same migration, lines 56-62) is also partial,
    `WHERE "SiteId" IS NOT NULL`, and the model snapshot records it **without** a filter
    (`PotDbContextModelSnapshot.cs:453-454`). The database and the model therefore disagree, so the next
    generated migration will want to drop and recreate it unfiltered, and it does not record the index as
    the code intends.
  - Both live only in that one migration — no later migration touches them — but the `DOWN` at lines
    75-77 drops them, so a rollback and re-apply is the only way a database differing from the migration
    would show up. Read the live catalog (`pg_indexes` for `Setting`) before writing the fix.
  - **Cost of deferring:** a write-costing index that matches nothing, and a snapshot that will silently
    drop the filter as soon as anyone generates a migration.

- **F-20 · PRD-0031 D1 overclaims what the isolation canary covers** — *Direct edit.*
  - D1 says "for every destructive action, a canary tenant's fingerprint is unchanged"; the
    `IsolationFixture` covers three routes.
  - **Cost of deferring:** a reviewer reading the requirement believes coverage that does not exist.

## 3. Documentation that states something false

- **F-16 · Two places say a 429 always carries `Retry-After`** — *Direct edit.*
  - The header is written only when the lease exposes retry metadata:
    `RateLimiterOptionsSetup.cs:28-37` guards it with `TryGetMetadata`, and
    `ApiDetailErrorFactory.CreateTooManyRequests(retryAfterSeconds)` takes a nullable. An authenticated
    rejection therefore carries neither the header nor a wait in the problem details.
  - Claims to correct: `Source/Server/DEVELOPER.md:280` ("answers `429` with a `Retry-After` header and
    the wait time in the problem details") and `:3678` ("429 Too Many Requests with `Retry-After`
    header").
  - Already correct, leave alone: PRD-0030 B8 says "when it is known" (line 79); DEVELOPER.md:3551 and
    `:3614` describe where the header comes from, not that it always exists; `:3705` and `:3713` are a
    worked example. PRD-0014 is right too — its requirements say "when the lease exposes `RetryAfter`
    metadata" (line 34) and OQ-7 records the authenticated exception.
  - **Cost of deferring:** a client author trusts a header that is sometimes absent, which is the same
    bug PRD-0014 exists to prevent.

- **F-19 · Six code comments that describe code that is no longer there** — *Direct edit.*
  - `playwright.config.ts:94-95` and `playwright.prod.config.ts:41-42` both say "no mail is delivered".
    It is: `playwright.globalSetup.ts:18,456` starts a mail sink, `e2e/helpers/mail.ts` reads messages
    out of it, and `e2e/tests/smoke/mailSink.test.ts` exists to prove it. Both comments predate the sink.
  - `e2e/tests/approvals/approvals.test.ts:18-23` is headed "KNOWN GAP … there is no delete-user API"
    and says to revisit "if a delete-user API is added". `DELETE /api/users/{id}` is in the contract
    (`contracts/openapi/v1.json`, "Delete a user"), so the gap it warns about has closed.
  - `RateLimiterPolicy.cs:14-18` reasons about a 10 s frontend timeout "expectation"; the client timeout
    is 30 s (`.env:2` `VITE_API_TIMEOUT_MS=30000`) and, since F-9, the auth client has none.
  - `src/hooks/useLocalStorage.ts:26,36,46,55` still teach a mandatory `pot-` key prefix.
  - **Cost of deferring:** a comment that is wrong is worse than no comment, because it is read as
    authoritative — and these are the ones that mislead whoever next touches the file.

- **F-21 · The reset path is described as taking a password and revoking every session** — *Request
  shape corrected on 2026-11-26; the revocation claims belong to PRD-0038.*
  - No password is submitted to `/password-reset/verify`. `PasswordReset/Verify/Models/Input.cs` carries
    `Username`, `ReferenceCode` and `VerificationCode`, and the password is generated and emailed as
    `TempPassword` (`RequestPasswordResetService.cs:77`).
  - **Corrected.** `Docs/reference/auth-and-sessions.md:18` said the request takes "the code and the new
    password". It now reads "Submit the username and the verification code".
  - **Corrected.** `Docs/explanation/authentication.md:77-80` said "submit the code with the new
    password". It now names the three values that are submitted and states that the emailed temporary
    password is the one that becomes stored.
  - **Still open, and left to PRD-0038.** The same section opens by claiming "Both paths end the same
    way: the password is re-hashed and **every** session for the user is revoked" (`:73`). That is false
    today and becomes true once the reset path revokes, so correcting it now means correcting it twice.
    The code it misdescribes is `VerifyPasswordResetService.cs:84`, which writes `user.PasswordHash` and
    saves with nothing revoked and `TokenVersion` untouched — the F-3 gap itself.
  - The "What revokes what" table (`auth-and-sessions.md:76-84`) has no reset row. That is an omission
    rather than a false claim, and the row is written once PRD-0038 decides what it should say.
  - **Cost of deferring:** until PRD-0038 lands, the explanation page still tells a reader that a password
    reset ends every session, which is what makes the F-3 gap invisible.

## 4. Decided, and then needing a build

Each of these was decided on 2026-11-16. What is missing is the work, not the decision.

- **DD-06 · Align every PostgreSQL version on the one Azure runs** — *PRD, plus owner steps.*
  - Decided: option B, align everything on the Azure major (17.11, confirmed by the owner). PostgreSQL
    13 is past end of life, so the integration suite is proving behaviour on an unsupported engine.
  - Where the version is pinned — **seven places**, not the two or three the brief listed:
    1. `Pot.Data/Extensions/DbContextOptionsBuilderExtensions.cs:11`
       (`SetPostgresVersion(new Version(13, 6))`)
    2. `Source/Docker/Postgres/Dockerfile:16` (`FROM postgres:13`), with `13` also written into the
       comments at lines 6, 9 and 76
    3. `Source/Docker/docker-compose-client-server.yml:82,92` — `postgres:13` in comments
    4. `Data/Local Docker/docker-compose.yml:23`
    5. `Data/Seed Docker/docker-compose.yml:25`
    6. `Pot.AspNetCore.Integration.Tests/IntegrationFixtureBase.cs:96`
    7. `Pot.AspNetCore.Integration.Tests/Host/ApiWebApplicationFactory.cs:49` (doc comment)
    and, going the other way, `postgres:16` in `playwright.globalSetup.ts:516`.
  - `Docs/adr/ADR-0005-postgresql-is-the-relational-datastore.md:55-56` already states this drift
    accurately (13 in fixtures, 16 end to end, 17.11 in production, EF targeted at 13.6). It needs no
    correction now; it needs an **amendment** once the alignment lands and the sentence stops being true.
  - **Owner steps:** confirm the deployed version in the portal before starting, and rebuild the three
    local data directories — they are v13 clusters and need dumping and restoring. Nobody touches them
    directly.
  - Cross-check: the November deployment runbook recorded the server as **17.6**, and the owner later
    confirmed **17.11**. That is consistent with Azure applying minor version upgrades automatically,
    so whatever gets pinned will drift again — pin the major and treat the minor as a floor, or the
    same drift returns.
  - **Cost of deferring:** tests keep proving behaviour on an engine nobody runs, and the gap grows
    with every migration.

- **DD-09 · Name permission policies from `Permission`, and add one fixture to prove it** —
  *PRD or a direct change carrying the test.*
  - Decided: every endpoint names its permission from `Permission`
    (`Pot.Shared/Enumerations/Permission.cs:9-20`) or an `AuthorizationPolicies` constant, and one
    fixture asserts every policy on every endpoint is a known name. That fixture reads the same
    `EndpointRequirements` input the authorization matrix already uses, so it needs no inventory.
  - Today all 34 `RequireAuthorization("…")` call sites pass a string literal.
  - No ADR is raised: the rule constrains a declaration style, and the fixture is the enforcement.
  - **Cost of deferring:** a typo matches no policy, which fails closed as dead code rather than a hole
    — cheap, but nobody would notice for a long time.

- **DD-12a · Remove Cronos** — *Ask first: direct edit, or a housekeeping PRD?*
  - Declared at `Source/Server/Directory.Packages.props:21` and
    `Source/Server/Pot.AspNetCore/Pot.AspNetCore.csproj:17`, used nowhere.
  - The brief's route was "12a and 12b share one small housekeeping PRD". Removing an unused package
    changes no behaviour, so a direct edit is defensible — but that is a call to make, not one to assume.
  - **Cost of deferring:** a dependency that is audited and upgraded for no reason.

- **DD-12b · Make toasts follow the user's theme and drop `next-themes`** — *Ask first: same route
  question as 12a.*
  - `src/components/ui/sonner.tsx:10,14` reads `useTheme` from `next-themes`. No provider is ever
    mounted, so the theme is always `"system"` and toasts follow the operating system rather than the
    choice made in the app. The app's own hook is at `src/components/theme/ThemeProvider.tsx:109`,
    mounted at `src/App.tsx:56`.
  - **Cost of deferring:** one UI surface ignores the setting, and a second theme library stays in the
    bundle.

- **DD-12d · Record where behaviour has to be proved** — *Direct edit, one sentence.*
  - Add to `.github/instructions/dotnet-tests.instructions.md`: in-memory tests do not prove behaviour,
    the hosted project does, citing ADR-0037. InMemory ignores `citext`
    (`Pot.Data/DbContextBase.cs:73`), unique indexes and SQL translation — 15 test files in
    `Pot.Data.Tests` use it, against 4 in `Pot.App.Tests`.
  - **Cost of deferring:** a test that passes can still be wrong, and nothing says so.

- **PRD-0036 · Finish the client feature-import boundaries work** — *Already has a PRD, status
  Planning.*
  - This is where F-17 went. The client's "features never import features" rule is stated in
    `Source/Client/pot-react/DEVELOPER.md` and the client instruction, and the code contradicts it. The
    rule stays; the code moves.
  - **Cost of deferring:** a rule the instruction states is false in practice, which teaches readers to
    discount instructions.

- **DD-18 · Capture the deployed Azure estate before deciding on infrastructure as code** — *PRD;
  discovery first, then delivery if discovery says it is worth it.*
  - **Corrected.** This was wrongly listed as closed. Nothing rules infrastructure as code out, and my
    earlier note conflated "already stated as out of scope elsewhere" with "decided against". What
    exists is two PRD scope fences and one accepted limitation, none of which is a decision:
    [PRD-0033](Docs/prd/PRD-0033-liveness-readiness-probe-audit.md) puts "introducing infrastructure as
    code for the deployment" out of its own scope; [PRD-0034](Docs/prd/PRD-0034-ci-cd-pipeline-and-delivery-policies.md)
    puts "infrastructure as code for the Azure environment" out of its scope "unless discovery decides it
    is a prerequisite"; [ADR-0032](Docs/adr/ADR-0032-production-runs-two-container-apps.md) records the
    hand-configured apps as a **known limitation**. [ADR-0062](Docs/adr/ADR-0062-production-runs-on-managed-azure-services-in-australia-east.md)
    records the absence of an infrastructure definition and of any drift check as a bad consequence and
    as an explicit Confirmation gap.
  - **The question to answer first** is not "should we adopt IaC" but "can what is deployed be
    reverse-engineered", so that a future change can be applied with confidence and the environment can
    be rebuilt if it is ever lost. Adopting templates is a possible outcome, not the premise.
  - **Unknowns discovery must settle:**
    1. Does a portal or ARM export of Container Apps, Key Vault and the PostgreSQL server survive a
       redeploy, or does it decompile into something that cannot be applied back?
    2. What does a rebuild need that the resource graph does not contain — apex-domain ownership and DNS,
       the managed TLS certificates, the Key Vault secret *values*, the GitHub Container Registry token,
       the SMTP credentials, and the PostgreSQL admin credentials and firewall rules?
    3. Which deliverable is wanted: a recorded baseline to detect drift against, a tested rebuild path, or
       templated changes? They are three different pieces of work at three different costs.
  - **Next PRD number is 0039** — 0038 went to the password-reset revocation work. Sign-out reliability
    and refresh-token reuse detection ([5.3](#53-sign-out-reliability--a-new-prd),
    [5.4](#54-refresh-token-reuse-detection--a-new-prd)) are expected to claim 0039 and 0040 first, so
    take whatever `Docs/prd/README.md` says on the day. A discovery document should be written before
    this becomes a delivery PRD, because each answer above changes what the requirements would be.
  - **Cost of deferring:** every change to the estate stays an undocumented portal edit, the only rebuild
    path is memory, and nothing can detect that what runs has diverged from what is recorded.

## 5. The queue after PRD-0038 is approved

Recorded 2026-11-30 while PRD-0038 was still under review, so that the order and the reasons survive a
lost session. The findings behind each item stay in sections 1–4; this section records only what follows
PRD-0038, in what order, and what each piece is waiting on. `Docs/prd/README.md` says the next free
number is **PRD-0039**. No number is claimed below: the number is taken from that line when the discovery
document is opened, not when this queue is written.

### 5.1 PRD-0038's own close-out

PRD-0038 is `Planning` and under review. Everything here waits for the owner to approve it.

1. **On the owner's word:** status `Planning` → `Planned`, then `prd-delivery` writes
   `TASKS-PRD-0038.md` and works one stage at a time. Do not move the status unasked.
2. **Delivery edits, from the PRD's Effect table:**
   - `ADR-0036` — three pieces, not one. The reset bullet (`:75-77`) and the version bullet (`:78-83`)
     both become false; the version bullet already points at ADR-0063. The `Confirmation` **Gap** at
     `:94-95` does **not** close on its own: the new fixtures prove the *session* version is enforced,
     while that gap is about the *token* version, and a password change still revokes every session, so
     removing the token-version comparison would still leave the suite green.
   - `Docs/explanation/authentication.md:73-75` — "Both paths end the same way … **every** session for
     the user is revoked", and line 74's "Changing a password also increments the user's token version",
     which becomes true of both paths.
   - `Docs/reference/auth-and-sessions.md:70` (`RevokedUtc` says sign-out and password change only) and
     `:76-84` (the "What revokes what" table has no password-reset row).
   - `AuthService.cs:70-72` — the global-revoke path list omits reset. Edits an existing comment, so it
     needs owner approval.
3. **A new session column means an EF migration.** The developer names it and reviews it; it is never
   generated unasked. Existing rows are backfilled with their user's current version so the deploy ends
   no session that is already live.
4. **ADR-0063** stays `proposed` while PRD-0038 is not `Complete`, and flips to `accepted` in the
   close-out. Run `docs-check -Update` then `docs-check` again at the flip, because the status change
   alters the generated index.
5. **F-21's residual closes here.** "Both paths revoke every session" becomes true, so the explanation
   page is corrected once, in this delivery, rather than twice.
6. **Delete `PRD-0038-password-reset-ends-existing-sessions-discovery.md`** once the PRD is approved. It
   is scratch, and it still carries the original findings that have since been corrected.

### 5.2 PRD-0032 — already written, discovery unfinished

The owner asked to be reminded about this one when PRD-0038 is complete.

- [PRD-0032](Docs/prd/PRD-0032-server-issued-passwords-are-temporary-discovery.md) is `Planning`, and all
  **15** questions in its ROUND 1 (`:158-291`) still have an empty `Answer:` line. The discovery document
  is what needs finishing, not the PRD.
- It was broadened from invitations alone: reset, sign-up, invitation and re-sent invitation all make a
  server-generated password the stored credential, and none obliges the recipient to replace it.
- **The consequence that changes the design:** a forced change cannot reuse the signed-in endpoint as it
  stands. `ChangePasswordForm.tsx:106` logs out after a successful change precisely because
  `ChangePasswordAsync` revokes every session and returns no replacement tokens, so obliging someone to
  choose a new password at sign-in would sign them straight back out. Either the endpoint grows a
  session-preserving variant or the flow signs in again; that choice belongs in the rounds.

### 5.3 Sign-out reliability — a new PRD

- The first half of **F-4** (section 1). `AuthService.cs:194-227` revokes only when it can resolve the
  refresh token *and* the handler identified the user; `Features/Auth/Logout/Handler.cs` skips the service
  entirely when `GetMeInfoAsync` returns null, then clears the cookie anyway. The interceptor-failure path
  clears the token before it posts `/auth/logout`, which is the case that lands in that branch.
- **Cost of deferring:** a sign-out the person believes happened may not have.
- One PRD on its own; it should not be bundled with 5.4, because that one changes the refresh contract and
  this one does not.

### 5.4 Refresh-token reuse detection — a new PRD

- The second half of **F-4**. A replayed, already-rotated refresh token is refused but revokes nothing, so
  there is no theft signal. It was PRD-0002's OQ-4, which was never implemented.
- Three claims must be corrected by this PRD rather than now:
  [PRD-0001](Docs/prd/PRD-0001-per-session-login-support.md)`:351` ("Add reuse detection strategy for
  rotated/old token replay") and `:388` ("Reuse of rotated token is blocked and handled");
  [PRD-0002](Docs/prd/PRD-0002-server-login-logout-session-architecture.md)`:130` ("Reuse detection for
  rotated/old token attempts"). PRD-0002's question is still open at `:114`.
- Also fix PRD-0001`:366`, which cites `Docs/AUTHENTICATION.md`. That file no longer exists; the auth
  documentation now lives at `Docs/reference/auth-and-sessions.md` and
  `Docs/explanation/authentication.md`.
- It changes the refresh contract, so expect it to meet PRD-0038's E4 (no new failure reason). Discovery
  must decide whether a detected reuse answers the same generic error.

### 5.5 DD-18 — capture the deployed Azure estate, then decide

- Written up in section 4; listed here only for its place in the order. It follows the auth work because
  it needs owner time in the portal rather than code, and it can run alongside 5.3 and 5.4.
- **The Bicep intention needs folding in.** An earlier plan, in a document now deleted, recorded that
  "converting an already-deployed system to Bicep is worth doing, and is a separate PRD". That is a route,
  not a finding, and it appears nowhere in `Docs/` or `.github/` today. Discovery must weigh Bicep against
  an ARM export and against recording a baseline and nothing more, rather than inherit the choice.

### 5.6 Everything else already has its own bullet

**DD-06**, **DD-09**, **DD-12a**, **DD-12b**, **DD-12d**, **F-6**, **F-8**–**F-20** and the already
written **PRD-0036** are not repeated here. Each is a bullet in sections 1–4 with the evidence already
gathered. None is a prerequisite for anything above, except DD-12d, which is one sentence in an
instruction file and would make the fixtures named in 5.1 more trustworthy if it landed first.

---

## Closed while building this list

Removed because the work is already done or the concern no longer exists. Kept here for one review pass
so the deletions can be checked; delete this section when the list above is empty.

- **F-1** — no credential, and history is left as it is. Every value in the pushed deployment blueprint
  is a placeholder (`Password=[admin-password]`, `YOUR_PAT_TOKEN`, "PostgreSQL admin password from Step
  4") or a public identifier; the one base64 block is a public TLS certificate, not a private key. What
  it does expose is the production topology, which is reconnaissance and not access, so the owner chose
  not to rewrite history for it. Nothing to rotate.
- **DD-17** — done, recorded as ADR-0062. The Azure estate's topology, region, registry, backup approach
  and monthly cost have a tracked home, and the private runbook keeps only the operational detail.
- **F-5** — fixed. `JwtService.cs:66` sets `ClockSkew = TimeSpan.Zero`, so an access token is accepted
  for its stated lifetime rather than twenty minutes.
- **F-15** — moot. Both halves were about `DECISIONS-TO-DISCUSS.md` itself: the forwarded-headers
  follow-up was closed 2026-11-16, and the "six Etag update paths" count only mattered while the brief
  survived. Nine `CheckHasSameEtag` files exist today.
- **W1 item 12** — done. `Source/Docker/DEVELOPER.md` no longer links to
  `Docs/Azure/Azure-Deployment-Notes.md`.
- **DD-02** — done. `EtagSchema` is `z.number()` in `src/data/identity.ts:8`, and the duplicate
  `src/api/types/identity.ts` is gone.
- **DD-03** — done, delivered as PRD-0037.
- **DD-07** — done, recorded as ADR-0059.
- **DD-14** — done, recorded as ADR-0060, and the client developer guide states the accepted skew.
- **DD-16** — no work. Both residual gaps were accepted: the server declares no `HEALTHCHECK`, and
  `client` depends on `server` without a condition. `Source/Docker/DEVELOPER.md` already states the
  second honestly.
- **DD-12c** — no work. `tailwindcss-animate` stays until the next UI component update.
- **DD-12e** — resolved 2026-11-12; the ERD path is a setting.
- **"Two owner decisions block W3 and W1"** — stale. The work list's own section says there are none;
  the last one was resolved on 2026-11-04.
- **"Correct a document when you touch it"** — moved. It is now the last bullet of
  [Docs/README.md](Docs/README.md)'s "How to write a document", which is where a writer will read it.
- **"A private file stays private"** — moved. The principle and the full list of files are a section of
  [Docs/README.md](Docs/README.md); the Docker-owned half is a bullet in
  [`.github/instructions/docker.instructions.md`](.github/instructions/docker.instructions.md).
