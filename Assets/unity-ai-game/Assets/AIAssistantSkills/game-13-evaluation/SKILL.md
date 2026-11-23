---
name: game-13-evaluation
description: Stage 13 of the VR quadplane trainer - the evaluation study with 20 or more new pilots: hypotheses, randomised two-group pre/post design, held-out test scenario T1, questionnaires (SUS, NASA-TLX, SSQ), session protocol and pilot study, ethics and consent, anonymous data handling, the analysis script, failsafes, and the deliverables (report, video, presentation, archive). Activate when the user works on stage 13 or names a step 13.x.
---

# Stage 13: Evaluation study and deliverables

Follow the `game-trainer` skill rules. Almost every step is **YOU**: study design, people, paperwork and analysis. The Assistant explains the steps and checks results; it builds the test scenario T1 in step 13.4.2 (AI) only when the user asks.

Setup used throughout: the frozen v1.0 release (stage 12) runs on the Windows PC; the Quest 2 shows it over Meta Horizon Link; SITL runs in WSL2 on the same PC, started with `sitl\start_sitl.cmd`; participants fly with the RadioMaster radio. "The PC" below is that one computer.

## Goal

Find out, with an honest small study, whether the VR trainer helps people with no quadplane experience fly a quadplane better than conventional preparation does, and package the result as a report, a demo video, a presentation and an archive.

Checkpoint: data from at least 20 participants (or a documented reason for fewer) is cleaned and analysed with the script in step 13.9, the primary result is reported as an effect size with a confidence interval, and the four deliverables in step 13.11 exist.

## Before you start

Prerequisites:
- Stage 12 checkpoint passed: release v1.0 tagged and archived, operator guide works for a second person. The study must run on one frozen build. Do not change the game build, `trainer.parm` or the scoring rubric once the main study starts (step 13.6).
- Stage 7 checkpoint passed: every run leaves a per-run CSV plus a row in `runs.csv`, copied off with stage 7 step 7.6, and `tools/check_run.py` (stage 7 step 7.7, and stage 12 step 12.7 on SITL) agrees with the in-app metrics. `ScoreRubric.Version` is frozen at `R1` after the pilot study (data design, section 9.1.4, in `game-07-scoring/references/data-design.md`).
- Stage 6: the lesson framework can host one extra scenario (the held-out test, step 13.4).
- The PC with Python 3.9 or newer and the packages `pandas`, `scipy` and `matplotlib` (Windows PowerShell: `py -m pip install pandas scipy matplotlib`).
- A printer or a tablet for the questionnaires; a quiet room with 2 m by 2 m of clear floor; a chair (participants fly standing but rest seated).
- Recruitment channel (classmates, clubs, notice board) and, if your institution needs it, ethics approval (step 13.7.1). Approval can take weeks; ask first.

Time estimate: design and paperwork 1 to 2 weeks (plus ethics review time), pilot study 2 to 3 days, main study about 2 hours per participant (20 to 24 sessions over 2 to 4 weeks), analysis 2 to 3 days, deliverables 1 to 2 weeks.

What exists when the phase is done: a written study protocol, the held-out test scenario in the app, consent and questionnaire forms, an allocation list, anonymised data files, the analysis script and figures, the report, the video, the slides, and an archive.

### Log format used in this stage (from stage 7)

Stage 7 (data design sections 9.1.1 and 9.1.2 in `game-07-scoring/references/data-design.md`; step 7.6) writes to the game's `logs` folder on the PC:
- One CSV per run, `<code>_S<session>_<scenario>_A<attempt>_<run_id>.csv` (for example `P007_S01_T1_A01_20270301T104200Z.csv`): `# key=value` header, 25 Hz samples, footer `# end rows=.. dropped=.. passed=0|1 reason=..` (missing if the run did not close).
- `runs.csv`: append-only, one row per run, in-app values. Used here: `participant` (`P001` to `P999`), `session`, `scenario` (`T1`), `attempt`, `start_utc`, `passed` (1/0), `end_reason`, `score`, the metric columns (`land_dist_m`, `trans_alt_loss_m`, `hover_horiz_rms_m` and the other S5 rubric metrics) and `log_file`. Empty means not computed.

Stage 7 makes the Python recomputation (`tools/check_run.py`) authoritative, so the step 13.9.2 script recomputes each T1 run from its CSV and uses `runs.csv` only for a run whose CSV is lost. Each copy repeats the cumulative `runs.csv`; the script removes duplicates by (`participant`, `run_id`). Never edit copied files.

## Decisions this phase depends on / makes

Depends on:
- Whether a real aircraft and a qualified safety pilot are available (decides the transfer test branch in step 13.4).
- Your institution's rules on human-participant research (decides whether you need ethics approval before recruiting, step 13.7.1).

Makes (write each one down before the first main-study participant, step 13.6.3):
- Hypotheses and the one primary outcome.
- Design: randomised two groups with a pre-test and a post-test.
- Test scenario, stop rule, inclusion and exclusion criteria, allocation method and seed.

## Step 13.1: Turn the question into testable hypotheses

Why: "does it help?" cannot be tested until you say help with what, compared with what, measured how.

### 13.1.1 Write the research question in one sentence

Do: write this in the protocol document (a plain text or Word file named `protocol.md`):

> Do novices who practise with the VR trainer fly a held-out quadplane test flight (VTOL takeoff, hover, transition, stabilised flight, back-transition, VTOL landing) better than novices who receive conventional preparation of the same length?

"Conventional preparation" means a briefing plus a video and written guide: what a new pilot would otherwise get before a first lesson.

Expect: one sentence naming the population (novices), the intervention (VR practice), the comparison (conventional preparation, same time), and the outcome (test flight performance).

If it fails: if you cannot name a comparison, the study can only describe change over time, which a practice effect alone could explain. Fall back to the one-group pre/post branch in step 13.2.2 and say so in the report.

### 13.1.2 Write the hypotheses

Do: copy into `protocol.md`:

- H1 (primary): the VR group improves more from pre-test to post-test on the test-flight score than the control group.
- H2 (secondary, objective): on the post-test, the VR group has a smaller landing error, smaller transition altitude loss and smaller hover position error.
- H3 (secondary, subjective): the VR group reports lower workload (NASA-TLX) on the post-test.
- H4 (descriptive, no test): the trainer has acceptable usability (SUS) and simulator sickness (SSQ) stays low enough that most people complete the sessions.
- Fidelity (descriptive): experienced quadplane pilots rate the trainer as similar to `<REAL_AIRFRAME>` (step 13.5.5).

Use two-sided tests: you also want to know if the trainer makes things worse.

Expect: one primary hypothesis, a short list of secondary ones, each tied to a measure in step 13.5.

