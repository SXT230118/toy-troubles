using UnityEngine;

// the toy models a run can pick from
// put on one object in the scene, drag toy prefabs into the list
public class ToyPool : MonoBehaviour
{
    // prefabs a toy can be, each one is used at most once per run
    public GameObject[] toys;

    // how many toys appear each run
    public int count = 8;
}
