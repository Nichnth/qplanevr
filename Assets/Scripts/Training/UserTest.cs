using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// User testing: who is flying, and one row per counted flight in runs/flights.csv, with the columns of the sheet
// "Data Penerbangan". The participant code (P01, P02 ...; never a name) is in runs/participant.txt, written by
// "usertest/Set participant.cmd". Without that file nothing changes and nothing extra is written.
//  - A new participant starts with only Level 1 (and the mission) open.
//  - The mission counts as the pre-test until the participant has flown a training level, then as the post-test.
// "usertest/Copy flights to sheet.cmd" puts the rows on the clipboard for the sheet.
public static class UserTest
{
    const string Key = "usertest_participant";
    static string participant = "";
    static float nextRead = -1f;

    static string CodeFile { get { return Path.Combine(FlightScorer.Folder, "participant.txt"); } }
    public static string FlightsFile { get { return Path.Combine(FlightScorer.Folder, "flights.csv"); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { participant = ""; nextRead = -1f; }

    // Empty when no user test is running. Looks at the file at most once per second.
    public static string Participant
    {
        get
        {
            if (Time.unscaledTime < nextRead) return participant;
            nextRead = Time.unscaledTime + 1f;
            try { participant = File.Exists(CodeFile) ? File.ReadAllText(CodeFile).Trim() : ""; }
            catch (Exception) { return participant; }       // being written just now: keep the last one
            if (participant.Length > 0 && PlayerPrefs.GetString(Key, "") != participant)
            {
                LevelSession.ForgetAll();
                PlayerPrefs.SetString(Key, participant);
                PlayerPrefs.Save();
                Debug.Log("UserTest: participant " + participant + ", level progress cleared.");
            }
            return participant;
        }
    }

    public static string MissionLabel(string p)
    {
        return p.Length == 0 ? "pre-test / post-test" : p + " " + (Trained(p) ? "post-test" : "pre-test");
    }

    static bool Trained(string p)
    {
        foreach (AttemptRecord a in FlightScorer.LoadHistory().attempts)
            if (a.participant == p && a.level >= 1 && a.level <= LevelSession.LevelCount) return true;
        return false;
    }

    // Called for every run that counts (passed or failed), before it is added to the history.
    public static void Append(ScoreResult r, string p)
    {
        if (p.Length == 0) return;
        CultureInfo ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        if (!File.Exists(FlightsFile))
        {
            sb.Append("participant,mission,status,reason,seconds");
            foreach (ScoreMetric m in Enum.GetValues(typeof(ScoreMetric))) sb.Append(',').Append(m);
            sb.Append(",score,game_reason,when,file\n");
        }
        bool passed = r.state == RunState.Passed;
        sb.Append(p).Append(',')
          .Append(r.level == LevelSession.MissionLevel ? (Trained(p) ? "Post-test" : "Pre-test") : "Level " + r.level).Append(',')
          .Append(passed ? "Lulus" : "Gagal").Append(',').Append(passed ? "" : SheetReason(r.reason)).Append(',')
          .Append(r.seconds.ToString("F1", ci));
        foreach (ScoreMetric m in Enum.GetValues(typeof(ScoreMetric)))
        {
            sb.Append(',');
            foreach (ScoreLine l in r.lines)
                if (l.metric == m && l.valid) { sb.Append(l.value.ToString("0.###", ci)); break; }     // not measured: empty
        }
        sb.Append(',').Append(r.score.ToString("F2", ci)).Append(',').Append(r.reason.Replace(',', ';').Replace('\n', ' ').Replace('"', '\''))
          .Append(',').Append(r.when).Append(',').Append(Path.GetFileName(r.csvPath)).Append('\n');
        File.AppendAllText(FlightsFile, sb.ToString());
    }

    // The sheet's list of fail reasons, from the runner's messages (ScenarioRunner).
    static string SheetReason(string s)
    {
        if (s.StartsWith("Crash")) return "Crash";
        if (s.StartsWith("Bank angle")) return "Sudut bank melewati batas";
        if (s.StartsWith("Distance from the pad") || s.StartsWith("Height ")) return "Keluar dari geofence";
        if (s.StartsWith("Too low in fixed-wing")) return "Terlalu rendah saat FBWA";
        if (s.StartsWith("Time limit") || s.StartsWith("Step not completed in time")) return "Batas waktu terlampaui";
        if (s.StartsWith("Mode ")) return "Mode terbang tidak diizinkan";
        if (s.StartsWith("Landed") || s.StartsWith("Touchdown too hard")) return "Pendaratan tidak memenuhi syarat";
        return "Lainnya";
    }
}
