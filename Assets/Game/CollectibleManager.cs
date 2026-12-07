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

    // most toys the bear can hold at once
    public int carryLimit = 3;

    // seconds added to the countdown for each toy picked up
    public float secondsPerToy = 10f;

    // speed lost per carried toy, 0.08 means 8 percent
    [Range(0f, 0.3f)]
    public float slowPerToy = 0.08f;

    // toys held right now
    public int Carried { get; private set; }

    // toys banked at the bed
    public int Banked { get; private set; }

    // all toys placed in the scene
    public int Total { get; private set; }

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
        if (Carried >= carryLimit)
        {
            return false;
        }

        Carried++;
        _carriedToys.Add(toy);
        ApplyWeight();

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

        // each toy takes the next free spot on the bed
        for (int i = 0; i < _carriedToys.Count; i++)
        {
            Vector3 spot;
            Quaternion facing;
            bed.GetSlot(Banked + i, out spot, out facing);
            _carriedToys[i].PlaceOnBed(spot, facing);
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

        float factor = 1f - slowPerToy * Carried;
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

        // one small square per carry slot
        float size = 20f;
        float gap = 4f;
        for (int i = 0; i < carryLimit; i++)
        {
            Rect slot = new Rect(20f + i * (size + gap), 52f, size, size);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(slot, Texture2D.whiteTexture);

            // filled slot means a held toy
            if (i < Carried)
            {
                GUI.color = new Color(1f, 0.8f, 0.2f);
                GUI.DrawTexture(new Rect(slot.x + 3f, slot.y + 3f, size - 6f, size - 6f), Texture2D.whiteTexture);
            }
        }

        // label with carried and banked counts
        GUI.color = Color.white;
        float labelX = 20f + carryLimit * (size + gap) + 6f;
        GUI.Label(new Rect(labelX, 52f, 300f, 24f), "Carrying " + Carried + "/" + carryLimit + "   Banked " + Banked + "/" + Total);
    }
}
