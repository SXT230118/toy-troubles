using System.Collections;
using UnityEngine;
using ToyTroubles.Audio;

public class MenuMusicControl : MonoBehaviour
{
    // seconds to fade the menu song out when nightmare mode turns on, and back in when it turns off
    public float NightmareFadeTime = 1.5f;

    AudioSource bg;

    // the menu song on this object, and the volume set in the scene
    AudioSource menu;
    float menuVolume;

    // 0 normal, 1 nightmare, eased so the switch does not click
    float nightmare;

    IEnumerator Start()
    {
        menu = GetComponent<AudioSource>();
        if (menu != null) menuVolume = menu.volume;
        nightmare = NightmareMode.Enabled ? 1f : 0f;
        ApplyVolume();

        // Wait a frame so BackgroundMusic has had time to create itself.
        yield return null;

        if (BackgroundMusic.Instance != null)
        {
            bg = BackgroundMusic.Instance.GetComponent<AudioSource>();
            if (bg != null) bg.Pause();
        }
    }

    // nightmare mode has its own ambience, so the menu song fades out under it
    // it keeps playing silently so it picks up where it was when the switch goes back off
    void Update()
    {
        float step = NightmareFadeTime > 0f ? Time.unscaledDeltaTime / NightmareFadeTime : 1f;
        nightmare = Mathf.MoveTowards(nightmare, NightmareMode.Enabled ? 1f : 0f, step);
        ApplyVolume();
    }

    void ApplyVolume()
    {
        if (menu != null) menu.volume = menuVolume * (1f - nightmare);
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
