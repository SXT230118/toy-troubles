using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using ToyTroubles.Player;

// keeps count of toys the bear carries and has banked
// put on GameRules, finds the bear and timer by itself
// carried toys slow the bear, picking one up adds time, banked toys sit on the bed
public class CollectibleManager : MonoBehaviour
{
    [Header("Rules")]

    // off = the bear can carry any number of toys
    public bool limitCarrying = false;

    // most toys the bear can hold at once, only used when limitCarrying is on
    public int carryLimit = 3;

    // slowest the bear can get from carrying, 0.75 means 75 percent of normal speed
    [Range(0.1f, 1f)]
    public float minSpeedFactor = 0.75f;

    // seconds added to the countdown for each toy picked up
    public float secondsPerToy = 10f;

    // speed lost per carried toy, 0.03 means 3 percent
    [Range(0f, 0.3f)]
    public float slowPerToy = 0.03f;

    // toys held right now
    public int Carried { get; private set; }

    // toys banked at the bed
    public int Banked { get; private set; }

    // all toys placed in the scene
    public int Total { get; private set; }

    // toys not yet carried or banked
    public int Missing
    {
        get
        {
            return Mathf.Max(0, Total - Carried - Banked);
        }
    }

    // time the bear was turned away at the bedroom, makes the hint flash
    public static float BlockedAt = -10f;

    // toys held right now, kept so the bed can show them
    private readonly List<Collectible> _carriedToys = new List<Collectible>();

    // bear movement script, speeds get scaled while carrying
    private BearController _bear;

    // countdown that gets bonus time
    private CountdownTimer _countdown;

    // original speeds, restored as toys are dropped
    private float _baseMoveSpeed;
    private float _baseSprintSpeed;

    // one shared copy so toys and the bed can find it
    public static CollectibleManager Instance { get; private set; }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        // count every toy that exists at start
        Collectible[] toys = FindObjectsByType<Collectible>();
        Total = toys.Length;

        // remember bear speeds before any slowdown
        _bear = FindAnyObjectByType<BearController>();
        if (_bear != null)
        {
            _baseMoveSpeed = _bear.MoveSpeed;
            _baseSprintSpeed = _bear.SprintSpeed;
        }