If it fails: if you are tempted to list many primary outcomes, stop. With 20 people, testing many outcomes will throw up a "significant" result by chance. Keep one primary; everything else is labelled secondary or exploratory in the report.

## Step 13.2: Choose the design

Why: the design decides what the result can and cannot prove.

### 13.2.1 Understand the candidate designs

Do: read this table and the notes below it.

| Design | What happens | Strength | Weakness |
| --- | --- | --- | --- |
| A. One group, pre-test and post-test | Everyone: test, VR practice, test again | Every person is their own control; paired data give more power | Cannot separate the trainer from simply having flown the test once before, from the briefing, or from time passing |
| B. Two randomised groups, post-test only | Random split; VR practice or conventional preparation; one test | Clean comparison; short sessions | No baseline; with 10 per group, chance differences in talent can swamp the effect |
| C. Two randomised groups, pre-test and post-test (recommended) | Everyone: baseline test; random split; VR practice or conventional preparation; test again | Comparison group removes practice and briefing effects; the baseline adjusts for talent and adds power | Longer sessions; the pre-test itself is a small VR practice for the control group |
| D. Crossover | Each person gets both conditions in turn | More power | Flying skill does not "wash out"; the second condition is contaminated. Not suitable for skill learning |

Expect: you can explain in one sentence why A alone cannot prove the trainer works (no comparison) and why D does not fit (learning cannot be undone).

If it fails: if the table is unclear, take it to your supervisor or a statistics lecturer; this choice is the one most worth a 30-minute conversation. If nobody is available, adopt design C as recommended in step 13.2.2; it is the safest default for a skill-learning question.

### 13.2.2 Adopt the recommendation

Do: write into `protocol.md`:

> Design: randomised, two-group, pre-test/post-test, parallel groups (design C). Allocation 1:1, stratified by prior experience (step 13.3). Target 20 completed participants (10 per group); recruit up to 24 to allow for drop-outs.

Both groups receive the same standard briefing (10 min) and the same pre-test. Then:
- VR group: 30 minutes of practice in scenarios S1 to S5 with the how-to panel.
- Control group: 30 minutes of conventional preparation: a written guide to the four skills and the stick inputs, plus a video of the same skills flown by an experienced pilot (a recording from the trainer or of `<REAL_AIRFRAME>`).

Same time for both groups, so "more time spent" cannot explain a difference. After the study, offer each control participant a VR practice session (fair treatment; not part of the data).

Expect: the protocol states design, allocation ratio, stratification, target and maximum number.

