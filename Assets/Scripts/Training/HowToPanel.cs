using TMPro;
using UnityEngine;

public class HowToPanel : MonoBehaviour
{
    public ScenarioRunner runner;
    public FlightView view;
    public Transform head;            // Main Camera under the XR Origin
    public Transform anchor;          // PilotStation (Phase 6); forward points at the pad
    public Transform aircraft;        // rendered aircraft (Phase 4 follower object)
    public GameObject panel;          // the full panel, a child of this canvas
    public Transform banner;          // a separate small world-space canvas
    public TMP_Text titleText, bodyText, bannerText;
    public float distance = 1.4f, sideDeg = 32f, downDeg = 10f;
    public float bannerDistance = 1.6f, bannerDownDeg = 28f;
    public float autoCloseSeconds = 10f;   // flying time before an automatic close
    public float clearDeg = 25f;           // keep this angle between panel and aircraft, seen from the head

    public bool IsOpen { get; private set; }
    bool manual;
    float flyingOpenTime, nextBanner, msgUntil;
    int side = -1;                          // -1 left of the pad direction, +1 right
    HowToReason lastReason;
    string lastMsg = "";

    void OnEnable()
    {
        if (runner != null) runner.HowTo += OnHowTo;
        if (view != null) view.StatusText += OnStatus;
        if (panel != null) panel.SetActive(IsOpen);
    }

    void OnDisable()
    {
        if (runner != null) runner.HowTo -= OnHowTo;
        if (view != null) view.StatusText -= OnStatus;
    }

    void OnHowTo(HowToReason reason, string title, string body)
    {
        titleText.text = title;
        bodyText.text = body;
        lastReason = reason;
        manual = false;
        Open();
    }

    void OnStatus(string s) { lastMsg = s; msgUntil = Time.unscaledTime + 8f; }

    public void Toggle()
    {
        if (IsOpen) Close();
        else { Open(); manual = true; }
    }

    void Open() { IsOpen = true; flyingOpenTime = 0f; panel.SetActive(true); }
    void Close() { IsOpen = false; manual = false; panel.SetActive(false); }

    void LateUpdate()
    {
        FlightSample f = view.Current;
        bool flying = f.armed && !f.onGround;
        if (IsOpen && !manual && lastReason != HowToReason.Result && runner.State == RunState.Running && flying)
        {
            flyingOpenTime += Time.unscaledDeltaTime;
            if (flyingOpenTime > autoCloseSeconds) Close();
        }
        if (bannerText != null && Time.unscaledTime >= nextBanner)
        {
            nextBanner = Time.unscaledTime + 0.2f;     // 5 Hz text update, not every frame
            string b;
            ScenarioObjective o = runner.CurrentObjective;
            if (runner.State == RunState.Running && o != null)
                b = string.Format("Step {0}/{1}: {2}\n{3}  {4}  height {5:F1} m  speed {6:F0} m/s",
                    runner.ObjectiveIndex + 1, runner.Active.objectives.Length, o.title,
                    f.armed ? "ARMED" : "DISARMED", FlightView.ModeName(f.mode), f.up, f.airspeed);
            else if (runner.State == RunState.Resetting) b = "Preparing the aircraft...";
            else b = "Choose a lesson in the menu.";
            if (Time.unscaledTime < msgUntil) b += "\n" + lastMsg;
            bannerText.text = b;
        }
        Place();
    }

    Vector3 Dir(float yawOffset, float down)
    {
        float baseYaw = anchor != null ? anchor.eulerAngles.y : head.eulerAngles.y;
        return Quaternion.Euler(down, baseYaw + yawOffset, 0f) * Vector3.forward;
    }

    void Place()
    {
        if (head == null) return;
        if (aircraft != null && IsOpen)
        {
            Vector3 toAc = aircraft.position - head.position;
            if (toAc.sqrMagnitude > 1f &&
                Vector3.Angle(Dir(side * sideDeg, downDeg), toAc) < clearDeg &&
                Vector3.Angle(Dir(-side * sideDeg, downDeg), toAc) >= clearDeg)
                side = -side;
        }
        float k = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
        Vector3 target = head.position + Dir(side * sideDeg, downDeg) * distance;
        transform.position = Vector3.Lerp(transform.position, target, k);
        transform.rotation = Quaternion.LookRotation(transform.position - head.position, Vector3.up);
        if (banner != null)
        {
            Vector3 bt = head.position + Dir(0f, bannerDownDeg) * bannerDistance;
            banner.position = Vector3.Lerp(banner.position, bt, k);
            banner.rotation = Quaternion.LookRotation(banner.position - head.position, Vector3.up);
        }
    }
}
