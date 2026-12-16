using System;
using Abyss.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class SkillDescriptionScrollSetup
{
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play Mode first.");
        var root=PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
        try
        {
            var window=root.GetComponentInChildren<SkillTreeWindow>(true);
            var data=new SerializedObject(window);
            var text=(Text)data.FindProperty("selectedInfo").objectReferenceValue;
            var scroll=text.GetComponentInParent<ScrollRect>(true);
            if(scroll==null)
            {
                var old=text.rectTransform;
                var host=new GameObject("Selected Info Scroll",typeof(RectTransform),typeof(ScrollRect));
                var rect=(RectTransform)host.transform;rect.SetParent(old.parent,false);rect.SetSiblingIndex(old.GetSiblingIndex());
                rect.anchorMin=old.anchorMin;rect.anchorMax=old.anchorMax;rect.pivot=old.pivot;rect.sizeDelta=old.sizeDelta;
                rect.anchoredPosition3D=old.anchoredPosition3D;rect.localScale=old.localScale;rect.localRotation=old.localRotation;
                var viewport=Rect("Viewport",rect);viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;viewport.offsetMin=Vector2.zero;viewport.offsetMax=new Vector2(-12,0);
                var maskImage=viewport.gameObject.AddComponent<Image>();maskImage.color=Color.white;maskImage.raycastTarget=true;
                viewport.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                var content=Rect("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(0,1);content.sizeDelta=Vector2.zero;
                var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;layout.padding=new RectOffset(0,2,2,2);
                var fit=content.gameObject.AddComponent<ContentSizeFitter>();fit.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
                text.transform.SetParent(content,false);text.transform.localScale=Vector3.one;
                text.resizeTextForBestFit=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;text.alignment=TextAnchor.UpperLeft;text.raycastTarget=true;
                scroll=host.GetComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.inertia=false;scroll.scrollSensitivity=18;
                var barRect=Rect("Scrollbar",rect);barRect.anchorMin=new Vector2(1,0);barRect.anchorMax=Vector2.one;barRect.pivot=new Vector2(1,.5f);barRect.sizeDelta=new Vector2(7,0);
                barRect.gameObject.AddComponent<Image>().color=new Color(.13f,.11f,.21f,.6f);
                var handle=Rect("Handle",barRect);handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;handle.sizeDelta=Vector2.zero;
                var image=handle.gameObject.AddComponent<Image>();image.color=new Color(.56f,.48f,.73f,.9f);
                var bar=barRect.gameObject.AddComponent<Scrollbar>();bar.handleRect=handle;bar.targetGraphic=image;bar.direction=Scrollbar.Direction.BottomToTop;
                scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            }
            // Fit vertically inside the header at every screen aspect ratio.
            var region=(RectTransform)scroll.transform;
            var lower=region.offsetMin;var upper=region.offsetMax;
            region.anchorMin=new Vector2(region.anchorMin.x,0);
            region.anchorMax=new Vector2(region.anchorMax.x,1);
            region.offsetMin=new Vector2(lower.x,10);
            region.offsetMax=upper;
            text.fontSize=13; text.resizeTextForBestFit=false;
            scroll.viewport.GetComponent<Image>().color=Color.white;
            scroll.viewport.GetComponent<Mask>().showMaskGraphic=false;
            data.FindProperty("selectedInfoScroll").objectReferenceValue=scroll;data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/Prefabs/AbyssHUD.prefab");
            Debug.Log("SKILL_DESCRIPTION_SCROLL_APPLIED");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    private static RectTransform Rect(string name,Transform parent)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchoredPosition=Vector2.zero;return rect;
    }
}


