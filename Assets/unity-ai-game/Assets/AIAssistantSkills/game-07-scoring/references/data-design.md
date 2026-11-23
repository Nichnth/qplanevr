# Log format, metrics and scoring rubric

Copy this file to `docs/data-dictionary.md` in the repository (step 7.1). Do not rename columns or header keys.

## Per-sample flight log (one file per run)

File name: `<code>_S<session>_<scenario>_A<attempt>_<run_id>.csv`, for example `P007_S02_S3_A01_20261120T101502Z.csv`. `run_id` is the UTC start time.

Layout: header lines `# key=value`, one column-name line, data rows, then a footer `# end rows=<n> dropped=<n> passed=<0|1> reason=<text>`. No footer means the run did not close cleanly (step 9.8.4).

Header keys: `schema` (`1`), `app_version`, `param_file` (the parameter parameter file version), `rubric`, `participant`, `session`, `scenario`, `scenario_name`, `attempt`, `run_id`, `start_utc`, `objectives` (per-step kinds joined with `|`, one entry per the lesson), `target_alt_m`, `target_en_m` (`east;north` or `none`), `target_heading_deg` (or `none`; logged for information, not used by any metric), `cruise_alt_m`, `pad_en_m`, `transition_airspeed_ms`, `settle_s`, `touchdown_alt_m`, `vz_window_s`, `reach_frac`, `trans_extra_s`, `origin_lat_e7`, `origin_lon_e7` (SITL home, or `none`), `sample_hz`, `limit_bits`. Every constant the metrics use is in the header, so a file can be re-analysed without the app's source.

Columns (25 Hz, all numbers with `.` as decimal separator, no thousands separator, empty field means no value):

| # | Column | Unit | Meaning |
| --- | --- | --- | --- |
| 1 | `t_s` | s | Time since run start, app clock |
| 2 | `boot_ms` | ms | Vehicle `time_boot_ms` of the position sample (vehicle clock) |
| 3, 4 | `lat_e7`, `lon_e7` | deg x 1e7 | Raw GLOBAL_POSITION_INT position |
| 5, 6 | `e_m`, `n_m` | m | East and North of SITL home (same WGS84 conversion as Phase 4) |
| 7 | `alt_m` | m | Height above SITL home (`relative_alt`) |
| 8 to 10 | `roll_deg`, `pitch_deg`, `yaw_deg` | deg | Attitude; yaw 0 to 360, 0 = North, clockwise |
| 11 to 13 | `airspeed_ms`, `groundspeed_ms`, `climb_ms` | m/s | VFR_HUD (updates at 5 Hz) |
| 14 | `mode` | - | ArduPlane `custom_mode` number (0 MANUAL, 5 FBWA, 17 QSTABILIZE, 18 QHOVER, 19 QLOITER, 20 QLAND, 21 QRTL) |
| 15 | `armed` | 0/1 | Armed flag from HEARTBEAT |
| 16 to 19 | `rc1` to `rc4` | us | PWM sent for roll, pitch, throttle, yaw (0 = not known) |
| 20 | `obj` | - | Current objective index (-1 = none) |
| 21 | `limits` | bit field | Bit i set while limit i is violated: 0 bank, 1 min_alt, 2 fence, 3 low_airspeed, 4 hard (crash) |
| 22 | `fresh` | 0/1 | 1 if `boot_ms` changed since the previous row (new telemetry) |
| 23 | `link_ok` | 0/1 | Position telemetry younger than 0.5 s |
| 24 | `frame_ms` | ms | Unity frame time, for hitch diagnosis |

Vehicle-state metrics use only rows with `fresh = 1` and the vehicle clock (`boot_ms`), so network jitter does not distort times. Stick and limit metrics use all rows and `t_s`.

## Per-run summary (`runs.csv`, one row per run, append-only)

Columns in this exact order:

`schema, run_id, participant, session, scenario, attempt, start_utc, duration_s, passed, end_reason, score, takeoff_time_s, takeoff_overshoot_m, takeoff_drift_m, hover_alt_rms_m, hover_horiz_rms_m, hover_drift_max_m, hover_heading_rms_deg, trans_alt_loss_m, trans_time_s, cruise_alt_rms_m, land_dist_m, land_vz_ms, smooth_per_s, limit_count, limit_time_s, app_version, param_file, rubric, sample_hz, rows, dropped_rows, log_file`

the later study reads these names; do not rename them. An empty field means the metric does not apply or could not be computed. `passed` is the the lesson framework result; `score` is the 0 to 100 rubric value. Analyse both.

## Metric definitions

