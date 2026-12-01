---
name: prd-discovery
description: "Turn a feature idea into a reviewed PRD by discovery: claim the next PRD number, write a discovery document with a draft problem statement, clarify unknowns one at a time, gather functional requirements in numbered rounds, then produce the PRD with a manual test plan. Use when a new PRD is needed or an idea needs requirements gathering. Never stages or commits."
argument-hint: "[feature idea, problem statement, or path to notes]"
---

# PRD Discovery

Discovery first, documentation second. The output is a PRD that was argued over in writing, not a document generated from a single prompt.

Two files are involved:

- **Discovery document** — `Docs/prd/PRD-NNNN-<slug>-discovery.md`. Holds the captured input, the draft problem statement, the scope sketch, every question round, the PRD review findings and any open questions. It is scratch: delete it once the PRD is written.
- **PRD** — `Docs/prd/PRD-NNNN-<slug>.md`. The durable document that `prd-delivery` consumes.

The number comes from `Docs/prd/README.md`, never from guessing: read the `Next free PRD number` line and bump it when the number is claimed.

## Project conventions this skill assumes

The procedure below hard-codes the layout this repository uses. When this skill is copied into another
project, adjust these four things and nothing else:

- PRDs live in `Docs/prd/` — change the paths in Stages 1, 5 and 7.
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
- **The review is never skipped, and the reviewer never edits.** A PRD reaches the human only after a pass that found no `Approval blocker` and no `Clarification`, unless the human declined the self-review fallback and the record says the review did not happen; asking sooner gets the findings. The reviewer only reports: this agent writes the corrections, and the human decides what may be weakened, unwound or deferred.
- **Preserve PRD revisions until the human is satisfied.** Before each rewrite, save an immutable snapshot of the current canonical PRD to the next unused `Docs/prd/PRD-NNNN-<slug>-vN.md` path; the first snapshot is `-v1.md`. Never overwrite a snapshot. These temporary snapshots are not index entries. Keep them through Stage 7 and delete them only when the human says the PRD is satisfactory.
- **Every PRD rewrite uses a fresh sub-agent.** For each rewrite, including revisions during Stage 7, launch a newly created sub-agent that has not written an earlier version or performed the review. Give it the current PRD, the discovery document and all applicable answers and findings; have it rewrite the canonical PRD. Snapshot the current PRD before launching it. If a fresh sub-agent is unavailable, stop and ask the human how to proceed; the self-review fallback does not authorize a same-agent rewrite.
- **`Not required` is a decision, not an omission, and it carries a build list.** A PRD may mark its Manual Test Plan `Not required` only when the automated suites cover every behaviour it would check. The section then names those suites, and for each one says whether this delivery **adds** it or **modifies** it, with its path. A suite named as covering a behaviour but never written leaves that behaviour unverified, so the list is the close-out checklist. Otherwise the plan is written. The suite table is part of both forms of the plan: a written plan opens with it.
- **One letter sequence, one reader's path.** Sections appear in the order the template writes them, because the human reads the document once, top to bottom. Requirement groups take consecutive letters from `A` and skip none; the Manual Test Plan continues that sequence from the next unused letter, so requirements ending at `F` start the plan at `G`. Never restart the manual groups at `A` and never jump. A plan's `### Results` closes it, so nothing follows that heading. Empty `Amendments` and `Verification Evidence` sections say so in one line instead of standing as empty tables; an empty table reads as a section that broke.
- **The discovery document is scratch, but keep it through review and refinement.** Delete it only when the human says the PRD is satisfactory in Stage 7.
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
   defines the whole shape, including the empty `Amendments` and
   `Verification Evidence` sections that delivery fills in later. Write every section it defines; delete
   one only when the template says it may be omitted.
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
6. Complete the **Manual Test Plan** section of that same file. Open it with a table under a
   `### Suites this delivery adds or changes` heading, naming every suite this delivery builds or
   changes: the behaviour it covers, its path, and whether this delivery **adds** it or **modifies** it.
   That table belongs to both forms of the plan, so it is written either way.

   Then either write the plan — a setup section, scenario groups with referenceable IDs and expected
   results, a cleanup section, and a results table last — or, when the automated suites cover every
   behaviour the plan would check, write `**Not required** — <why no manual check adds value>` in place
   of those four sections. A written plan must be executable by a person against the built product and
   must not duplicate the automated suites.
