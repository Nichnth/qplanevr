# Code for game-13-evaluation

Save this file as `tools/analyse_study.py` in the repository root, with exactly this content. Its comments say "Phase 9": that is the log format of stage 7 (`game-07-scoring`).

## `tools/analyse_study.py`

```python
#!/usr/bin/env python3
"""Phase 11 study analysis. Reads the Phase 9 files exactly as pulled from the headset.
Real data:  python analyse_study.py --data C:\\dev\\study-data --check-run C:\\dev\\quadplane-vr-trainer\\tools\\check_run.py
Self-test:  python analyse_study.py --demo
Needs Python 3.9+ with pandas, scipy, matplotlib."""
import argparse, glob, importlib.util, os, tempfile
import numpy as np
import pandas as pd
from scipy import stats

TEST_SCENARIO = "T1"   # id of the held-out test scenario (step 11.4)
PRIMARY = "score"      # fixed before data collection (step 11.2.3)
OUTCOMES = ["score", "land_dist_m", "trans_alt_loss_m", "hover_horiz_rms_m"]
TECH_ABORT = {"restarted", "app_quit", "debug", "no_footer"}   # not a test result (step 11.9.1)
# Phase 9 runs.csv columns (step 9.1.2), in file order.
RUNS_COLS = ("schema,run_id,participant,session,scenario,attempt,start_utc,duration_s,passed,end_reason,"
             "score,takeoff_time_s,takeoff_overshoot_m,takeoff_drift_m,hover_alt_rms_m,hover_horiz_rms_m,"
             "hover_drift_max_m,hover_heading_rms_deg,trans_alt_loss_m,trans_time_s,cruise_alt_rms_m,"
             "land_dist_m,land_vz_ms,smooth_per_s,limit_count,limit_time_s,app_version,param_file,rubric,"
             "sample_hz,rows,dropped_rows,log_file").split(",")
# Phase 9 rubric for S5, which ScoreRubric.For() also uses for T1: (metric, good, poor, weight).
# Must match ScoreRubric.cs version R1; on radio path A2 remove smooth_per_s (Phase 9 step 9.4.2).
RUBRIC_T1 = [("takeoff_drift_m", 1, 6, 0.10), ("hover_alt_rms_m", 0.5, 3, 0.10),
             ("hover_horiz_rms_m", 1, 5, 0.10), ("trans_alt_loss_m", 2, 15, 0.15),
             ("cruise_alt_rms_m", 3, 15, 0.05), ("land_dist_m", 1, 8, 0.15),
             ("land_vz_ms", 0.5, 2.0, 0.15), ("smooth_per_s", 0.5, 3, 0.05), ("limit_count", 0, 3, 0.15)]

SSQ_N = ["general_discomfort", "increased_salivation", "sweating", "nausea",
         "difficulty_concentrating", "stomach_awareness", "burping"]
SSQ_O = ["general_discomfort", "fatigue", "headache", "eyestrain",
         "difficulty_focusing", "difficulty_concentrating", "blurred_vision"]
SSQ_D = ["difficulty_focusing", "nausea", "fullness_of_head", "blurred_vision",
         "dizzy_eyes_open", "dizzy_eyes_closed", "vertigo"]
SSQ_ITEMS = sorted(set(SSQ_N + SSQ_O + SSQ_D))          # 16 symptoms
TLX = ["mental", "physical", "temporal", "performance", "effort", "frustration"]


def rubric_score(m):
    sw = sum(w for _, _, _, w in RUBRIC_T1)
    tot = 0.0
    for k, good, bad, w in RUBRIC_T1:
        v = m.get(k, np.nan)
        s = 0.0 if pd.isna(v) else min(1.0, max(0.0, (bad - v) / (bad - good)))
        tot += w * s
    return round(100 * tot / sw, 1)


def sus_score(df):
    odd = (df[[f"q{i}" for i in (1, 3, 5, 7, 9)]] - 1).sum(axis=1)
    even = (5 - df[[f"q{i}" for i in (2, 4, 6, 8, 10)]]).sum(axis=1)
    return (odd + even) * 2.5                           # 0..100, not a percentage


def ssq_scores(df):
    n, o, d = df[SSQ_N].sum(axis=1), df[SSQ_O].sum(axis=1), df[SSQ_D].sum(axis=1)
    return pd.DataFrame({"ssq_n": n * 9.54, "ssq_o": o * 7.58,
                         "ssq_d": d * 13.92, "ssq_total": (n + o + d) * 3.74})


def welch_ci(a, b):
    va, vb = a.var(ddof=1) / len(a), b.var(ddof=1) / len(b)
    se = np.sqrt(va + vb)
    df = (va + vb) ** 2 / (va ** 2 / (len(a) - 1) + vb ** 2 / (len(b) - 1))
    diff, t = a.mean() - b.mean(), stats.t.ppf(0.975, df)
    return diff, diff - t * se, diff + t * se


def hedges_g(a, b):
    n1, n2 = len(a), len(b)
    sp = np.sqrt(((n1 - 1) * a.var(ddof=1) + (n2 - 1) * b.var(ddof=1)) / (n1 + n2 - 2))
    g = (a.mean() - b.mean()) / sp * (1 - 3 / (4 * (n1 + n2) - 9))
    se = np.sqrt((n1 + n2) / (n1 * n2) + g ** 2 / (2 * (n1 + n2)))  # large-sample approximation
    return g, g - 1.96 * se, g + 1.96 * se


def describe(name, s):
    s = s.dropna()
    print(f"  {name:8s} n={len(s):2d} mean={s.mean():7.2f} sd={s.std(ddof=1):6.2f} "
          f"median={s.median():7.2f} min={s.min():7.2f} max={s.max():7.2f}")


def compare_groups(label, df, col):
    a = df.loc[df.group == "VR", col].dropna()
    b = df.loc[df.group == "CONTROL", col].dropna()
    print(f"\n{label} [{col}]")
    describe("VR", a); describe("CONTROL", b)
    if len(a) < 2 or len(b) < 2:
        print("  too few values to compare"); return
    diff, lo, hi = welch_ci(a, b)
    g, glo, ghi = hedges_g(a, b)
    print(f"  difference VR-CONTROL = {diff:.2f}, 95% CI [{lo:.2f}, {hi:.2f}]")
    print(f"  Welch t-test p = {stats.ttest_ind(a, b, equal_var=False).pvalue:.3f}; "
          f"Mann-Whitney U p = {stats.mannwhitneyu(a, b).pvalue:.3f}")
    print(f"  Hedges g = {g:.2f}, approx 95% CI [{glo:.2f}, {ghi:.2f}]")


def compare_paired(label, pre, post):
    ok = pre.notna() & post.notna()
    pre, post = pre[ok], post[ok]
    d = post - pre
    print(f"\n{label}: n={len(d)} mean change={d.mean():.2f} sd={d.std(ddof=1):.2f}")
    if len(d) < 3:
        print("  too few pairs"); return
    t = stats.t.ppf(0.975, len(d) - 1) * d.std(ddof=1) / np.sqrt(len(d))
    print(f"  95% CI of change [{d.mean() - t:.2f}, {d.mean() + t:.2f}]; "
          f"paired t p = {stats.ttest_rel(post, pre).pvalue:.3f}")
    if (d != 0).any():
        print(f"  Wilcoxon signed-rank p = {stats.wilcoxon(post, pre).pvalue:.3f}")


def load_check_run(path):
    if not path or not os.path.exists(path):
        return None
    spec = importlib.util.spec_from_file_location("check_run", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def test_runs(raw_dir, cr):
    """One row per T1 run. Metrics recomputed from the per-run CSV with Phase 9 check_run.py
    (authoritative); the runs.csv row (in-app values) is used only when the run CSV is missing."""
    found = glob.glob(os.path.join(raw_dir, "**", "runs.csv"), recursive=True)
    app = pd.concat([pd.read_csv(f, dtype={"run_id": str, "participant": str, "scenario": str})
                     for f in found], ignore_index=True) if found else pd.DataFrame(columns=RUNS_COLS)
    missing = [c for c in RUNS_COLS if c not in app.columns]
    if missing:
        raise SystemExit(f"runs.csv lacks Phase 9 columns {missing} (schema changed?)")
    app = app.drop_duplicates(["participant", "run_id"])       # each pull repeats earlier rows
    app = app[app.scenario == TEST_SCENARIO]
    out = {}
    pattern = os.path.join(raw_dir, "**", f"P*_S*_{TEST_SCENARIO}_A*_*.csv")
    files = glob.glob(pattern, recursive=True)
    if files and cr is None:
        raise SystemExit("per-run CSVs found but check_run.py not found: pass --check-run (step 11.9.2)")
    for f in files:
        meta, rows, footer, bad = cr.load(f)
        key = (meta.get("participant"), meta.get("run_id"))
        if key in out or meta.get("scenario") != TEST_SCENARIO:
            continue
        m = cr.compute(meta, rows)
        r = {"participant": key[0], "run_id": key[1], "session": int(meta["session"]),
             "attempt": int(meta["attempt"]), "start_utc": meta["start_utc"],
             "duration_s": rows[-1]["t_s"] if rows else np.nan, "source": "csv",
             "passed": float(footer["passed"]) if footer else np.nan,
             "end_reason": footer.get("reason", "") if footer else "no_footer",
             "dropped_rows": float(footer.get("dropped", 0)) if footer else np.nan}
        r.update(m)
        out[key] = r
    for _, a in app.iterrows():
        key = (a.participant, a.run_id)
        if key not in out:
            r = {c: a[c] for c in RUNS_COLS if c not in ("schema", "log_file")}
            r["source"] = "app"
            out[key] = r
    t = pd.DataFrame(list(out.values()))
    fixes = os.path.join(os.path.dirname(raw_dir), "code_fixes.csv")   # run_id,wrong,right (step 11.7.4)
    if os.path.exists(fixes) and not t.empty:
        for _, f in pd.read_csv(fixes, dtype=str).iterrows():
            hit = (t.run_id == f.run_id) & (t.participant == f.wrong)
            t.loc[hit, "participant"] = f.right
            app.loc[(app.run_id == f.run_id) & (app.participant == f.wrong), "participant"] = f.right
            print(f"code fix: run {f.run_id} {f.wrong} -> {f.right} ({int(hit.sum())} row)")
    if t.empty:
        raise SystemExit(f"no {TEST_SCENARIO} runs found under {raw_dir} (step 11.9.1)")
    t["score_python"] = [rubric_score(r) for r in t.to_dict("records")]
    t = t.merge(app[["participant", "run_id", "score"]].rename(columns={"score": "score_app"}),
                on=["participant", "run_id"], how="left")
    t["score"] = t["score_python"]
    diff = (t.score - t.score_app).abs()
    if (diff > 1.0).any():
        print("WARNING: Python and in-app score differ by more than 1 point (Phase 9 step 9.8.5):")
        print(t.loc[diff > 1.0, ["participant", "run_id", "score", "score_app"]].to_string(index=False))
    print(f"{TEST_SCENARIO} runs: {len(t)}, recomputed from CSV: {(t.source == 'csv').sum()}, "
          f"in-app values only: {(t.source == 'app').sum()}")
    return t


def load(data_dir, cr):
    p = pd.read_csv(os.path.join(data_dir, "participants.csv"), dtype={"participant": str})
    runs = test_runs(os.path.join(data_dir, "raw"), cr)
    q = {}
    for name in ("sus", "tlx", "ssq"):
        path = os.path.join(data_dir, f"{name}.csv")
        q[name] = pd.read_csv(path, dtype={"participant": str}) if os.path.exists(path) else None
    return p, runs, q


def make_demo(folder, seed=1):
    """Writes made-up data in the real layout: participants.csv, questionnaires, raw/<pull>/logs/runs.csv."""
    rng = np.random.default_rng(seed)
    ids = [f"P{i:03d}" for i in range(1, 21)]
    groups = ["VR", "CONTROL"] * 10
    pd.DataFrame({"participant": ids, "group": groups, "stratum": "LOW",
                  "experience_score": rng.integers(0, 6, 20), "status": "completed",
                  "notes": ""}).to_csv(os.path.join(folder, "participants.csv"), index=False)
    rows = []
    for pid, grp in zip(ids, groups):
        skill = rng.normal(0, 1)
        for k, gain in enumerate((0.0, 1.2 if grp == "VR" else 0.4)):
            q = skill + gain + rng.normal(0, 0.4)           # higher = better pilot
            run_id = f"20270301T1{k}{int(pid[1:]):02d}00Z"
            m = {k: max(0.0, g + (bad - g) * (0.6 - 0.25 * q + rng.normal(0, 0.15)))
                 for k, g, bad, _ in RUBRIC_T1}                  # other metrics stay empty
            if q < -1.2:
                m["land_dist_m"] = m["land_vz_ms"] = np.nan      # never landed: metric empty
            r = {"schema": 1, "run_id": run_id, "participant": pid, "session": 1, "scenario": TEST_SCENARIO,
                 "attempt": k + 1, "start_utc": f"2027-03-01T1{k}:{int(pid[1:]):02d}:00.0000000Z",
                 "duration_s": round(rng.uniform(300, 480), 1), "end_reason": "pass" if q > 0 else "timeout",
                 "passed": int(q > 0), **m, "app_version": "1.0.0", "param_file": "demo", "rubric": "R1",
                 "sample_hz": 25, "rows": 9000, "dropped_rows": 0,
                 "log_file": f"{pid}_S01_{TEST_SCENARIO}_A{k + 1:02d}_{run_id}.csv"}
            r["score"] = rubric_score(r)
            rows.append(r)
    logs = os.path.join(folder, "raw", "2027-03-01_1800", "logs")
    os.makedirs(logs)
    pd.DataFrame(rows).reindex(columns=RUNS_COLS).to_csv(os.path.join(logs, "runs.csv"), index=False, float_format="%.4g")
    pd.DataFrame({"participant": ids[::2], **{f"q{i}": rng.integers(1, 6, 10) for i in range(1, 11)}}
                 ).to_csv(os.path.join(folder, "sus.csv"), index=False)
    pd.DataFrame({"participant": ids, **{c: rng.integers(0, 21, 20) * 5 for c in TLX}}
                 ).to_csv(os.path.join(folder, "tlx.csv"), index=False)
    pd.DataFrame([{"participant": pid, "timepoint": tp,
                   **{s: int(rng.integers(0, 2 if tp == "baseline" else 3)) for s in SSQ_ITEMS}}
                  for pid in ids for tp in ("baseline", "after_training", "after_posttest")]
                 ).to_csv(os.path.join(folder, "ssq.csv"), index=False)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default="study_data")
    ap.add_argument("--check-run", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "check_run.py"))
    ap.add_argument("--demo", action="store_true")
    ap.add_argument("--no-plots", action="store_true")
    args = ap.parse_args()
    if args.demo:
        args.data = tempfile.mkdtemp(prefix="p11demo_")
        make_demo(args.data)
        print("Demo data written to", args.data)
    p, runs, q = load(args.data, load_check_run(args.check_run))

    # 1. Cleaning: completed participants; test runs that ended as a real result (pass or fail).
    print("Participants by group and status:")
    print(p.groupby(["group", "status"]).size().to_string())
    keep = p[p.status == "completed"][["participant", "group"]]
    t = runs[~runs.end_reason.isin(TECH_ABORT) & runs.passed.notna()]
    t = t.sort_values(["participant", "start_utc"])
    pre = t.groupby("participant").first()          # earliest valid test run = pre-test
    post = t.groupby("participant").last()          # latest valid test run = post-test
    n_runs = t.groupby("participant").size()
    odd = n_runs[n_runs != 2]
    if len(odd):
        print("WARNING: not exactly two valid test runs (check session sheet):", odd.to_dict())
    w = keep.set_index("participant")
    two = n_runs.reindex(w.index).fillna(0) >= 2
    for c in OUTCOMES:
        w[f"pre_{c}"] = pre[c]
        w[f"post_{c}"] = post[c].reindex(w.index).where(two)
        w[f"gain_{c}"] = w[f"post_{c}"] - w[f"pre_{c}"]
    w["post_pass"] = (post.passed.reindex(w.index) == 1).where(two)
    w = w.reset_index()

    # 2. Primary outcome: gain on the test scenario, VR vs CONTROL.
    print("\n=== PRIMARY ===")
    compare_groups("Gain (post - pre) on test scenario", w, f"gain_{PRIMARY}")
    print("\n=== SECONDARY ===")
    compare_groups("Post-test score", w, f"post_{PRIMARY}")
    for c in OUTCOMES[1:]:
        compare_groups("Post-test", w, f"post_{c}")
    for g in ("VR", "CONTROL"):
        sub = w[w.group == g]
        compare_paired(f"{g}: pre -> post {PRIMARY}", sub[f"pre_{PRIMARY}"], sub[f"post_{PRIMARY}"])
    pp = w.dropna(subset=["post_pass"])
    tab = pd.crosstab(pp.group, pp.post_pass.astype(bool)).reindex(
        index=["VR", "CONTROL"], columns=[True, False], fill_value=0)
    print("\nPost-test passed (True/False):\n" + tab.to_string())
    print(f"  Fisher exact p = {stats.fisher_exact(tab.values).pvalue:.3f}")

    # 3. Questionnaires.
    if q["sus"] is not None:
        s = sus_score(q["sus"].merge(keep, on="participant")); print(); describe("SUS (VR)", s)
    if q["tlx"] is not None:
        tl = q["tlx"].merge(keep, on="participant")
        tl["raw_tlx"] = tl[TLX].mean(axis=1)
        compare_groups("NASA-TLX (raw) after post-test", tl, "raw_tlx")
    if q["ssq"] is not None:
        sq = pd.concat([q["ssq"], ssq_scores(q["ssq"])], axis=1).merge(keep, on="participant")
        print("\nSSQ total score by group and timepoint:")
        print(sq.groupby(["group", "timepoint"]).ssq_total.agg(["count", "mean", "median", "std"]).round(1).to_string())

    out = os.path.join(args.data, "study_wide.csv")
    w.to_csv(out, index=False)
    runs.to_csv(os.path.join(args.data, "test_runs_used.csv"), index=False)
    print("\nSaved", out)

    # 4. Charts.
    if not args.no_plots:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot as plt
        fig, ax = plt.subplots(1, 2, figsize=(9, 4))
        groups = ["VR", "CONTROL"]
        data = [w.loc[w.group == g, f"gain_{PRIMARY}"].dropna() for g in groups]
        ax[0].boxplot(data, showfliers=False)
        ax[0].set_xticks([1, 2], groups)
        jit = np.random.default_rng(0)
        for i, d in enumerate(data, 1):
            ax[0].scatter(np.full(len(d), i) + jit.uniform(-0.08, 0.08, len(d)), d, s=18)
        ax[0].axhline(0, lw=0.8, color="grey")
        ax[0].set_title(f"Gain in {PRIMARY} (post - pre)")
        for g, colour in zip(groups, ("tab:blue", "tab:orange")):
            for _, r in w[w.group == g].iterrows():
                ax[1].plot([0, 1], [r[f"pre_{PRIMARY}"], r[f"post_{PRIMARY}"]], color=colour, alpha=0.5)
            ax[1].plot([], [], color=colour, label=g)
        ax[1].set_xticks([0, 1], ["pre-test", "post-test"])
        ax[1].set_title(f"{PRIMARY} per participant"); ax[1].legend()
        fig.tight_layout()
        fig.savefig(os.path.join(args.data, "fig_primary.png"), dpi=200)
        print("Saved", os.path.join(args.data, "fig_primary.png"))


if __name__ == "__main__":
    main()
```
