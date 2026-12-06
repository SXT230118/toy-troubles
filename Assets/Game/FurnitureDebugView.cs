using UnityEngine;

// draws every furniture place in the Scene view
// made by Tools > Furniture > Show Places In Scene View, never saved into the scene
// white box is the original place, colored boxes are the other places for that piece, red boxes are keep clear zones
public class FurnitureDebugView : MonoBehaviour
{
    // piece to show, -1 shows all
    public int onlyPiece = -1;

    // draw in the Scene view
    private void OnDrawGizmos()
    {
        FurnitureLayout layout = Resources.Load<FurnitureLayout>("FurnitureLayout");
        if (layout == null || layout.pieces == null)
        {
            return;
        }

        // keep clear zones
        Gizmos.color = new Color(1f, 0.15f, 0.15f, 1f);
        if (layout.reserved != null)
        {
            for (int r = 0; r < layout.reserved.Length; r++)
            {
                Vector4 box = layout.reserved[r];
                Vector3 middle = new Vector3((box.x + box.z) * 0.5f, 0.05f, (box.y + box.w) * 0.5f);
                Vector3 size = new Vector3(box.z - box.x, 0.1f, box.w - box.y);
                Gizmos.DrawWireCube(middle, size);
            }
        }

        for (int i = 0; i < layout.pieces.Length; i++)
        {
            if (onlyPiece >= 0 && onlyPiece != i)
            {
                continue;
            }

            FurnitureLayout.Piece piece = layout.pieces[i];

            // places for this piece
            Gizmos.color = Color.HSVToRGB((float)i / layout.pieces.Length, 0.8f, 1f);
            if (piece.poses != null)
            {
                for (int p = 0; p < piece.poses.Length; p++)
                {
                    Vector3 pose = piece.poses[p];
                    bool quarter = Mathf.RoundToInt(pose.z / 90f) % 2 != 0;
                    Vector2 half = quarter ? new Vector2(piece.half.y, piece.half.x) : piece.half;
                    Gizmos.DrawWireCube(new Vector3(pose.x, 0.05f, pose.y), new Vector3(half.x * 2f, 0.1f, half.y * 2f));
                }
            }

            // original place
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(new Vector3(piece.center.x, 0.1f, piece.center.y), new Vector3(piece.half.x * 2f, 0.2f, piece.half.y * 2f));
        }
    }
}
