---
name: prd-discovery
description: "Turn a feature idea into a reviewed PRD by discovery: claim the next PRD number, write a discovery document with a draft problem statement, clarify unknowns one at a time, gather functional requirements in numbered rounds, then produce the PRD with a manual test plan. Use when a new PRD is needed or an idea needs requirements gathering. Never stages or commits."
argument-hint: "[feature idea, problem statement, or path to notes]"
---

# PRD Discovery

Discovery first, documentation second. The output is a PRD that was argued over in writing, not a document generated from a single prompt.

Two files are involved:

- **Discovery document** — `Docs/prd/PRD-NNNN-<slug>-discovery.md`. Holds the captured input, the draft problem statement, the scope sketch, every question round and any open questions. It is scratch: delete it once the PRD is written.
- **PRD** — `Docs/prd/PRD-NNNN-<slug>.md`. The durable document that `prd-delivery` consumes.

The number comes from `Docs/prd/README.md`, never from guessing: read the `Next free PRD number` line and bump it when the number is claimed.

## Project conventions this skill assumes

The procedure below hard-codes the layout this repository uses. When this skill is copied into another
project, adjust these four things and nothing else:

- PRDs live in `Docs/prd/` — change the paths in Stages 1, 5 and 6.
- The PRD template lives beside this skill at `references/prd.template.md` — change the Stage 5 link if
  it moves.
- The next number comes from a `Next free PRD number:` line in `Docs/prd/README.md` — change the
  number source if the project keeps one elsewhere, or ask the human outright when it keeps none.
- The index is a Markdown table in that same README — change the row format if the project's index differs.
- Delivery plans live beside the PRD as `TASKS-PRD-NNNN.md` — keep that convention, because the
  `prd-delivery` skill looks for it.

## Hard rules

- **Never stage or commit.** Make working-tree edits only. Offer a commit message instead; the human stages and commits.
- **Ask, do not assume.** Where a requirement is not stated, ask. A recommended answer is a proposal, not a decision, and the human may always supply their own.
- **Clarify one question at a time.** During clarification, ask a single question per `ask_user` call and wait. This is not a requirement round.
- **No cap on requirement questions.** Cover the whole feature in ROUND 1 so the human reviews one complete round rather than a drip feed.
- **Number questions continuously across rounds** (1, 2, 3, …). A ROUND 2 follow-up continues the sequence so any item can be referenced later ("answer 27").
- **`unknown` is a valid answer.** Record it under Open Questions in the discovery document and carry on. When an answer is `unknown` because the human does not understand the question, explain it plainly and offer a rephrasing instead of recording a meaningless unknown.
- **Do not invent requirements.** Anything the human has not answered belongs in Open Questions, not in the requirements list.
- **`Not required` is a decision, not an omission, and it carries a build list.** A PRD may mark its Manual Test Plan `Not required` only when the automated suites cover every behaviour it would check. The section then names those suites, and for each one says whether this delivery **adds** it or **modifies** it, with its path. A suite named as covering a behaviour but never written leaves that behaviour unverified, so the list is the close-out checklist. Otherwise the plan is written.
- **The discovery document is scratch.** Delete it once the PRD exists and has been approved.
- **Offer a commit message at the end of every stage.** The index row and the PRD are the durable artefacts; whether a commit includes the scratch discovery document is the human's call.

## Procedure

### Stage 1 — Claim the number and open the discovery document

1. Read `Docs/prd/README.md` and take the number from the `Next free PRD number` line.
2. Derive a short kebab-case slug from the feature, matching the existing file names.
3. Create `Docs/prd/PRD-NNNN-<slug>-discovery.md` from the [discovery document template](./references/discovery-document.template.md), filling in:
   - the input exactly as the human supplied it, or the notes from the interview;
   - a draft problem statement — what is wrong today and why it matters — written for the human to correct;
   - a scope sketch listing what appears to be in scope and out of scope.
4. Add a `Docs/prd/README.md` row with status `Planning`, the current date, a link to the discovery document, and a one-line summary. Bump `Next free PRD number` and the index-update date on the last line of that file.
5. Summarize what you understood in a short paragraph and **stop**. Offer a commit message for the index change.

### Stage 2 — Clarify unknowns (chat, one at a time)

Ask only about things that lack clarity and that would change what you ask later — not feature decisions, which belong in the rounds.

1. Ask one question per `ask_user` call, with a single field.
2. On `unknown`, append it to Open Questions in the discovery document.
3. Stop when nothing is left that would change the requirement questions, and say so.

### Stage 3 — ROUND 1: functional requirements

Append `## ROUND 1 — Functional requirements` to the discovery document.