        _countdown = FindAnyObjectByType<CountdownTimer>();
    }

    // called by a toy when the bear touches it, true means picked up
    public bool TryPickUp(Collectible toy)
    {
        // hands are full
        if (limitCarrying && Carried >= carryLimit)
        {
            return false;
        }

        Carried++;
        _carriedToys.Add(toy);
        ApplyWeight();

        // chime goes a little higher with each toy in the armful
        ToyTroubles.Audio.Sfx.Play(ToyTroubles.Audio.Sfx.Pickup, 1f, 1f + 0.06f * Mathf.Min(Carried - 1, 6));

        // bonus time as soon as it is picked up
        if (_countdown != null)
        {
            _countdown.AddTime(secondsPerToy);
        }

        return true;
    }

    // called by the bed, banks everything carried and sets the toys down on it
    public void Deposit(DepositZone bed)
    {
        // nothing to drop
        if (Carried <= 0)
        {
            return;
        }

        ToyTroubles.Audio.Sfx.Play(ToyTroubles.Audio.Sfx.Bank);

        // shelf spots are picked by toy size, the biggest toys go first so they get the open top shelf
        int slotCount = bed.slots == null ? 0 : bed.slots.Length;
        if (_slotUsed == null || _slotUsed.Length != slotCount)
        {
            _slotUsed = new bool[slotCount];
        }

        List<Collectible> bySize = new List<Collectible>(_carriedToys);
        bySize.Sort((a, b) => b.GetSize().y.CompareTo(a.GetSize().y));

        int overflow = 0;
        for (int i = 0; i < bySize.Count; i++)
        {
            Collectible toy = bySize[i];

            // one spot when it fits, several side by side on a shelf when it is too wide
            List<int> group = new List<int>();
            int slot = PickSlot(bed, toy, false);
            if (slot >= 0)
            {
                group.Add(slot);
            }
            else
            {
                PickWideGroup(bed, toy, group);
            }

            // last resort on the shelf, the roomiest spot and the toy is shrunk to fit
            if (group.Count == 0)
            {
                int roomiest = PickSlot(bed, toy, true);
                if (roomiest >= 0)
                {
                    group.Add(roomiest);
                }
            }

            Vector3 spot;
            Quaternion facing;
            if (group.Count > 0)
            {
                // toy sits in the middle of the spots it takes
                spot = Vector3.zero;
                for (int g = 0; g < group.Count; g++)
                {
                    _slotUsed[group[g]] = true;
                    spot += bed.slots[group[g]].position;
                }

                spot /= group.Count;
                facing = bed.slots[group[0]].rotation;
            }
            else
            {
                // no shelf spot left, falls back to the rows on the bed
                bed.GetSlot(slotCount + Banked + overflow, out spot, out facing);
                overflow++;
            }

            toy.PlaceOnBed(spot, facing);
        }

        Banked += Carried;
        Carried = 0;
        _carriedToys.Clear();
        ApplyWeight();
    }

    // which shelf spots are taken
    private bool[] _slotUsed;

    // room above a shelf spot before the next shelf, the board between them takes some space
    private const float BoardThickness = 0.07f;

    // tallest a toy may be on the top shelf, which has nothing above it
    private const float TopShelfHeight = 1f;

    // free spot where the toy fits, tightest fit first so small toys leave the top for big ones
    // when nothing fits the roomiest free spot is used and the toy is shrunk to fit
    // shrink false only looks for a spot the toy fits as it is
    private int PickSlot(DepositZone bed, Collectible toy, bool shrink)
    {
        Vector3 size = toy.GetSize();
        float width = Mathf.Max(size.x, size.z);

        int best = -1;
        float bestRoom = float.MaxValue;
        int roomiest = -1;
        float roomiestRoom = -1f;

        for (int s = 0; s < bed.slots.Length; s++)
        {
            if (_slotUsed[s] || bed.slots[s] == null)
            {
                continue;
            }

            float room = SlotHeadroom(bed, s);
            if (room > roomiestRoom)
            {
                roomiestRoom = room;
                roomiest = s;
            }

            if (size.y <= room && width <= SlotWidth(bed, s) && room < bestRoom)
            {
                bestRoom = room;
                best = s;
            }
        }

        if (best >= 0)
        {
            return best;
        }

        if (shrink && roomiest >= 0)
        {
            toy.ShrinkToFit(roomiestRoom, SlotWidth(bed, roomiest));
            return roomiest;
        }

        return -1;
    }

    // a toy too wide for one spot takes spots side by side on one shelf
    // looks at every run of free neighbors on a shelf, takes the shortest run that is wide enough
    // group stays empty when no shelf has room for it
    private void PickWideGroup(DepositZone bed, Collectible toy, List<int> group)
    {
        Vector3 size = toy.GetSize();
        float width = Mathf.Max(size.x, size.z);

        List<int> bestRun = null;
        float bestRoom = float.MaxValue;
        List<int> shelvesDone = new List<int>();

        for (int i = 0; i < bed.slots.Length; i++)
        {
            if (bed.slots[i] == null || shelvesDone.Contains(i))
            {
                continue;
            }

            // spots of this shelf in a row
            List<int> shelf = ShelfSlots(bed, i);
            shelvesDone.AddRange(shelf);

            // too tall for this shelf, more spots do not help
            float room = SlotHeadroom(bed, i);
            if (size.y > room || shelf.Count < 2)
            {
                continue;
            }

            // distance between neighbors, one spot is a bit narrower than that
            float pitch = float.MaxValue;
            for (int s = 1; s < shelf.Count; s++)
            {
                pitch = Mathf.Min(pitch, Vector3.Distance(bed.slots[shelf[s - 1]].position, bed.slots[shelf[s]].position));
            }

            for (int start = 0; start < shelf.Count - 1; start++)
            {
                for (int count = 2; start + count <= shelf.Count; count++)
                {
                    // every spot in the run must be free
                    bool allFree = true;
                    for (int k = 0; k < count; k++)
                    {
                        if (_slotUsed[shelf[start + k]])
                        {
                            allFree = false;
                            break;
                        }
                    }

                    if (!allFree)
                    {
                        break;
                    }

                    float span = Vector3.Distance(bed.slots[shelf[start]].position, bed.slots[shelf[start + count - 1]].position) + pitch - 0.02f;
                    if (width > span)
                    {
                        continue;
                    }

                    // fewer spots first, then the tighter shelf
                    bool better = bestRun == null || count < bestRun.Count || (count == bestRun.Count && room < bestRoom);
                    if (better)
                    {
                        bestRun = shelf.GetRange(start, count);
                        bestRoom = room;
                    }

                    break;
                }
            }
        }

        if (bestRun != null)
        {
            group.AddRange(bestRun);
        }
    }

    // every spot on the same shelf as one spot, ordered along the shelf
    private List<int> ShelfSlots(DepositZone bed, int index)
    {
        float y = bed.slots[index].position.y;
        List<int> shelf = new List<int>();
        for (int s = 0; s < bed.slots.Length; s++)
        {
            if (bed.slots[s] != null && Mathf.Abs(bed.slots[s].position.y - y) <= 0.05f)
            {
                shelf.Add(s);
            }
        }

        if (shelf.Count < 2)
        {
            return shelf;
        }

        // shelf direction runs between the two spots farthest apart
        Vector3 axis = Vector3.right;
        float farthest = -1f;
        for (int a = 0; a < shelf.Count; a++)
        {
            for (int b = a + 1; b < shelf.Count; b++)
            {
                Vector3 offset = bed.slots[shelf[b]].position - bed.slots[shelf[a]].position;
                offset.y = 0f;
                if (offset.magnitude > farthest)
                {
                    farthest = offset.magnitude;
                    axis = offset.normalized;
                }
            }
        }

        shelf.Sort((p, q) => Vector3.Dot(bed.slots[p].position, axis).CompareTo(Vector3.Dot(bed.slots[q].position, axis)));
        return shelf;
    }

    // height free above the spot, the closest spot above it on another shelf sets the limit
    private float SlotHeadroom(DepositZone bed, int index)
    {
        float y = bed.slots[index].position.y;
        float nextY = float.MaxValue;
        for (int s = 0; s < bed.slots.Length; s++)
        {
            if (bed.slots[s] == null)
            {
                continue;
            }

            float other = bed.slots[s].position.y;
            if (other > y + 0.05f && other < nextY)
            {
                nextY = other;
            }
        }

        if (nextY == float.MaxValue)
        {
            return TopShelfHeight;
        }

        return nextY - y - BoardThickness;
    }

    // width free around the spot, set by the nearest spot on the same shelf
    private float SlotWidth(DepositZone bed, int index)
    {
        Vector3 here = bed.slots[index].position;
        float nearest = float.MaxValue;
        for (int s = 0; s < bed.slots.Length; s++)
        {
            if (s == index || bed.slots[s] == null)
            {
                continue;
            }

            Vector3 there = bed.slots[s].position;
            if (Mathf.Abs(there.y - here.y) > 0.05f)
            {
                continue;
            }

            nearest = Mathf.Min(nearest, Vector3.Distance(there, here));
        }

        // a lone spot on its shelf has no neighbor to bump into
        if (nearest == float.MaxValue)
        {
            return 0.6f;
        }

        return nearest - 0.02f;
    }

    // reaching the bed with toys still in hand banks them too, so they count on the win screen
    public void BankCarried()
    {
        if (Carried <= 0)
        {
            return;
        }

        DepositZone shelf = FindAnyObjectByType<DepositZone>();
        if (shelf != null)
        {
            Deposit(shelf);
            return;
        }

        Banked += Carried;
        Carried = 0;
        _carriedToys.Clear();
        ApplyWeight();
    }

    // short text for the end screen
    public string Summary()
    {
        return "Toys banked: " + Banked + "/" + Total;
    }

    // scale bear speeds by how many toys are held
    private void ApplyWeight()
    {
        if (_bear == null)
        {
            return;
        }

        // with no carry limit a big armful could stop the bear dead, so it bottoms out
        float factor = Mathf.Max(minSpeedFactor, 1f - slowPerToy * Carried);
        _bear.MoveSpeed = _baseMoveSpeed * factor;
        _bear.SprintSpeed = _baseSprintSpeed * factor;
    }

    // simple HUD under the floor bar, replace with real UI later
    void OnGUI()
    {

        // hide on the end screen
        if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing)
        {
            return;
        }

        // nothing to show without toys in the scene
        if (Total <= 0)
        {
            return;
        }

        // one small square per carry slot, or per held toy when there's no limit
        float size = 20f;
        float gap = 4f;
        int slots = limitCarrying ? carryLimit : Carried;

        // top row sits just under the floor bar, left edges line up
        float startX = 20f;
        float startY = 52f;
        float barLeft;
        float barBottom;
        if (GetFloorBarEdges(out barLeft, out barBottom))
        {
            startX = barLeft;
            startY = barBottom + 6f;
        }

        for (int i = 0; i < slots; i++)
        {
            Rect slot = new Rect(startX + i * (size + gap), startY, size, size);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(slot, Texture2D.whiteTexture);

            // filled slot means a held toy
            if (i < Carried)
            {
                GUI.color = new Color(1f, 0.8f, 0.2f);
                GUI.DrawTexture(new Rect(slot.x + 3f, slot.y + 3f, size - 6f, size - 6f), Texture2D.whiteTexture);
            }
        }

        // label with carried and banked counts, in the handwritten font the other UI uses
        if (_hudFont == null)
        {
            _hudFont = Resources.Load<Font>("handwrittenFont");
        }

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.font = _hudFont;
        labelStyle.fontSize = 22;
        labelStyle.alignment = TextAnchor.MiddleLeft;

        float labelX = startX + slots * (size + gap) + 6f;
        string carrying = limitCarrying ? Carried + "/" + carryLimit : Carried.ToString();
        string text = "Carrying " + carrying + "   Banked " + Banked + "/" + Total;
        Rect labelRect = new Rect(labelX, startY - 4f, 400f, 30f);

        // dark copy one pixel off gives the text an outline so it reads on any floor
        labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(labelRect.x + 1.5f, labelRect.y + 1.5f, labelRect.width, labelRect.height), text, labelStyle);
        labelStyle.normal.textColor = Color.white;
        GUI.Label(labelRect, text, labelStyle);

        // small hint under the counter on how to finish
        string hint;
        if (NightmareMode.Enabled && Missing > 0)
        {
            hint = "Find " + Missing + " more toy" + (Missing == 1 ? "" : "s") + ", then get to the pillows on the bed";
        }
        else if (NightmareMode.Enabled)
        {
            hint = "Every toy found, get to the pillows on the bed";
        }
        else
        {
            hint = "Get to the pillows on the bed";
        }

        // flashes red for a moment after the bear was turned away
        float sinceBlocked = Time.time - BlockedAt;
        bool flashing = sinceBlocked < 1.5f;
        Color hintColor = new Color(1f, 1f, 1f, 0.8f);
        if (flashing)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
            hintColor = Color.Lerp(new Color(1f, 0.35f, 0.3f), Color.white, pulse * 0.4f);
        }

        GUIStyle hintStyle = new GUIStyle(labelStyle);
        hintStyle.fontSize = 18;
        Rect hintRect = new Rect(startX, startY + size + 4f, 500f, 26f);
        GUI.color = Color.white;
        hintStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(hintRect.x + 1.5f, hintRect.y + 1.5f, hintRect.width, hintRect.height), hint, hintStyle);
        hintStyle.normal.textColor = hintColor;
        GUI.Label(hintRect, hint, hintStyle);
    }

    // floor bar rect, found on first use
    private RectTransform _floorBar;

    // reusable corner array so no garbage each frame
    private readonly Vector3[] _barCorners = new Vector3[4];

    // left edge and bottom edge of the floor bar in OnGUI pixels, y counts down from the top
    // false when the scene has no floor bar, caller keeps its default spot
    private bool GetFloorBarEdges(out float left, out float bottom)
    {
        left = 0f;
        bottom = 0f;

        // look for the bar once, its background is the parent of the fill image
        if (_floorBar == null)
        {
            FloorTimerUI barUi = FindAnyObjectByType<FloorTimerUI>();
            if (barUi == null || barUi.fillImage == null)
            {
                return false;
            }

            RectTransform fill = barUi.fillImage.rectTransform;
            _floorBar = fill.parent as RectTransform;
            if (_floorBar == null)
            {
                _floorBar = fill;
            }
        }

        // corner 0 is bottom left, in world space
        _floorBar.GetWorldCorners(_barCorners);

        // overlay canvas has no camera, other modes use the canvas camera
        Canvas canvas = _floorBar.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            cam = canvas.rootCanvas.worldCamera;
        }

        // world corner to screen pixels, y counts up from the bottom
        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(cam, _barCorners[0]);

        // flip y so it counts down from the top like OnGUI
        left = bottomLeft.x;
        bottom = Screen.height - bottomLeft.y;
        return true;
    }

    // handwritten font loaded from a Resources folder, found on first use
    private Font _hudFont;
}
