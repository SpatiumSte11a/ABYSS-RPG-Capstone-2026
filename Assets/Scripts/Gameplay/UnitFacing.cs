using UnityEngine;

public class UnitFacing : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;

    public bool IsFacingRight { get; private set; } = true;

    public void FaceDirection(Vector3Int direction)
    {
        if (direction.x > 0)
        {
            IsFacingRight = true;
            visual.flipX = false;
        }
        else if (direction.x < 0)
        {
            IsFacingRight = false;
            visual.flipX = true;
        }
    }
}