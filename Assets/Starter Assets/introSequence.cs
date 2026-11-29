using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class IntroSequence : MonoBehaviour
{
    [Header("Camera")]
    public Transform dryerCam;     // Cam_Dryer (the Cinemachine Camera)
    public Transform startPoint;   // inside the dryer
    public Transform outPoint;     // just outside the dryer door
    public Transform endPoint;     // matches the follow camera position

    [Header("Timing (seconds)")]
    public float holdTime = 1f;          // pause inside the dryer
    public float exitDuration = 4f;    // dryer to outside the door
    public float pullBackDuration = 6f; // outside to back and up behind the bear
    public float blendTime = 1f;         // should match the Cinemachine Brain blend

    [Header("Player")]
    public MonoBehaviour[] disableDuringIntro; // BearController (and PlayerInput if present)
    public Renderer[] hideUntilExit;           // the Skinned Mesh Renderer on bear.009

    public UnityEvent onIntroFinished;         // hook the game timer / UI here

    IEnumerator Start()
    {
        // Lock the player and hide the bear.
        foreach (var s in disableDuringIntro) s.enabled = false;
        foreach (var r in hideUntilExit) r.enabled = false;

        // Start inside the dryer.
        dryerCam.SetPositionAndRotation(startPoint.position, startPoint.rotation);
        dryerCam.gameObject.SetActive(true);
        yield return new WaitForSeconds(holdTime);

        // Move out of the dryer, then reveal the bear.
        yield return MoveCam(startPoint, outPoint, exitDuration);
        foreach (var r in hideUntilExit) r.enabled = true;

        // Pull back and up to the follow camera's position.
        yield return MoveCam(outPoint, endPoint, pullBackDuration);

        // Hand over to the normal follow camera.
        dryerCam.gameObject.SetActive(false);
        yield return new WaitForSeconds(blendTime);

        // Give control back and start the game.
        foreach (var s in disableDuringIntro) s.enabled = true;
        onIntroFinished.Invoke();
    }

    IEnumerator MoveCam(Transform from, Transform to, float duration)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            dryerCam.SetPositionAndRotation(
                Vector3.Lerp(from.position, to.position, e),
                Quaternion.Slerp(from.rotation, to.rotation, e));
            yield return null;
        }
    }
}