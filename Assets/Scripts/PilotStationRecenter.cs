using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

public class PilotStationRecenter : MonoBehaviour
{
    public XROrigin origin;
    public bool forceEyeHeight = false;   // true for seated use, see 6.3.3
    public float eyeHeight = 1.65f;       // metres, used only when forced
    public InputAction recenterAction =
        new InputAction(binding: "<XRController>{RightHand}/{Primary2DAxisClick}");

    void OnEnable()
    {
        recenterAction.performed += OnRecenter;
        recenterAction.Enable();
    }

    void OnDisable()
    {
        recenterAction.performed -= OnRecenter;
        recenterAction.Disable();
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);   // let tracking settle
        Recenter();
    }

    void OnRecenter(InputAction.CallbackContext ctx) { Recenter(); }

    public void Recenter()
    {
        float h = forceEyeHeight ? eyeHeight : origin.CameraInOriginSpaceHeight;
        Vector3 target = transform.position + Vector3.up * h;
        origin.MatchOriginUpCameraForward(Vector3.up, transform.forward);
        origin.MoveCameraToWorldLocation(target);
    }
}
