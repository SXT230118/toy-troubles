using UnityEngine;

// data for the furniture randomizer, lives in Assets/Resources/FurnitureLayout.asset
// made by a script from the original hallway layout
// pose number 0 of every piece is its original place
[CreateAssetMenu(fileName = "FurnitureLayout", menuName = "Toy Troubles/Furniture Layout")]
public class FurnitureLayout : ScriptableObject
{
    // something that rides along with a piece
    [System.Serializable]
    public class Follower
    {
        // object name in the scene
        public string name;

        // place on the floor when saved, x and z
        public Vector2 position;
    }

    // one piece that can move
    [System.Serializable]
    public class Piece
    {
        // name for the log
        public string label;

        // object name in the scene
        public string rootName;

        // things that ride along with this piece, plates on a table and so on
        public Follower[] followers;

        // label of a piece this one stays close to, a chair near its table, empty means anywhere
        public string anchor;

        // how far the middle of this piece may be from the middle of its anchor, meters
        public float anchorDistance;

        // room number, used by the spread rule so one room does not get crowded in one spot
        public int room;

        // where the object sits in the original layout, picks the right copy when names repeat
        public Vector3 rootPosition;

        // footprint in the original layout on the floor (x, z), only used by the debug view
        public Vector2 center;
        public Vector2 half;

        // places this piece can go, x and y are the footprint middle on the floor (x, z), z is the turn in degrees
        public Vector3[] poses;
    }

    public Piece[] pieces;

    // boxes no piece may touch, each is xMin, zMin, xMax, zMax
    public Vector4[] reserved;

    // free space kept between two moved pieces, meters
    public float pieceGap = 0.1f;

    // layouts tried before the original one is kept
    public int maxTries = 30;

    // spread rule, a piece may have at most spreadMax other pieces of its room closer than spreadRadius meters
    // 0 turns the rule off
    public float spreadRadius = 2.5f;
    public int spreadMax = 3;
}
