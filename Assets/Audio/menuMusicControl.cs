using System.Collections;
using UnityEngine;
using ToyTroubles.Audio;

public class MenuMusicControl : MonoBehaviour
{
    AudioSource bg;

    IEnumerator Start()
    {
        // Wait a frame so BackgroundMusic has had time to create itself.
        yield return null;

        if (BackgroundMusic.Instance != null)
        {
            bg = BackgroundMusic.Instance.GetComponent<AudioSource>();
            if (bg != null) bg.Pause();
        }
    }

    void OnDestroy()
    {
        // The title scene is unloading, so start the gameplay music.
        if (bg != null) {
            // restart the music instead of just unpausing
            bg.Stop();
            bg.time = 0f;
            bg.Play();
        }
    }
}