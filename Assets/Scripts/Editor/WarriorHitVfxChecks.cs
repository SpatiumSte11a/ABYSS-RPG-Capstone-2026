using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class WarriorHitVfxChecks
{
    public static void Run()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        int count=0;void Check(bool ok,string why){count++;if(!ok)throw new Exception("Warrior hit VFX: "+why);}
        var quick=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/QuickSlash.asset");
        var execution=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/Earthsplitter.asset");
        Check(quick.power==90&&quick.manaCost==2&&quick.cooldownTurns==0&&quick.weaponSkill.hits==1&&quick.weaponSkill.shape==WeaponSkillShape.FrontArc,"quick damage, costs and single-hit three-cell shape unchanged");
        Check(Mathf.Approximately(quick.weaponSkill.impactDelay,.18f),"quick impact timing unchanged");
        Check(execution.power==280&&execution.manaCost==20&&execution.cooldownTurns==7&&execution.weaponSkill.shape==WeaponSkillShape.Cross,"execution damage, costs and cross shape unchanged");
        Check(Mathf.Approximately(execution.weaponSkill.warriorSequenceImpactTime,.5f),"execution impact stays at frame eight / 16 FPS");
        var quickEffect=quick.weaponSkill.swingEffect;var executionEffect=execution.weaponSkill.warriorSequenceEffect;
        Check(quickEffect!=null&&quickEffect.name=="WarriorQuickSlashSwingPolishedFX","original warm spiral artwork restored");
        Check(new SerializedObject(quickEffect).FindProperty("alignToDirection").boolValue,"spiral sweep follows attack direction");
        Check(quickEffect.GetComponent<QuickSlashSweepVfx>()!=null,"original artwork uses proportion-preserving placement");
        foreach(var tuple in new[]{(executionEffect,128,16,16f,"WarriorExecutionBuried")})
        {
            Check(tuple.Item1!=null,"effect prefab assigned");var data=new SerializedObject(tuple.Item1);var frames=data.FindProperty("frames");Check(frames.arraySize==tuple.Item3,"frame count "+tuple.Item5);
            Check(!data.FindProperty("embedBladeInGround").boolValue,"painted ground contact does not use early geometry clipping");
            for(int i=0;i<frames.arraySize;i++)
            {
                var sprite=frames.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                Check(sprite!=null&&sprite.rect==new Rect(i*tuple.Item2,0,tuple.Item2,tuple.Item2),"sprite frame layout "+tuple.Item5+" "+i);
                Check(sprite.pixelsPerUnit==32&&sprite.texture.filterMode==FilterMode.Point&&sprite.texture.name==tuple.Item5,"native pixel import "+i);
            }
            Check(Mathf.Approximately(tuple.Item1.Duration(Vector3.zero,Vector3.zero),tuple.Item3/tuple.Item4),"effect duration "+tuple.Item5);
        }
        Check(Mathf.Approximately(quickEffect.Duration(Vector3.zero,Vector3.zero),.25f),"quick slash playback speed unchanged");
        Check(executionEffect.Duration(Vector3.zero,Vector3.zero)>.75f,"execution adds only visual embed hold after the original impact");
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Three-cell slash checks");root.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var tile=ScriptableObject.CreateInstance<Tile>();
        try
        {
            var grid=root.AddComponent<Grid>();Tilemap Map(string name){var go=new GameObject(name);go.transform.SetParent(root.transform);return go.AddComponent<Tilemap>();}
            var floor=Map("Floor");var walls=Map("Walls");for(int x=-3;x<=3;x++)for(int y=-3;y<=3;y++)floor.SetTile(new Vector3Int(x,y),tile);
            var playerGo=new GameObject("Player");playerGo.transform.SetParent(root.transform);var player=playerGo.AddComponent<PlayerController>();player.Initialize(grid,null,walls,floor);player.PlaceAtCell(Vector3Int.zero);
            foreach(var direction in new[]{Vector3Int.right,Vector3Int.up,Vector3Int.left,Vector3Int.down,new Vector3Int(1,1),new Vector3Int(-1,1),new Vector3Int(-1,-1),new Vector3Int(1,-1)})
            {
                var cells=WeaponSkillArea.AffectedCells(quick,player,direction,null);
                Check(cells.Count==3&&cells.Distinct().Count()==3&&!cells.Contains(Vector3Int.zero),"three distinct damage/VFX cells for "+direction);
                walls.SetTile(direction,tile);cells=WeaponSkillArea.AffectedCells(quick,player,direction,null);Check(!cells.Contains(direction),"wall cell excluded from visual placement");walls.ClearAllTiles();
            }
            var cross=WeaponSkillArea.AffectedCells(execution,player,Vector3Int.right,null);Check(cross.Count==4&&!cross.Contains(Vector3Int.zero),"execution retains four-cell cross excluding caster");
            Debug.Log("WARRIOR_HIT_VFX_CHECKS_PASS: "+count+" assertions.");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(tile);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
