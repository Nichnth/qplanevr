# Flight data guide

How the flight data is stored during a test, and how to put it in the Google Sheet. The questionnaires are not covered: Google Forms stores those answers in the sheet by itself.

## 1. Where the data is stored

The game saves every passed or failed flight by itself, in this folder:

`%USERPROFILE%\AppData\LocalLow\Nichnth\Quadplane VR Trainer\runs`

To open it, press **Win + R**, paste the path and press Enter.

| File | Contents |
|---|---|
| `flights.csv` | **The one you need.** One row per flight: participant, mission, status, fail reason, time and the 14 metrics. |
| `L<level>_<date>_<time>_score.csv` | The score details of one flight. Level 6 is the mission. |
| `L<level>_<date>_<time>.csv` | The flight path, 10 samples per second. |
| `history.json` | The attempts the game shows on its score panel. |
| `participant.txt` | The code of the current participant. |

Flights stopped from the menu, or ended by a lost link or the headset coming off, are **not** saved. Repeat them.

## 2. During the test, for each participant

1. Close the game and restart `sitl\Start SITL.cmd`.
2. Run `usertest\Set participant.cmd` and type the code, for example `P01`. **Without this step, nothing is written to `flights.csv`.** Use the same code as in the Google Form.
3. Open `Builds\Game\Quadplane VR Trainer.exe`. The mission button must say "(P01 pre-test)".
4. They fly the mission once (pre-test), then Levels 1 to 5, then the mission once more (post-test).

## 3. Put the flights in the sheet

1. Run `usertest\Copy flights to sheet.cmd` and type the participant's code. An empty code copies everyone.
2. In the Data Penerbangan tab, find the first empty row. Paste three times **in that same row** with **Ctrl+Shift+V**. Press Enter in the helper window after each paste.

   | Paste | Column | Contents |
   |---|---|---|
   | 1 | B | Participant |
   | 2 | D | Mission |
   | 3 | F | Status, fail reason, time and the 14 metrics (fills F to V) |

3. Compare Skor (column W) with the scores in the helper window. A difference of 0.01 is only rounding.
4. Copy the `runs` folder to a safe place.

Do not paste over columns A, C, E and W: they are formulas. Empty metric cells are correct: that metric was not measured in that flight.

## 4. Before P01: practise, then clear the dummy data

1. In Data Penerbangan, clear `B6:B104`, `D6:D104` and `F6:V104`.
2. Copy `usertest\dummy\runs\flights.csv` (11 made-up flights of P01) to the real `runs` folder, if there is no `flights.csv` there yet.
3. Run `usertest\Copy flights to sheet.cmd` and type `P01`.
4. Paste the three blocks at `B6`, `D6` and `F6`, then compare with this table:

| Row | Misi | Status | Alasan gagal | Skor |
|---|---|---|---|---|
| 6 | Pre-test | Gagal | Terlalu rendah saat FBWA | 28.80 |
| 7 | Level 1 | Lulus |  | 57.00 |
| 8 | Level 2 | Lulus |  | 69.59 |
| 9 | Level 3 | Gagal | Terlalu rendah saat FBWA | 49.40 |
| 10 | Level 3 | Lulus |  | 60.81 |
| 11 | Level 4 | Gagal | Pendaratan tidak memenuhi syarat | 15.43 |
| 12 | Level 4 | Gagal | Terlalu rendah saat FBWA | 16.33 |
| 13 | Level 4 | Lulus |  | 70.44 |
| 14 | Level 5 | Gagal | Crash | 45.36 |
| 15 | Level 5 | Lulus |  | 64.85 |
| 16 | Post-test | Lulus |  | 78.45 |

5. **Delete `flights.csv` from the real `runs` folder** and clear the same three ranges again. Otherwise the made-up flights mix with the real P01.

`Practise with dummy data.cmd` does the same without step 2: it reads the dummy folder directly.

Never use the made-up flights in the report.

## 5. After all participants

1. Run `Set participant.cmd` and press Enter without a code. This ends the test.
2. Check that every participant has one Pre-test row and one Post-test row.
