using UnityEngine;

// nightmare look for the cat, dark fur and a red glow at the eyes that brightens when it hunts
// added to every cat by NightmareMode.ApplyLook, nothing to place
public class NightmareCat : MonoBehaviour
{
    // fur colors get multiplied by this, so dark the cute face cannot be read
    public Color furTint = new Color(0.12f, 0.1f, 0.16f);

    // body size multipliers, taller and thinner
    public Vector3 stretch = new Vector3(0.85f, 1.35f, 0.85f);

    // glow color at the head
    public Color eyeColor = new Color(1f, 0.1f, 0.05f);

    // glow brightness while patrolling and while chasing
    public float calmIntensity = 1.6f;
    public float chaseIntensity = 3.2f;

    // how far the glow reaches in meters
    public float eyeRange = 0.7f;

    // the cat brain, tells when it chases
    private CatEnemy _cat;

    // the glow light
    private Light _eyes;

    // current brightness, eased
    private float _shown;

    void Start()
    {
        _cat = GetComponent<CatEnemy>();

        // stretch the model, the animated part only so the agent and the pivot stay as they are
        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.transform.localScale = Vector3.Scale(animator.transform.localScale, stretch);
        }

        // darken every material on a copy, the shared materials stay as they are
        Renderer[] parts = GetComponentsInChildren<Renderer>();
        for (int r = 0; r < parts.Length; r++)
        {
            Material[] mats = parts[r].materials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m].HasProperty("_BaseColor"))
                {
                    mats[m].SetColor("_BaseColor", mats[m].GetColor("_BaseColor") * furTint);
                }

                if (mats[m].HasProperty("_Color"))
                {
                    mats[m].SetColor("_Color", mats[m].GetColor("_Color") * furTint);
                }
            }
        }

        // head bone by name, else a point near the top of the model
        Transform head = null;
        Transform[] all = GetComponentsInChildren<Transform>();
        for (int t = 0; t < all.Length; t++)
        {
            if (all[t].name.ToLower().Contains("head"))
            {
                head = all[t];
                break;
            }
        }

        GameObject glow = new GameObject("NightmareEyes");
        if (head != null)
        {
            glow.transform.SetParent(head, false);
            glow.transform.position = head.position + transform.forward * 0.05f;
        }
        else
        {
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.3f, 0.1f);
        }

        _eyes = glow.AddComponent<Light>();
        _eyes.type = LightType.Point;
        _eyes.color = eyeColor;
        _eyes.range = eyeRange;
        _eyes.intensity = calmIntensity;
        _eyes.shadows = LightShadows.None;
        _shown = calmIntensity;
    }

    // glow breathes and brightens during a chase
    void Update()
    {
        if (_eyes == null)
        {
            return;
        }

        float target = calmIntensity;
        if (_cat != null && _cat.IsChasing)
        {
            target = chaseIntensity;
        }

        _shown = Mathf.Lerp(_shown, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        _eyes.intensity = _shown * (1f + 0.2f * Mathf.Sin(Time.time * 2.5f));
    }
}
