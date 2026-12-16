using System.Collections.Generic;
using UnityEngine;

// Fits the original one-piece spiral using its painted pixels, rather than transparent frame padding.
public sealed class QuickSlashSweepVfx : MonoBehaviour
{
    [SerializeField] private Rect visibleBounds = new Rect(-.4375f,-.5f,.90625f,.78125f);

    // Preserve the original curve's proportions; cover the three adjacent target centers with a small margin.
    public bool FitNatural(Grid grid, Vector3 direction, IReadOnlyList<Vector3Int> cells, out Vector3 point)
    {
        point=transform.position;
        if(grid==null||cells==null||cells.Count==0||visibleBounds.height<=0)return false;
        direction.z=0;if(direction.sqrMagnitude<.00001f)return false;direction.Normalize();
        Vector3 side=new Vector3(-direction.y,direction.x,0);
        point=Vector3.zero;foreach(var cell in cells)point+=grid.GetCellCenterWorld(cell);point/=cells.Count;
        float tile=grid.transform.TransformVector(Vector3.right*grid.cellSize.x).magnitude;
        float scale=2.2f*tile/visibleBounds.height;
        point-=direction*(visibleBounds.center.x*scale)+side*(visibleBounds.center.y*scale);
        transform.localScale=Vector3.one*scale;transform.position=point;
        return true;
    }

    public bool Fit(Grid grid, Vector3 worldDirection, IReadOnlyList<Vector3Int> cells, out Vector3 point)
    {
        point=transform.position;
        if(grid==null||cells==null||cells.Count==0||visibleBounds.width<=0||visibleBounds.height<=0)return false;
        Vector3 forward=worldDirection;forward.z=0;
        if(forward.sqrMagnitude<.00001f)return false;forward.Normalize();
        Vector3 side=new Vector3(-forward.y,forward.x,0);
        Vector3 halfX=grid.transform.TransformVector(Vector3.right*grid.cellSize.x*.5f);
        Vector3 halfY=grid.transform.TransformVector(Vector3.up*grid.cellSize.y*.5f);
        float depth=float.PositiveInfinity,far=float.NegativeInfinity,left=float.PositiveInfinity,right=float.NegativeInfinity;
        foreach(var cell in cells)
        {
            Vector3 center=grid.GetCellCenterWorld(cell);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
            {
                Vector3 corner=center+halfX*x+halfY*y;
                float f=Vector3.Dot(corner,forward),s=Vector3.Dot(corner,side);
                depth=Mathf.Min(depth,f);far=Mathf.Max(far,f);left=Mathf.Min(left,s);right=Mathf.Max(right,s);
            }
        }
        Vector3 scale=new Vector3((far-depth)/visibleBounds.width,(right-left)/visibleBounds.height,1);
        Vector2 artCenter=visibleBounds.center;
        point=forward*((depth+far)*.5f-artCenter.x*scale.x)+side*((left+right)*.5f-artCenter.y*scale.y);
        point.z=grid.GetCellCenterWorld(cells[0]).z;
        transform.localScale=scale;transform.position=point;
        return true;
    }
}