Windows. The lesson generator tags every step with a kind, and consecutive steps often share one (S1: Arm and Climb are `takeoff`; Select QLAND, Land and Disarm are `landing`). The window W of a kind is the set of fresh rows whose `obj` is one of these steps:
- `takeoff`, `transition`, `landing`: the first unbroken block of steps of that kind. (S5's later "Climb to 30 m", also tagged `takeoff`, is excluded.)
- `hover`: the first step of that kind only. (In S2 the later hover-tagged steps are slides, turns and a low hover, which would distort a hold metric.)
- `cruise`: every step of that kind (S3: Gate A and Gate B).

Notation: h_i = `alt_m`, (E_i, N_i) = East/North, psi_i = `yaw_deg`, t_i = `boot_ms`/1000. RMS(x) = sqrt(mean(x_i^2)). wrap(d) maps an angle difference into [-180, 180). A window with fewer than 2 rows gives empty metrics.

| Metric | Window | Formula | Unit |
| --- | --- | --- | --- |
| `takeoff_time_s` | takeoff | t(first sample with h >= reach_frac x target_alt) - t(first armed sample) | s |
| `takeoff_overshoot_m` | takeoff | max(0, max h after reaching - target_alt) | m |
| `takeoff_drift_m` | takeoff | max over samples after arming of the horizontal distance from the arming position | m |
| `hover_alt_rms_m` | hover, after `settle_s` | RMS(h_i - target_alt) | m |
| `hover_horiz_rms_m` | hover, after settle | RMS of horizontal distance to the target point (or, if `target_en_m=none`, to the first settled position) | m |
| `hover_drift_max_m` | hover, after settle | max horizontal distance from the first settled position | m |
| `hover_heading_rms_deg` | hover, after settle | RMS(wrap(psi_i - psi of the first settled sample)). the lesson framework's heading target belongs to the S2 turn steps, not the hover hold, so it is not used | deg |
| `trans_alt_loss_m` | from t_s = first sample in the transition window whose mode is not a Q mode (17 to 21), i.e. FBWA selected | max(0, h(t_s) - min h over all fresh rows in [t_s, t_e + trans_extra_s]); if t_e is never reached, up to the end of the window | m |
| `trans_time_s` | same | t_e - t_s, with t_e = first fresh row from t_s on (any step) with airspeed >= `transition_airspeed_ms` | s |
| `cruise_alt_rms_m` | cruise | RMS(h_i - cruise_alt) | m |
| `land_dist_m` | landing | touchdown = first sample, after h > 2 m was seen in the window, with h <= `touchdown_alt_m` or disarmed; distance from touchdown position to the pad centre | m |
| `land_vz_ms` | landing | mean descent rate over the last `vz_window_s` before touchdown: (h_j - h_td)/(t_td - t_j), j = last sample with t <= t_td - vz_window_s; positive = descending | m/s |
| `smooth_per_s` | whole run, armed rows | sum over rows of (abs(d rc1) + abs(d rc2) + abs(d rc3) + abs(d rc4))/500, divided by the armed time. "Full stick deflections per second"; lower is smoother | 1/s |
| `limit_count` | whole run | number of 0-to-1 transitions of any limit bit | count |
| `limit_time_s` | whole run | total time with any limit bit set | s |

Limits to repeat in the study report:
- Airspeed comes from VFR_HUD at 5 Hz, so `trans_time_s` has about 0.2 s resolution.
- `land_vz_ms` uses height differences, not the vehicle's vertical speed estimate.
- SITL `relative_alt` on the ground should read about 0 at home; step 9.7.3 checks it. If a pad is not at home elevation, change `touchdown_alt_m`.
- `transition_airspeed_ms` is `FlightView.fwAirspeed` (the larger of `AIRSPEED_MIN`, named `ARSPD_FBW_MIN` on older firmware, and `Q_ASSIST_SPEED`; SITL default 18 m/s).
- The lesson generator tags unscored set-up steps (S4 steps 1 to 5) with kind `none`. Any kind other than the five above belongs to no window, so those steps yield no takeoff, transition or cruise values; `smooth_per_s` and the limit metrics still cover the whole run.

## Scoring rubric (starting values, tunable)

Every metric is "lower is better". For a metric value m with a "good" threshold g and a "poor" threshold b:

sub-score s = clamp((b - m)/(b - g), 0, 1), and s = 0 if the metric could not be computed (for example, never reached the target height).

Score = 100 x sum(w_k s_k) / sum(w_k). Points lost on metric k = 100 x w_k (1 - s_k)/sum(w). The debrief lists the three metrics with the most lost points as the "main errors".

| Scenario | Metric | Good g | Poor b | Weight |
| --- | --- | --- | --- | --- |
| S1 takeoff | `takeoff_time_s` | 10 | 40 | 0.20 |
| | `takeoff_overshoot_m` | 0.5 | 5 | 0.20 |
| | `takeoff_drift_m` | 1 | 6 | 0.30 |
| S2 hover | `hover_alt_rms_m` | 0.5 | 3 | 0.25 |
| | `hover_horiz_rms_m` | 1 | 5 | 0.20 |
| | `hover_drift_max_m` | 1.5 | 8 | 0.10 |
| | `hover_heading_rms_deg` | 5 | 30 | 0.15 |
| S3 transition | `trans_alt_loss_m` | 2 | 15 | 0.30 |
| | `trans_time_s` | 8 | 25 | 0.15 |
| | `cruise_alt_rms_m` | 3 | 15 | 0.25 |
| S4 landing | `land_dist_m` | 1 | 8 | 0.35 |
| | `land_vz_ms` | 0.5 | 2.0 | 0.35 |
| S1 to S4 each | `smooth_per_s` | 0.5 | 3 | 0.10 |
| S1 to S4 each | `limit_count` | 0 | 3 | 0.20 |
| S5 complete | `takeoff_drift_m` 0.10, `hover_alt_rms_m` 0.10, `hover_horiz_rms_m` 0.10, `trans_alt_loss_m` 0.15, `cruise_alt_rms_m` 0.05, `land_dist_m` 0.15, `land_vz_ms` 0.15, `smooth_per_s` 0.05, `limit_count` 0.15 | same g, b as above | |

Any other scenario ID (for example the later study's `T1`) uses the S5 rubric. These numbers are guesses. Tune them once in the the later study pilot study (an experienced pilot should score 85 or more, novices 20 to 70), set `ScoreRubric.Version` to `R1` and freeze it for the main study. All raw metrics are logged, so any rubric can be re-applied offline.