7. Keep the discovery document through Stage 6 and Stage 7; the independent reviewer and any rewrite sub-agent need the complete answers and review record.
8. Report what was produced and offer a commit message.

### Stage 6 — Independent review before hand-off

Before the human reads it, the PRD is reviewed by a separate, read-only sub-agent that did not write it. The agent running this skill launches that reviewer with the PRD, the discovery document with every answer, and the code or document behind each claim it makes about existing behaviour. The human is not the reviewer: the reviewer edits neither document, answers none of its own questions, and only reports findings.

**When no sub-agent is available, do not silently downgrade the review.** Ask the human whether the same agent may perform it, and say why that is a compromise worth their consent: the agent that wrote the answers is the one that already believes them, so it is the likeliest to read its own assumption as an established fact and to miss the case it generalised past. Run the self-review only if they agree, and record in `## PRD Review` that the pass was a self-review. If they decline, hand the PRD over and say in that section that no review was performed — a stated gap is honest, an unstated one is not.

1. **Hand it this checklist.** Look for:
   - an answer that argued from one case, which the PRD then generalises past that case;
   - something the PRD treats as satisfied in an assumption, a coverage row or a test row that no requirement states;
   - a coverage row or test row that asserts more than the requirement it is attached to, or less;
   - a claim about existing code, an existing document or existing behaviour that the code or document does not support;
   - a failure window the requirements leave silent — what happens when a step after an irreversible one fails;
   - interface or copy whose meaning the requirements fix but whose text they never fix;
   - contradictions between answers, requirements that no coverage row reaches, and an answer a later one invalidated.
2. **Record the findings under `## PRD Review`** in the discovery document: the date, a one-line verdict (`Approve` or `Revise before approval`), then numbered findings, each with its severity (`Approval blocker` or `Clarification`) and the requirement, coverage row or section it refers to. Numbers run on across passes and are never reused.
3. **An empty review is a legitimate result**: a pass with only suggestions of taste is an empty one. The reviewer must not manufacture findings to look thorough.
4. **Ask a round for the findings.** Every `Approval blocker` and `Clarification` produces a further `## ROUND N — Clarifications from the PRD review`, continuing the numbering from the last question and giving each an `Answer:` line. The human answers it as they answered earlier rounds.
5. **Correct the PRD from the answers, then review again.** Before each rewrite, snapshot the current PRD to the next unused `-vN.md` file. Have a newly launched rewrite sub-agent apply the answers to the requirements, coverage rows, assumptions and copy; then run another independent review pass over the corrected PRD.
6. **Stop when a pass finds nothing.** The loop ends when a review produces no `Approval blocker` and no `Clarification`. Bound it at three passes: if the third still finds something, stop looping, report the unresolved findings and the disagreement plainly, and let the human decide.
7. **Never review a requirement away.** The reviewer may not weaken a requirement to make it pass, delete a coverage row to make a gap disappear, or move a requirement into Assumptions to defer it. Those are the human's calls.
8. **Hand off only after a clean pass.** Say what the last pass found and how it was resolved — including that a first pass found nothing — then present the PRD and offer a commit message. Never stage or commit.

### Stage 7 — Refine, then hand off

1. Iterate on the PRD as the human reviews it. Before each rewrite, snapshot the current PRD to the next unused `-vN.md` file and have a newly launched rewrite sub-agent make the requested changes. Keep every requirement numbered and stable so discussion can reference them.
2. When the human is satisfied, tell them the PRD is `Planning` and that `prd-delivery` needs it at `Planned`; set it to `Planned` only when they say so.
3. Once the human says the PRD is satisfactory, delete the temporary `-vN.md` snapshots and the discovery document, then point them at the next step: ask for a TASKS plan to start delivery with the `prd-delivery` skill.

## Notes

- The PRD records decisions; the discovery document records how they were reached. Keep the discovery document and temporary PRD snapshots until the human is satisfied, then remove them.
- Never reference the PRD number, requirement IDs or this process in code, tests, comments or test names. Those identifiers live only in `Docs/prd/`.
- The Manual Test Plan is executed at the end of delivery — `prd-delivery` pauses for it before completing a PRD — unless the PRD marks it `Not required`, in which case the automated suites named there are the completion gate.