If it fails: if sessions of about 2 hours are impossible (rooms, participants' time), split into two visits (visit 1: briefing, pre-test, intervention; visit 2 within 48 hours: post-test). Write the split into the protocol and use it for everyone. If even that fails, fall back to design B and analyse post-test only.

### 13.2.3 Fix the primary outcome

Do: write: "Primary outcome: change in rubric score (0 to 100) on test scenario T1 from pre-test to post-test, compared between groups." Write the secondary outcomes from step 13.1.2 below it.

Expect: exactly one primary outcome, decided before any participant data exists.

If it fails: if the rubric cannot be frozen (step 9.1.4) before the main study, use `passed` on T1 as the primary outcome. It is far less sensitive (step 13.8), so prefer to fix the rubric first.

## Step 13.3: Randomise and balance prior experience

Why: if more gamers or RC flyers land in one group by luck, they, not the trainer, could produce the difference.

### 13.3.1 Write the screening questionnaire

Do: ask these four questions when someone volunteers (paper or an online form that collects no name, only the code assigned later). Score each 0, 1 or 2.

| Item | 0 | 1 | 2 |
| --- | --- | --- | --- |
| RC aircraft experience | none | simulator only | flown real RC models |
| Drone (multirotor) experience | none | a few flights | regular or certified |
| Video games with a gamepad or flight simulators | none or rarely | monthly | weekly or more |
| VR headset use | never | a few times | regularly |

Experience score = sum (0 to 8). Also ask: age range (adults only), whether they have flown a quadplane or VTOL fixed-wing (yes: exclude, not a novice), and the health questions from step 13.7.2.

Stratum: LOW if experience score is 0 to 2, HIGH if 3 to 8. This cut-off is a project choice, not a validated value; after the pilot study (step 13.6), move it so that the two strata are of similar size.

Expect: every volunteer has a score and a stratum before their session.

If it fails: if almost everybody falls into one stratum, randomise without strata (simple blocks of four) and report the experience score per group as a table, so readers can see the balance.

### 13.3.2 Generate the allocation list before the first participant

Do: run once in PowerShell (`py -`) or WSL (`python3 -`) and save the output as `allocation.csv`. Keep the seed.

```python
import random
SEED = 20261117          # any number; write it in the progress doc
BLOCKS_PER_STRATUM = 4   # 4 blocks x 4 = 16 slots per stratum (more than needed)
rng = random.Random(SEED)
print("stratum,slot,group")
for stratum in ("LOW", "HIGH"):
    n = 0
    for b in range(BLOCKS_PER_STRATUM):
        block = ["VR", "VR", "CONTROL", "CONTROL"]
        rng.shuffle(block)
        for g in block:
            n += 1
            print(f"{stratum},{n},{g}")
```

Rules: the next participant in a stratum takes the next unused slot in that stratum. Reveal the group only after the pre-test (step 13.6.2, minute 0:45), so the pre-test cannot be influenced by knowing the group. Ideally a friend keeps the list and tells you the group then; otherwise put each slot in a sealed, numbered envelope.

Expect: a CSV with 32 rows, blocks of four with two VR and two CONTROL, and a recorded seed.

If it fails: if you cannot run Python, use sealed envelopes: for each stratum, four sets of four envelopes (two VR, two CONTROL), shuffle each set, number them. Do not "fix" the list later if groups look unequal; blocks of four already keep the counts close.

## Step 13.4: Design the transfer test

Why: the real question is transfer to flying, so the test must be something the VR group has not practised.

### 13.4.1 Know the options, ranked

| Rank by validity | Test | Validity | Risk and cost |
| --- | --- | --- | --- |
| 1 | Real `<REAL_AIRFRAME>` flown by the participant through a trainer (buddy-box) link, with a qualified safety pilot holding the master radio | Highest: real aircraft, real wind, real stress | Highest: crash risk, injury risk, cost of repairs, legal duties. Novices may lose orientation within seconds |
| 2 | A smaller, cheaper real VTOL aircraft under the same buddy-box arrangement | High, but skills partly differ from `<REAL_AIRFRAME>` | High, slightly lower damage cost |
| 3 | Held-out simulator scenario T1 (new location, wind, task order; never practised) in the same trainer | Medium: tests what was learned, not real-world transfer; the VR group knows the interface better | No physical risk; cheap; fully logged |
| 4 | Expert rating of recorded test flights (from option 1, 2 or 3) by pilots who do not know the group | Adds a judgement of airmanship the metrics miss; validity depends on the test it rates | Needs 2 to 3 willing experienced pilots |

Real flights with novices are the riskiest thing in this project: a quadplane is heavy, has open propellers, and a botched transition at low height reaches the ground in seconds. Your own skill does not replace a qualified safety pilot. Rules on who may fly, where and under what supervision differ by country. This manual gives no legal, regulatory or insurance advice: ask your national civil aviation authority (the body that registers drones and remote pilots in your country), the flying site's operator or club, your institution's safety office and its insurer, and your supervisor, and get answers in writing before any real flight.

Safe default: if any one of these is missing, use option 3 plus option 4, and do not fly a real aircraft with participants:
- a qualified safety pilot experienced on that aircraft type,
- a working and ground-tested buddy-box link with instant takeover,
- written permission from the site and confirmation that your country's rules allow it,
- insurance cover confirmed by the institution,
- ethics approval that names real flights.

Expect: a written decision in `protocol.md`: "Transfer test = option 3 (T1) + option 4" or "option 1/2 as an extra stage after T1".

If it fails: if you planned a real flight and any item above lapses (safety pilot unavailable, weather, permission), switch that participant, or the whole study, to option 3 + 4. Because T1 is always run, the study does not depend on the real flight.

### 13.4.2 Build test scenario T1

Do:
1. In the stage 6 lesson framework, add a scenario with id `T1`, not shown in the normal scenario menu (reachable only from an operator menu, so VR-group trainees cannot practise it).
2. Make it a complete flight: VTOL takeoff to a set height, hover hold for a set time over a marker, forward transition, one stabilised (FBWA) circuit with a turn direction or pattern different from S5, back-transition, VTOL landing on a pad at a different spot from S1 to S5.
3. Change the conditions: a different heading for the pad, and a light steady wind if the lesson framework supports setting SITL wind (it does not by default; set it with `param set SIM_WIND_SPD` and `SIM_WIND_DIR` in `trainer.parm` for the T1 sessions only, or skip wind). Keep wind identical for every participant.
4. Turn the how-to panel off in T1 (automatic opening disabled, manual toggle disabled), so test performance is unaided. The standard briefing (step 13.6.2) explains the task instead.
5. Set a time limit (for example 8 minutes). Give T1 all five objective kinds (`takeoff`, `hover`, `transition`, `cruise`, `landing`) so every stage 7 metric is computed. Stage 7's `ScoreRubric.For()` has no `T1` case and falls back to the S5 rubric; keep it that way (the step 13.9.2 script copies the S5 rubric).

Expect: T1 runs from the operator menu, cannot be selected by trainees, writes a file named `P..._S.._T1_A.._....csv` and a `runs.csv` row with `scenario` = `T1`, and ends with a score.

If it fails: if a hidden scenario is hard to add, use S5 with changed wind and pad position as T1, and do not let the VR group fly S5 during practice. Record the substitute.

### 13.4.3 Plan the expert rating (option 4)

Do:
1. Recruit 2 or 3 pilots with real quadplane or VTOL experience (club members, the safety pilot, instructors). They are raters, not participants.
2. For every post-test, keep the stage 7 replay or a screen recording of the game window on the PC monitor. Name the files only by a new random code (not the participant code) so raters cannot tell group or person.
3. Rating sheet per flight: takeoff, hover, transition, stabilised flight, back-transition and landing, each 1 (unsafe) to 5 (would pass a check flight), plus "overall safe to continue to real training: yes/no". This sheet is a project-made rubric, not a validated instrument; say so in the report.
4. Each rater rates all flights independently, in a shuffled order.

Expect: each post-test flight has 2 to 3 ratings; their average is the expert score.

If it fails: if raters disagree widely (difference of 2 or more points on many items), hold a 15-minute calibration on two practice flights from the pilot study, then rate again. If no raters are available, drop option 4 and say so.

## Step 13.5: Choose measures and instruments

Why: each hypothesis needs a named measure with a known scoring rule.

### 13.5.1 Objective performance from the logs

Do: use from the T1 runs (recomputed from the per-run CSV, step 13.9.2): `score` (primary), `land_dist_m`, `trans_alt_loss_m`, `hover_horiz_rms_m`, `passed`, `duration_s`. From the S1 to S5 rows of the VR group in `runs.csv`: number of attempts and passes (describes training, not a test).

Expect: every T1 run has a per-run CSV with a `# end` footer and a `runs.csv` row; metrics are filled unless the flight never reached that phase.

If it fails: if a metric is missing for a run (for example no transition because the aircraft crashed in hover), leave it empty. Do not fill with zero, which would look like a perfect result. Report the number of missing values per metric.

### 13.5.2 System Usability Scale (SUS)

Do: give the SUS to the VR group after the post-test (the control group did not use the trainer for practice).
- 10 statements, alternately positive and negative, rated 1 (strongly disagree) to 5 (strongly agree).
- Score: odd items contribute (response minus 1); even items contribute (5 minus response); sum the ten contributions and multiply by 2.5. Range 0 to 100. It is not a percentage.
- Interpretation: a widely cited average across many studies is about 68.
- Replace "system" with "trainer" (shown not to change results) and "cumbersome" with "awkward" (clearer for non-native English speakers). Do not add or remove items.
- Licence: John Brooke released SUS freely in 1986; cite Brooke (1996) and Brooke (2013) in the report.

Expect: one SUS score per VR participant.

If it fails: if a participant skips an item, the total is not defined. Ask them to complete it on the spot; if they decline, report that SUS as missing.

### 13.5.3 NASA Task Load Index (NASA-TLX)

Do: give the NASA-TLX to both groups right after the post-test, about the post-test only.
- Six subscales: Mental Demand, Physical Demand, Temporal Demand, Performance, Effort, Frustration.
- Each rated on a line divided into 20 intervals, scored 0 to 100 in steps of 5.
- Original weighted score: 15 pairwise comparisons of the subscales; each subscale's weight is how often it was chosen (0 to 5); overall = sum of weight times rating, divided by 15.
- Raw TLX: the plain mean of the six ratings, without the pairwise step. Use Raw TLX: it is common, quicker, and enough for a group comparison. State this choice in the report.
- Performance runs from "Perfect" (left, low) to "Failure" (right, high), so a low mark means good performance; the other five run from "Very low" to "Very high".
- Licence: NASA's TLX page says no permission is needed to use or modify (for example translate) the TLX. Download the paper form and the manual there; the page is marked as no longer maintained, so keep a copy.

Expect: six ratings per participant; Raw TLX 0 to 100.

If it fails: if participants misread the Performance scale direction (comments like "I did well" with a high mark), read the scale anchors aloud for each person from then on and note which earlier sheets are suspect.

### 13.5.4 Simulator Sickness Questionnaire (SSQ)

Do: give the SSQ to both groups at three time points: baseline (before the headset), after the intervention block (minute 1:15), and after the post-test.
- 16 symptoms, each rated 0 to 3 (0 none to 3 severe; the two middle labels on the original form are slight and moderate (unverified wording)).
- Three subscales, each a raw sum of seven symptoms (some symptoms count in two subscales):
  - Nausea (N): general discomfort, increased salivation, sweating, nausea, difficulty concentrating, stomach awareness, burping.
  - Oculomotor (O): general discomfort, fatigue, headache, eyestrain, difficulty focusing, difficulty concentrating, blurred vision.
  - Disorientation (D): difficulty focusing, nausea, fullness of head, blurred vision, dizzy (eyes open), dizzy (eyes closed), vertigo.
- Scaled scores: N = raw N times 9.54; O = raw O times 7.58; D = raw D times 13.92; Total = (raw N + raw O + raw D) times 3.74. These multipliers only rescale; every symptom counts with weight 1 in each subscale it belongs to.
- Report mean, median and standard deviation for each subscale and the total, at each time point. Do not label the trainer "bad" from one threshold; the SSQ was normed on military aviation simulators, and those cut-offs do not transfer directly to VR.
- Licence: the 1993 paper is copyright of its publisher (now Taylor and Francis); no terms of use for the questionnaire were found. Cite the paper and ask your supervisor if your institution requires permission.

Expect: three SSQ sheets per participant who completes; fewer if someone stops (that itself is data).

If it fails: if baseline scores are already high (tired or unwell participant), still run the session if they wish, but note it; consider analysing change from baseline as well as raw scores.

### 13.5.5 Fidelity rating by experienced quadplane pilots

Do: separate from the novices, ask 2 to 5 pilots who have flown `<REAL_AIRFRAME>` (or a close type) to fly S1 to S5 and rate, 1 (very unlike) to 7 (identical): stick response in hover, climb and descent, transition behaviour and altitude loss, stabilised flight handling, landing, mode switch layout, sounds, visual size and appearance at distance, FPV/HUD usefulness. Add two open questions: "What felt most different from the real aircraft?" and "Would you use this to prepare a new pilot? Why?". This is a project-made questionnaire, not a validated instrument.

Expect: per-item ratings and comments that point at specific gaps (for example "transition too gentle").

If it fails: if no pilot of `<REAL_AIRFRAME>` is available, use pilots of any VTOL or fixed-wing RC aircraft and state that the fidelity claim is weaker. If none at all, report fidelity as untested.

### 13.5.6 Fast check during flight (stop-rule support)

Do: ask the participant every 5 minutes in the headset: "From 0, no sickness at all, to 20, frank sickness, how do you feel?" This is the Fast Motion Sickness (FMS) scale (Keshavarz and Hecht, 2011), a single verbal rating that correlated strongly with the SSQ in their study (the original study asked about once a minute (unverified); every 5 minutes is a project choice). Write the number on the session sheet.

Expect: a column of numbers per session; mostly 0 to 3.

If it fails: if a participant finds the question disruptive, ask only at natural breaks between scenarios.

## Step 13.6: Session protocol and pilot study

Why: identical sessions remove you as a source of difference; a pilot run finds the problems before they cost real data.

### 13.6.1 Prepare the kit and the scripts

Do: prepare and keep in one folder:
1. Participant information sheet and consent form (step 13.7.2).
2. Screening sheet, SSQ sheets (3 per person), NASA-TLX sheet, SUS sheet, session sheet (code, stratum, slot, group, times, FMS ratings, incidents).
3. Standard briefing as a written script you read aloud word for word: the aircraft, the four skills, the modes and switches on the Pocket, what T1 asks for. Same text for every participant, both groups.
4. Control-group material: printed guide and the video, total 30 minutes.
5. PC: start SITL with `sitl\start_sitl.cmd` (stage 12 step 12.1); start Link and the v1.0 game. Headset charged, cleaned (hygiene cover or wipes), app v1.0.
6. A water bottle and a chair.

Expect: you can run a session without improvising any instruction.

If it fails: if a document is missing on the day, postpone that session. A session with different instructions adds noise that 20 people cannot absorb.

### 13.6.2 Session timeline (about 2 hours)

Do: follow this order for every participant.

| Time | Both groups | Notes |
| --- | --- | --- |
| 0:00 | Welcome, information sheet, questions, consent | Code assigned now (step 13.7.4) |
| 0:10 | Screening (if not done earlier), stratum noted, SSQ baseline | |
| 0:15 | Standard briefing, read aloud | 10 min |
| 0:25 | Headset fit, radio in hand, 3 min free look at the airfield without flying | Checks fit and comfort |
| 0:30 | Pre-test: T1 once, no help | About 8 min. Log saved |
| 0:40 | Headset off, 5 min seated rest | |
| 0:45 | Open allocation (next slot in the stratum) | |
| 0:45 | VR group: S1 to S5 practice, 30 min, break of 2 min every 10 min, FMS every 5 min. Control: guide and video, 30 min, seated, no headset | Same duration |
| 1:15 | SSQ (after intervention), 10 min seated rest | Both groups rest the same time |
| 1:30 | Post-test: T1 once, no help | About 8 min. Log saved; expert-rating recording kept |
| 1:40 | SSQ (after post-test), NASA-TLX about the post-test, SUS (VR group only), two open questions | |
| 1:50 | Debrief: explain the study aims; offer control participants VR practice later; ask them not to discuss the test with other volunteers | |
| 2:00 | End. Copy the logs (stage 7 step 7.6) before the participant leaves and check `runs.csv` has a row for every run | |

Expect: each session ends within about 2 hours 15 minutes with two T1 runs logged.

If it fails: if a session runs long because of technical faults (SITL crash, link loss), pause the clock, fix, and restart the interrupted block; note the incident. If the pre-test T1 run is lost, repeat it before allocation. If the post-test is lost and cannot be repeated within 15 minutes, mark the post-test missing; do not re-test on another day unless the protocol says so for everybody.

### 13.6.3 Run a pilot study with 3 to 5 people

Do:
1. Recruit 3 to 5 people like your target participants. Their data is not part of the main study. They still sign consent. Give them codes `P801` to `P899` (the app only accepts `P001` to `P999`; stage 7 reserves `P900` and up for test runs).
2. Run the full session (both groups, at least one of each).
3. Check: total time; whether the briefing and questionnaires were understood; floor (scores near 0) or ceiling (near 100) on T1; whether the copied logs run through step 13.9.2; SSQ and FMS values; the pre/post correlation of `score` (step 13.8.1).
4. Adjust T1 difficulty, briefing wording, timings and the stratum cut-off. Then freeze everything and write version numbers in the protocol.

Expect: pre-test scores spread out (for example 10 to 60), not stuck at 0 or 100; a full analysis run on pilot data without errors.

If it fails: if T1 shows a floor effect (no one gets past hover), simplify: shorter circuit, or score partial completion more finely. If two or more pilot participants feel sick, apply the comfort fixes in step 13.10.3 and run one more pilot.

## Step 13.7: Ethics, consent and data handling

Why: you are doing research with people; there are rules and duties, and they protect both participants and you.

### 13.7.1 Ask your institution before recruiting

Do: before advertising, ask your supervisor and your institution's research ethics committee (it may be called an ethics board, institutional review board or research office) whether this study needs approval. Bring a one-page summary: aims, participants, VR headset use and sickness risk, any real flights, data collected, storage. If approval is needed, submit and wait for it. If the institution says no approval is needed, get that in writing.

Expect: an approval number or a written exemption in the progress doc.

If it fails: if the committee asks for changes (for example removing real flights, adding a medical screening question), make them; they override this manual. If approval will take too long, build and run the pilot study only if the committee allows it; otherwise use the waiting time for the deliverables in step 13.11 that do not need data (demo video, report background chapters).

### 13.7.2 Information sheet and consent form

Do: use your institution's template if it has one. Otherwise write a one-page plain-language information sheet: who you are; the aim; what the person does and for how long; risks (simulator sickness such as nausea, dizziness and eye strain, usually short-lived; tripping in the headset; real-flight risks if any); that they may stop at any moment without reason or penalty; what data is kept, how and for how long; whom to contact with complaints (the ethics office). The consent form lists each point with a checkbox and a signature, plus a separate checkbox for recording the headset view.

Health exclusion questions (topics often include seizures, strong motion sickness, pregnancy, heart conditions, recent illness) must come from the ethics office and the headset's health and safety warnings, not from this manual, which gives no medical advice.

Expect: signed consent before any data is collected.

If it fails: if a participant cannot read English well, use an approved translation or exclude them from the study (they can still try the trainer outside it).

### 13.7.3 Stop rule for cybersickness

Do: write and follow:
- Stop at once if the participant asks, or if they report any nausea, or if the FMS rating is 10 or higher, or if you see pallor, sweating or unsteadiness. (FMS 10 is a cautious project choice, not a validated cut-off.)
- On stopping: headset off, seat them, water, rest at least 15 minutes, do not let them leave until they feel fine. Do not let anyone with symptoms drive or ride a bike right away; suggest they wait.
- Record: time, block, FMS, and the reason. The participant counts as "withdrew: sickness" for analysis (step 13.9.3).
- If the participant wishes, they may continue after rest only if symptoms are gone; note this.

Expect: every stop is recorded with a reason.

If it fails: if someone has symptoms that do not settle, follow your institution's first-aid procedure and contact its health or first-aid service. Stop recruiting and tell the ethics office if it is serious.

### 13.7.4 Anonymous codes and data storage

Do:
1. Give each participant a code `P001`, `P002` and so on (pilot participants `P801` upward, step 13.6.3). Write it on every sheet and set it in the game's session panel (stage 7 step 7.2; session `1`, or `2` for a second visit); check the menu before each test. Names appear only on the consent form and the key file; the group never goes on the headset.
2. Keep the key file (code to name and contact) and consent forms apart from the data: paper in a locked drawer; digital key in an encrypted container or encrypted folder that only you can open. Delete the key when the ethics approval says (often at the end of the study). Storage, retention and transfer rules come from your ethics office and your institution's data protection office, not from this manual.
3. Data folder layout on the PC: the folder `C:\dev\study-data` (synced to one backup location your institution approves):

```
C:\dev\study-data\
  raw\<date_time>\logs\   one folder per log copy (stage 7 step 7.6): per-run CSVs, runs.csv, sha256.csv; never edited
  participants.csv        participant,group,stratum,experience_score,status,notes
  sus.csv                 participant,q1..q10        (VR group)
  tlx.csv                 participant,mental,physical,temporal,performance,effort,frustration
  ssq.csv                 participant,timepoint,<16 symptom columns, names as in step 13.9.2>
```

Use the column `participant` and the app's code format (`P007`) in every typed file so they join with the logs.
4. Type paper sheets into the CSV files within 24 hours; have a second person check 10 percent of entries, or re-check them yourself a day later.
5. `status` values: `completed`, `withdrew_sickness`, `withdrew_other`, `excluded`.
6. Videos of the headset view: no faces, no names spoken; keep only if consent covers it.

Expect: no file in `C:\dev\study-data` contains a name.

If it fails: if a run was logged under the wrong code (session panel not changed), do not edit the copied files; add a line `run_id,wrong,right` to `code_fixes.csv` in the study folder (header `run_id,wrong,right`), which the step 13.9.2 script applies, and note it in `cleaning_log.txt`. If a name slipped into a typed file, replace it with the code and delete the old copy, including backups. If the key file is lost, data stays usable (it is anonymous) but withdrawal requests can no longer be honoured: write this in the report.

## Step 13.8: Be honest about sample size

Why: 20 people can show only large effects; saying so up front protects your conclusions.

### 13.8.1 Understand what 10 per group can detect

Do: read and copy into the report's method section. The numbers below are for t-tests, two-sided, alpha 0.05, computed with the noncentral t distribution and re-checked independently with `statsmodels` (`TTestIndPower`, `TTestPower`); your supervisor can confirm them with G*Power.

- Two independent groups of 10: 80 percent power only for a standardised effect (Cohen's d) of about 1.3. That is a very large effect. For d = 0.8 (conventionally "large") power is only about 40 percent; for d = 0.5 ("medium") about 19 percent.
- To have 80 percent power for d = 0.8 you would need about 26 per group; for d = 0.5, about 64 per group.
- Paired pre/post data within one group of 10: 80 percent power for a standardised change (mean change divided by the SD of the changes) of about 1.0; for all 20 together, about 0.66. This within-group change includes practice effects, so it is not evidence about the trainer.
- The pre-test helps only through its correlation r with the post-test. Comparing gain scores beats a post-test-only comparison only if r is above about 0.5; adjusting for the pre-test (ANCOVA, step 13.9.3) helps at any positive r. Check r on the pilot data.

What this means:
- A non-significant result does not show the trainer is useless. It may be too small a study.
- A significant result with 10 per group comes with a wide confidence interval; the true effect may be much smaller.
- Report every outcome as: group means and standard deviations, the difference with a 95 percent confidence interval, an effect size (Hedges' g) with its confidence interval, and the p-value. Do not report only p-values. Do not say "proves".

Expect: a paragraph in the method section that states the minimum detectable effect.

If it fails: if your supervisor wants a formal power analysis, run it in G*Power for "t tests, means, difference between two independent means" with the values above and paste the output. Without G*Power: `py -m pip install statsmodels`, then `py -c "from statsmodels.stats.power import TTestIndPower as T; print(T().solve_power(nobs1=10, alpha=0.05, power=0.8))"` prints about 1.32.

## Step 13.9: Analyse the data

Why: a fixed script applied once to frozen data keeps you honest and lets others repeat the analysis.

### 13.9.1 Clean the data

Do:
1. After each session, copy the logs (stage 7 step 7.6) straight into `C:\dev\study-data\raw\<date_time>\logs\` and back them up. Never edit, rename or delete anything under `raw\`; the script reads it as is and removes the repeated `runs.csv` rows itself.
2. Copy `tools\check_run.py` from the repository next to `analyse_study.py` (or pass its path with `--check-run`).
3. For each participant, compare the session sheet with the T1 files: two T1 runs (pre and post), right code. The script takes the earliest valid T1 run as pre-test and the latest as post-test. A run counts as valid if its CSV has a `# end` footer and its reason is not a technical one (`restarted`, `app_quit`, `debug`); a crash or timeout of the aircraft is a valid, failed test. If a pre-test was repeated (step 13.6.2), the earlier attempt must be technical; otherwise note it in `cleaning_log.txt`.
4. Pilot (`P801`+) and test (`P900`+) codes are excluded because they are not `completed` in `participants.csv`; do not list test codes there.
5. Fill `participants.csv` with group, stratum, experience score and status.
6. Range checks: SUS items 1 to 5; TLX values 0 to 100 in steps of 5; SSQ items 0 to 3.
7. Write every cleaning decision in a `cleaning_log.txt` (what, why, which code).

Expect: for every `completed` participant, two valid T1 runs and complete questionnaires.

If it fails: for a T1 run missing from `runs.csv` or a CSV without footer, see step 13.10.5. For a typing error that cannot be resolved against the paper sheet, leave the value empty.

### 13.9.2 Run the analysis script

Do: save as `analyse_study.py` and run in PowerShell `py analyse_study.py --demo` first (writes made-up data in the stage 7 layout to a temporary folder and analyses it), then `py analyse_study.py --data C:\dev\study-data`. Check that `RUBRIC_T1` equals the S5 rules in your frozen `ScoreRubric.cs` (R1).

The script is `tools/analyse_study.py` in this skill's `references/scripts.md`. Create it in the repository's `tools` folder with exactly that content (YOU, or AI if the Assistant can write outside `Assets`).

What it does: recomputes every T1 run from its per-run CSV (falling back to `runs.csv` only when the CSV is lost); compares groups (independent data) with Welch's t-test and the Mann-Whitney U test, pre and post within a group (paired data) with the paired t-test and the Wilcoxon signed-rank test, and post-test pass rates with Fisher's exact test; scores SUS, Raw TLX and SSQ; draws the gain and pre/post plots. The Hedges' g interval is a large-sample approximation; with 10 per group treat it as rough.

During review the script ran in `--demo` mode and on synthetic stage 7 files (per-run CSVs read by stage 7's `check_run.py`, a duplicated copy, a run without footer, a run without CSV, a code fix) with Python 3.13, pandas 3.0, scipy 1.18, matplotlib 3.11. That shows it runs, not that your data are right.

Expect: the line `T1 runs: N, recomputed from CSV: N, in-app values only: 0`, then sections PRIMARY, SECONDARY, pass/fail, SUS, TLX, SSQ; `study_wide.csv` (one row per participant), `test_runs_used.csv` and `fig_primary.png` in the data folder.

If it fails:
1. `no T1 runs found` or `runs.csv lacks Phase 9 columns` ("Phase 9" is the stage 7 format): `--data` does not point at the folder that contains `raw\`, or the stage 7 schema changed; compare with data design section 9.1.2.
2. `check_run.py not found`: copy it from the repository (step 13.9.1, item 2).
3. `WARNING: Python and in-app score differ`: `RUBRIC_T1` does not match `ScoreRubric.cs`, or a rounding difference in the in-app score. The Python value is used; record the cause.
4. `WARNING: not exactly two valid test runs`: a pre or post T1 is missing or repeated for those codes; check the session sheet and see step 13.10.5.
5. `in-app values only` above 0: those runs lost their CSV; they are analysed with in-app values. List them in the report.
6. Errors in `set_xticks` with matplotlib before 3.5: use `ax[0].set_xticks([1, 2]); ax[0].set_xticklabels(groups)`, and the same for `ax[1]`.
7. Fallback: open `test_runs_used.csv` (or `runs.csv` filtered to `T1`) in a spreadsheet, compute group means, standard deviations and a t-test there, and Hedges' g with the formula in `hedges_g`.

### 13.9.3 Interpret the output without over-claiming

Do:
1. Look at the primary result first: the difference in gain, its 95 percent CI and Hedges' g with its CI.
2. Read it like this: if the CI of the difference lies entirely above 0, the data are consistent with the trainer helping; the size of the benefit is anywhere within the CI. If the CI includes 0, the study cannot tell; it does not show "no effect".
3. Check the non-parametric p-values agree in direction with the t-tests. If they disagree (one below 0.05, one above), report both and treat the result as uncertain.
4. Look at the plots for outliers (one person far from the rest). Do not remove them unless the session sheet records a technical fault; if you remove one, report the result with and without.
5. Secondary outcomes: report them all, labelled secondary. Do not promote one to "main finding" because it happened to be significant.
6. Report withdrawals per group and reasons. If more VR participants than control participants withdrew because of sickness, the remaining VR group is a selected one (those who tolerate VR); say so.
7. Optional, if your supervisor asks for it: an ANCOVA (post-test score adjusted for pre-test) using `statsmodels` (`py -m pip install statsmodels`; then `smf.ols("post_score ~ pre_score + C(group)", data=df).fit().summary()` with `df` read from `study_wide.csv` in the data folder). It is never less sensitive than gain scores and clearly better when the pre/post correlation is low. Decide before the main study which one is primary; this manual makes the gain score primary, but if the pilot data show r below about 0.5, make ANCOVA primary in the protocol instead.

Expect: a results paragraph of the form "The VR group improved by X points more than the control group (95% CI A to B; Hedges' g = G, 95% CI C to D; Welch p = P)."

If it fails: if you are unsure how to phrase a result, write the numbers and the plain-language meaning separately and ask your supervisor to check the wording.

## Step 13.10: Failsafes for the study as a whole

Why: small studies go wrong in predictable ways; plan the response now.

### 13.10.1 Fewer participants than planned

Do: keep recruiting until the agreed end date. If fewer than 20 complete: report the actual number, the recruitment period and channels; keep the same analysis; report effect sizes with their (wider) CIs and present the study as a pilot or feasibility study. If fewer than 6 per group, report descriptive results only, plus individual plots, and do not run significance tests on the group comparison.

Expect: a report that is honest about its size rather than a missing chapter.

If it fails: if recruitment is near zero, offer the study as a short version (design A, one group, about 1 hour) to reach more people, and present it as a feasibility result: usability, sickness, and change over practice. Say clearly that design A cannot separate the trainer from practice effects.

### 13.10.2 No real aircraft or no safety pilot

Do: use the safe default from step 13.4.1 (T1 plus expert rating). In the report, state that transfer to a real aircraft was not tested and list it as future work, with the safety requirements.

Expect: a complete study without any real flight.

If it fails: if T1 itself cannot be built, use the S5 substitute from step 13.4.2; if no expert raters exist, report T1 metrics only (step 13.4.3).

### 13.10.3 Many participants get cybersick

Do: if 2 or more of the first 6 participants stop for sickness, or median SSQ after training rises sharply over baseline, pause recruitment. Apply fixes that leave the flight task unchanged: shorter blocks (5 to 7 minutes) with seated breaks, seated flying, a fixed ground reference, a steady 72 fps (Phase 10), a smaller or optional FPV panel, no artificial camera motion. Tell the ethics office about the protocol change, restart, report the change, and analyse before and after it separately as a check.

Expect: lower withdrawal after the fix.

If it fails: if sickness stays high, report it as a central finding (it matters for any VR trainer), and complete the study with seated flying and shorter blocks for everyone, with fresh participants from the change onward.

### 13.10.4 No significant difference

Do: report it fully. Give the CI and say which effect sizes it rules out (for example "effects larger than B points are unlikely"). Look at secondary outcomes and the expert rating for patterns, labelled exploratory. Discuss reasons: small sample, T1 too easy or too hard, 30 minutes too little practice, a control condition that was already effective, the test flown in the same simulator. A null result from a well-run study is a valid final-project result.

Expect: a discussion section with concrete next-study suggestions.

If it fails: do not re-run the analysis with different outcomes, subsets or tests until something becomes significant. If you do any extra analysis, label it exploratory.

### 13.10.5 Missing log files

Do:
1. Prevention: copy the logs (stage 7 step 7.6) before the participant leaves and check that `runs.csv` has a row for every run on the session sheet; never delete or move the game's `logs` folder during the study; keep the hand-written T1 score as backup.
2. T1 CSV exists but its `runs.csv` row is missing: nothing to do; the script recomputes from the CSV.
3. T1 CSV has no `# end` footer (game closed, crashed or Link lost): the script excludes it as technical. If the session sheet shows the flight was actually completed, run `py tools\check_run.py <file>` (stage 7 step 7.8) and decide whether to count it by a rule written in `cleaning_log.txt` before you look at any group results; apply the same rule to every such run.
4. CSV missing but `runs.csv` row exists: the script uses the in-app values (`source` = `app` in `test_runs_used.csv`).
5. Both gone: that T1 value is missing. Do not invent it. Keep the participant in the questionnaire analyses; report the number missing per group.

Expect: missing data counted and explained in the report.

If it fails: if more than 3 participants lose logs, stop and fix logging before continuing (stage 7 steps 7.7 and 7.8, then stage 8 bug bash rows D1 and D2 with 20 test codes from `P900`).

## Step 13.11: Deliverables

Why: the study is only useful once others can read, see and repeat it.

### 13.11.1 Report

Do: write the report with these sections:
1. Abstract (250 words: question, design, n, primary result with CI, conclusion).
2. Introduction: why quadplane training is hard; why VR; the research question and hypotheses.
3. Related work: VR and simulator training for UAV pilots; the instruments used.
4. System: architecture (headset, radio, SITL), flight model limits (generic SITL QuadPlane model unless tuned to `<REAL_AIRFRAME>`), scenarios, scoring (stages 1 to 12, briefly).
5. Method: design, participants, inclusion/exclusion, randomisation, procedure (session table), measures, test scenario, ethics approval number, analysis plan, sample-size statement (step 13.8).
6. Results: participant flow (recruited, allocated, withdrew, analysed per group), baseline table (experience, pre-test per group), primary result, secondary results, questionnaires, fidelity ratings, figures.
7. Discussion: what the results mean and do not mean, threats to validity (step 13.11.5), comparison with related work, future work (real-aircraft transfer test, larger sample, retention test after a week).
8. Conclusion.
9. Appendices: protocol, forms, briefing script, rubric, analysis script.

Expect: every number in Results can be traced to the script output.

If it fails: if your institution has a required template or length, it overrides this list; map these sections into it.

### 13.11.2 Demo video shot list (3 to 4 minutes)

Do: record the game window on the PC monitor (it mirrors the headset view; OBS Studio or the Windows Game Bar, Win+G) plus a phone for real-world shots. Film only consenting people; no participant faces.

1. 0:00 to 0:15: title, one-line purpose.
2. 0:15 to 0:40: the setup in the room: the PC with SITL, headset, RadioMaster Pocket, overlaid architecture diagram.
3. 0:40 to 1:10: ground-pilot view: VTOL takeoff and hover.
4. 1:10 to 1:40: transition to FBWA, a turn, FPV panel and HUD.
5. 1:40 to 2:10: back-transition and VTOL landing; debrief screen with score and replay.
6. 2:10 to 2:30: how-to panel opening automatically and by switch.
7. 2:30 to 3:10: study design in one graphic and the primary result chart.
8. 3:10 to 3:30: limits and next steps; credits.

Expect: a video that a stranger understands without narration from you (use captions).

If it fails: if the recording drops frames, lower its resolution, or capture SITL with a ground station map, and add headset footage only for short clips.

### 13.11.3 Presentation (15 to 20 minutes)

Do: about 12 slides: problem; question; system architecture; scenarios and scoring; study design (one diagram: screening, pre-test, randomise, VR vs control, post-test); participants and flow; primary result (chart, CI, effect size); secondary results; usability, workload, sickness; fidelity ratings; limits and threats; conclusion and future work. Keep a 60-second video clip ready and a backup offline copy.

Expect: a run-through within time.

If it fails: if over time, cut secondary results to one slide and move the details to backup slides.

### 13.11.4 Archive

Do: create one archive folder (and a compressed copy) containing: the v1.0 release zip, its hash and its Git tag; source repository snapshot; `sitl/params` and `sitl/start_sitl.sh`; the operator guide (stage 12 step 12.8); `protocol.md`, blank forms, briefing script, rubric; `allocation.csv` and seed; the anonymised study folder with `raw\` as pulled (no key file, no consent forms); `analyse_study.py`, `check_run.py`, the output text and figures; `cleaning_log.txt`; the report, video and slides; a `README.txt` explaining the folder. Store per your ethics approval's data-retention rules.

Expect: someone else can re-run `py analyse_study.py --data <archive>\study-data` from the archive and get the same numbers.

If it fails: if the archive is too large for the chosen storage, keep the release zip, source tag reference, data, script and documents; drop raw videos and keep a link to where they are stored.

### 13.11.5 Threats to validity (write into the report)

Do: discuss each, with what you did about it:
- Test familiarity: T1 is flown in the same VR trainer the VR group practised in; part of any advantage may be interface familiarity. Mitigated by giving both groups the pre-test in VR and holding T1 out of practice; not removed.
- Simulator to real gap: the SITL QuadPlane model is generic unless tuned; good sim scores may not mean good real flying.
- Experimenter effects: you built the trainer and run the sessions. Mitigated by scripted briefings, automatic scoring and blinded expert raters.
- Small sample and chance imbalance: stratification and pre-test adjustment help; CIs stay wide.
- Self-selection: volunteers interested in drones may learn faster than typical trainees.
- Differential drop-out from cybersickness.
- Contamination: participants talking about T1 to later participants.
- Novelty: enthusiasm for VR may raise effort short-term.
- Short training (30 minutes) and no retention test: says nothing about lasting skill.
- Multiple outcomes: only the primary result is confirmatory.

Expect: a threats subsection in the Discussion.

If it fails: if a threat turns out large in practice (for example many participants already knew the test), state it as a main limitation in the abstract.

## Stage 13 checkpoint

| Test | Pass |
| --- | --- |
| Protocol | `protocol.md` has question, hypotheses, one primary outcome, design, stop rule, allocation seed, and is dated before the first main participant |
| Ethics | Approval number or written exemption recorded |
| Pilot | 3 to 5 pilot sessions done; T1 shows no floor or ceiling; script ran on pilot data |
| Data | 20 or more completed participants, or a documented reason and the step 13.10.1 path; every participant has status and group |
| Analysis | `analyse_study.py --data C:\dev\study-data` runs without error and reports 0 runs with in-app values only (or each is explained); primary result reported with difference, CI, Hedges' g and CI |
| Deliverables | Report, video, slides and archive exist; a second person re-runs the script from the archive and gets the same primary numbers |

## If the whole phase is blocked

If you cannot run a study with participants (no ethics approval, no recruits, no room): deliver an expert-review evaluation instead. Ask 3 to 5 experienced pilots to fly all scenarios and complete the fidelity questionnaire (step 13.5.5) and SUS, and run a technical evaluation (frame rate, latency, link reliability from Phases 5 and 10). Cost: you cannot claim anything about whether novices learn; the report must say the training effect is untested and present the full study protocol as ready-to-run future work. If even expert review needs approval, present the technical evaluation and the protocol only.

## Write down

- Ethics: committee name, submission date, approval number or exemption, conditions.
- Protocol version and freeze date; app version, `trainer.parm` hash or Git commit, rubric version.
- Design decisions: groups, durations, primary outcome, stratum cut-off, allocation seed.
- Transfer test chosen (option 3 + 4, or real-flight stage) and why.
- Pilot study: number of people, changes made after it.
- Recruitment: dates, numbers screened, enrolled, allocated per group, withdrawn per group with reasons.
- Stop-rule events: count and block.
- Primary result: difference, CI, Hedges' g and CI, p-values; SUS mean; Raw TLX means; SSQ means per time point.
- Expert raters: number, agreement problems.
- Deliverables: file names and locations; archive location.

## Sources

- [Kennedy, Lane, Berbaum and Lilienthal (1993), Simulator Sickness Questionnaire (PDF copy, Uni Bremen)](https://cgvr.cs.uni-bremen.de/teaching/vr_literatur/Simulator%20Sickness%20Questionnaire,%20An%20Enhanced%20Method%20for%20Quantifying%20Simulator%20Sickness%20-%20Kennedy,%20Lane,%20Berbaum,%20Lilienthal,%201993.pdf) (multipliers, 0 to 3 scoring, copyright line; opened in review)
- [Bimberg, Weissker and Kulik (2020), On the Usage of the Simulator Sickness Questionnaire for Virtual Reality Research](https://cgvr.cs.uni-bremen.de/teaching/vr_literatur/On%20the%20Usage%20of%20the%20Simulator%20Sickness%20Questionnaire%20for%20Virtual%20Reality%20Research%20-%20Bimberg,%20Weissker,%20Kulik,%202020.pdf)
- [Sauro, SUStisfied? Little-Known System Usability Scale Facts (UXPA)](https://oldmagazine.uxpa.org/sustified)
- [Brooke (2013), SUS: A Retrospective (UXPA Journal of Usability Studies)](https://uxpa.org/?p=3799)
- [NASA Task Load Index (TLX), NASA Human Systems Integration Division](https://www.nasa.gov/human-systems-integration-division/nasa-task-load-index-tlx/)
- [NASA-TLX, Wikipedia (scale steps, pairwise weighting, Raw TLX)](https://en.wikipedia.org/wiki/NASA-TLX)
- [Keshavarz and Hecht (2011), Validating an efficient method to quantify motion sickness (catalogue entry)](https://bibliographie.ub.uni-mainz.de/catalog/publication-92376)
- [NASA-TLX paper form (copy used to check anchors)](https://www.asarif.com/notes/scales/NASA-TLX_Questionnaire.pdf)
- Stage 7 (`game-07-scoring`) and its data design: log layout, `runs.csv` columns, rubric, `check_run.py`.
- Power figures in step 13.8.1: noncentral t (`scipy.stats.nct`), re-checked with `statsmodels` 0.15 `TTestIndPower`/`TTestPower`, two-sided alpha 0.05.

## Unverified items

- SSQ labels for ratings 1 and 2 ("slight", "moderate"): the paper checked gives only the 0 to 3 scoring.
- SSQ terms of use: none found; the 1993 paper is publisher copyright.
- How often the original FMS study asked for ratings (step 13.5.6).
- The pre/post correlation for T1, and so whether gain or ANCOVA is more sensitive (known after the pilot).
- The FMS stop threshold (10 of 20) and the experience stratum cut-off (3 of 8) are project choices, not validated values.
- Whether `SIM_WIND_SPD` / `SIM_WIND_DIR` give a steady wind as expected in this SITL version (step 13.4.2, item 3).
- Stage 7 code itself (logger, rubric, `check_run.py`) is untested in Unity; the step 13.9.2 script assumes it behaves as its manual says.
- Everything about real-aircraft flights with participants: rules, permissions and insurance depend on your country, site and institution; none of it is verified here.