- Place each question under a short heading, numbered continuously.
- Offer options `(a)`, `(b)`, `(c)` with an `Other:` escape, and mark a recommended option where you have one, stating briefly why.
- Give every question an `Answer:` line for inline responses.
- Cover the feature from every angle that changes behaviour: who may act and under what authority; what data is created, changed or destroyed; lifecycle and reversibility; what happens on failure; notifications and their recipients; every client surface involved; concurrency; retention and audit; and what is deliberately excluded.
- Say plainly at the top of the round that the human may answer `unknown`, `n/a`, or `your call`.

Then **ask the human to review the discovery document and answer inline**, and stop. Do not answer on their behalf.

### Stage 4 — Review the answers and run follow-up rounds

Read every answer and check for:

- contradictions between answers;
- answers that contradict the draft problem statement or scope sketch;
- answers that imply a scenario nobody has decided yet;
- answers that over-specify (for example a question expecting dozens of checks where a behaviour statement would do);
- `unknown` answers, which may need rephrasing rather than recording.

Append `## ROUND N — Clarifications` with follow-ups, continuing the numbering, and each with its own `Answer:` line. Then ask again and stop.

Repeat until nothing material is unanswered.

### Stage 5 — Produce the PRD

When the rounds are done, **ask the human whether to produce the PRD now or wait**, because some open questions become answerable as the work progresses. Then:

1. Create `Docs/prd/PRD-NNNN-<slug>.md` from the
   [PRD template](./references/prd.template.md), which
   defines the whole shape: header metadata, problem statement, actors and authority, terms, grouped
   functional requirements, requirement coverage, out of scope, known risks, assumptions, decisions,
   effect on earlier documents, open questions and the manual test plan, plus the empty `Amendments` and
   `Verification Evidence` sections that delivery fills in later. Keep every section the template
   defines; delete a section only when the template says it may be omitted.
2. **Classify the decisions, and raise an ADR for each architectural one.** Take every row of
   "Decisions Carried Into This Document" and apply the significance test in the "When to write one"
   section of [the ADR guide](../../../Docs/adr/README.md): does it constrain features beyond this one,
   cost a lot to reverse, cross components, or invite "why is it like this?" later? A product rule stays
   in the PRD, and so does interface behaviour for this feature: never raise an ADR that only restates
   this PRD's requirements. Most PRDs raise no ADR at all. An architectural decision gets a `proposed` ADR written from
   [the ADR template](../adr/references/adr.template.md), named in the table's `ADR` column, and its
   `status` stays `proposed` while the PRD is not Complete.
3. **Harvest the rejected alternatives before the discovery document goes.** The alternatives weighed
   and dropped are the most valuable part of the discovery transcript, and they exist nowhere else. Put
   them in the `Considered Options` and `Pros and Cons of the Options` sections of the ADR that replaced
   them. If there is no ADR, keep the one-line reason in the PRD's decisions table instead.
4. **Fill in "Effect on Earlier Documents".** List every Complete PRD, accepted ADR or reference page
   this feature makes wrong, what it will say wrongly, and the amendment entry that will record the
   change. A feature that contradicts a Complete PRD without a row here will leave two documents in
   conflict, so an empty table is a claim worth stating explicitly.
5. Rewrite the `Docs/prd/README.md` row to link to the PRD, keep status `Planning`, refresh the date
   and the one-line summary.
6. Complete the **Manual Test Plan** section of that same file: a setup section, scenario groups with
   referenceable IDs (`A1`, `B2`, …) and expected results, a cleanup section, and a results table. It
   must be executable by a person against the built product and must not duplicate the automated
   suites. If the automated suites cover every behaviour the plan would check, write
   `**Not required** — <why no manual check adds value>` instead, omit the setup, scenarios, cleanup and
   results table, and replace them with a table naming every suite the decision relies on: the behaviour
   it covers, its path, and whether this delivery **adds** it or **modifies** it.
7. Delete the discovery document when the PRD is approved.
8. Report what was produced and offer a commit message.

### Stage 6 — Refine, then hand off

1. Iterate on the PRD as the human reviews it. Keep every requirement numbered and stable so discussion can reference them.
2. When the human is satisfied, tell them the PRD is `Planning` and that `prd-delivery` needs it at `Planned`; set it to `Planned` only when they say so.
3. Point them at the next step: ask for a TASKS plan to start delivery with the `prd-delivery` skill.

## Notes

- The PRD records decisions; the discovery document records how they were reached. Once the PRD exists, the second is noise.
- Never reference the PRD number, requirement IDs or this process in code, tests, comments or test names. Those identifiers live only in `Docs/prd/`.
- The Manual Test Plan is executed at the end of delivery — `prd-delivery` pauses for it before completing a PRD — unless the PRD marks it `Not required`, in which case the automated suites named there are the completion gate.
