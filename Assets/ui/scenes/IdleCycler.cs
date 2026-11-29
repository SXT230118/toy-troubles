using System.Collections;
using UnityEngine;

public class IdleCycler : MonoBehaviour
{
    public string idleState = "Idle";     // the main looping animation
    public string[] extraStates;          // spin, shrug, wave, shake

    public float minWait = 8f;            // seconds of plain idle between extras
    public float maxWait = 15f;
    public float fadeTime = 0.25f;

    Animator anim;
    int lastIndex = -1;

    IEnumerator Start()
    {
        anim = GetComponent<Animator>();
        anim.CrossFadeInFixedTime(idleState, 0f);

        while (true)
        {
            yield return new WaitForSeconds(Random.Range(minWait, maxWait));
            if (extraStates == null || extraStates.Length == 0) continue;

            // pick a random extra, avoiding the same one twice in a row
            int i = Random.Range(0, extraStates.Length);
            if (extraStates.Length > 1 && i == lastIndex) i = (i + 1) % extraStates.Length;
            lastIndex = i;

            anim.CrossFadeInFixedTime(extraStates[i], fadeTime);

            // let the fade finish, then wait for the animation to end
            yield return new WaitForSeconds(fadeTime + 0.05f);
            while (anim.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.95f)
                yield return null;

            anim.CrossFadeInFixedTime(idleState, fadeTime);
        }
    }
}