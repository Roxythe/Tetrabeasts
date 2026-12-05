#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class RewardIconPreviewAuthoring
{
    public const string Folder = "Assets/Prefabs/Animations/RewardIcons";
    const string ScenePath = "Assets/Scenes/AnimationTestScene.unity";
    const string GalleryName = "Reward Icon VFX Gallery";

    [MenuItem("Tetrabeasts/Build Reward Icon Preview Gallery")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build outside Play mode.");
        ValidatePresentationRepairs();
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        var reward = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GameModes/MarathonRewardPanel.prefab").GetComponent<MarathonRewardUI>();
        var font = reward.GetComponentInChildren<TMP_Text>(true).font;
        Sprite buffIcon = null, debuffIcon = null;
        foreach (string guid in AssetDatabase.FindAssets("t:RunModifier"))
        {
            var modifier = AssetDatabase.LoadAssetAtPath<RunModifier>(AssetDatabase.GUIDToAssetPath(guid));
            if (!modifier || !modifier.icon) continue;
            if (modifier.isBuff && !buffIcon) buffIcon = modifier.icon;
            if (!modifier.isBuff && !debuffIcon) debuffIcon = modifier.icon;
            if (buffIcon && debuffIcon) break;
        }
        if (!buffIcon || !debuffIcon) throw new InvalidOperationException("Reward previews require real buff and debuff icons.");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            foreach (var root in scene.GetRootGameObjects()) if (root.name == GalleryName) UnityEngine.Object.DestroyImmediate(root);
            var gallery = new GameObject(GalleryName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(gallery, scene);
            var canvas = gallery.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
            var scaler = gallery.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            var background = Image(gallery.transform, "Gallery background", new Vector2(1920,1080), Vector2.zero);
            background.color = new Color(.025f,.018f,.04f,.98f);
            Label(gallery.transform, font, "REWARD ICON ANIMATIONS", new Vector2(0,445), new Vector2(1700,70), 40, Color.white);
            Label(gallery.transform, font, "BUFFS", new Vector2(0,350), new Vector2(1700,50), 28, new Color(.5f,1,.65f));
            Label(gallery.transform, font, "DEBUFFS", new Vector2(0,-40), new Vector2(1700,50), 28, new Color(1,.45f,.4f));
            for (int kind=0;kind<2;kind++)
            for (int tier=0;tier<5;tier++)
            {
                var rarity=(RunModRarity)tier; bool debuff=kind==1;
                string name=rarity+"_"+(debuff?"Debuff":"Buff")+"_IconVFX";
                var preview=new GameObject(name,typeof(RectTransform));
                var rect=(RectTransform)preview.transform; rect.sizeDelta=new Vector2(220,220);
                var icon=Image(preview.transform,"Reward icon",new Vector2(130,130),Vector2.zero);
                icon.sprite=debuff?debuffIcon:buffIcon;
                icon.preserveAspect=true;
                var fx=RewardIconBackdrop.Attach(icon,reward.colors.GetRarity(rarity));
                fx.rarity=rarity; fx.isDebuff=debuff; fx.previewAnimation=true;
                fx.animationProfile = RewardIconAnimationProfile.For(rarity, debuff);
                if (!fx.animationProfile) throw new Exception("Missing animation intensity profile for " + name);
                string path=Folder+"/"+name+".prefab";
                var prefab=PrefabUtility.SaveAsPrefabAsset(preview,path);
                UnityEngine.Object.DestroyImmediate(preview);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                instance.transform.SetParent(gallery.transform,false);
                ((RectTransform)instance.transform).anchoredPosition=new Vector2((tier-2)*340,kind==0?205:-185);
                Label(gallery.transform,font,rarity.ToString(),new Vector2((tier-2)*340,kind==0?80:-310),new Vector2(300,50),26,reward.colors.GetRarity(rarity));
            }
            Label(gallery.transform,font,"Select an icon's Animation Profile to tune intensity, motes and aura in the Inspector. Changes also apply in Marathon.\nDisable this gallery Canvas to view the other test-scene animations.",new Vector2(0,-445),new Vector2(1700,90),23,Color.white);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            // Save only our scene/prefabs, not dynamic font atlases dirtied by previews.
            var previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var copy = UnityEngine.Object.Instantiate(gallery);
                SceneManager.MoveGameObjectToScene(copy, previewScene);
                var effects = copy.GetComponentsInChildren<RewardIconBackdrop>();
                if (effects.Length != 10) throw new Exception("Expected ten rarity/polarity previews.");
                foreach (var effect in effects)
                {
                    for (int rebind = 0; rebind < 3; rebind++)
                        RewardIconBackdrop.Attach(effect.icon.GetComponent<UnityEngine.UI.Image>(), effect.color);
                    if (!effect.aura || effect.aura.owner != effect || !effect.animationProfile)
                        throw new Exception("Preview must share its gameplay profile and have an aura.");
                    if (effect.aura.transform.GetSiblingIndex() >= effect.plate.transform.GetSiblingIndex() ||
                        effect.plate.transform.GetSiblingIndex() >= effect.icon.GetSiblingIndex() || effect.transform.GetSiblingIndex() <= effect.icon.GetSiblingIndex())
                        throw new Exception("Aura must sit behind the icon and motes in front.");
                    var shared = effect.animationProfile;
                    if (shared != RewardIconAnimationProfile.For(effect.rarity, effect.isDebuff))
                        throw new Exception("Preview and gameplay must resolve the same intensity settings.");
                    var temporary = UnityEngine.Object.Instantiate(shared);
                    try
                    {
                        effect.animationProfile = temporary;
                        int Vertices(UnityEngine.UI.Graphic graphic)
                        {
                            using var mesh = new UnityEngine.UI.VertexHelper();
                            graphic.GetType().GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                                null, new[]{typeof(UnityEngine.UI.VertexHelper)}, null)
                                .Invoke(graphic, new object[]{mesh});
                            return mesh.currentVertCount;
                        }
                        temporary.intensity = 1;
                        int low = Vertices(effect);
                        temporary.intensity = 2;
                        if (Vertices(effect) <= low || Vertices(effect.aura) == 0)
                            throw new Exception("Intensity must strengthen the shared animation and enable its aura.");
                        effect.previewAnimation = false;
                        if (Vertices(effect) != 16 || Vertices(effect.aura) != 0)
                            throw new Exception("Unselected gameplay icons must keep only their static frame.");
                    }
                    finally
                    {
                        effect.previewAnimation = true; effect.animationProfile = shared;
                        UnityEngine.Object.DestroyImmediate(temporary);
                    }
                    typeof(RewardIconBackdrop).GetField("clock",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(effect,1.3f);
                    effect.SetAllDirty();
                    effect.aura.SetAllDirty();
                }
                typeof(CastleCelebrationValidation).GetMethod("Capture",BindingFlags.NonPublic|BindingFlags.Static)
                    .Invoke(null,new object[]{copy.GetComponent<Canvas>(),previewScene,"Logs/RewardIconGallery-preview.png"});
            }
            finally { EditorSceneManager.ClosePreviewScene(previewScene); }
            Debug.Log("Created 10 reward icon animation prefabs and the AnimationTestScene preview gallery.");
        }
        finally { if(opened) EditorSceneManager.CloseScene(scene,true); }
    }
    static void ValidatePresentationRepairs()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, flags).Invoke(target, args);
        var scene = EditorSceneManager.NewPreviewScene();
        RenderTexture raycastTexture = null;
        try
        {
            var root = new GameObject("Presentation validation", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(root, scene);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/Volume_Panel.prefab"), root.transform);
            var volume = settings.GetComponent<VolumePanelUI>();
            Call(volume, "ConfigureStickyPlaylistHeader");
            var field = typeof(VolumePanelUI).GetField("stickyPlaylistHeader", flags);
            var header = (RectTransform)field.GetValue(volume);
            if (!header || header.sizeDelta.y < 52 || !header.GetComponent<UnityEngine.UI.Image>().raycastTarget || header.GetComponent<UnityEngine.UI.Image>().color.a != 1)
                throw new Exception("Playlist header must be taller, opaque and block input.");
            // Raycast the real header over a simulated obscured playlist control.
            header.SetParent(root.transform, false);
            header.gameObject.SetActive(true);
            header.anchorMin = header.anchorMax = new Vector2(.5f,.5f);
            header.pivot = new Vector2(.5f,.5f); header.sizeDelta = new Vector2(600,52); header.anchoredPosition = Vector2.zero;
            var covered = Image(root.transform, "Covered play control", new Vector2(600,52), Vector2.zero);
            covered.raycastTarget = true;
            covered.transform.SetSiblingIndex(header.GetSiblingIndex());
            var eventObject = new GameObject("Raycast fixture", typeof(UnityEngine.EventSystems.EventSystem));
            SceneManager.MoveGameObjectToScene(eventObject, scene);
            var camera = new GameObject("Raycast camera", typeof(Camera)).GetComponent<Camera>();
            SceneManager.MoveGameObjectToScene(camera.gameObject, scene); camera.scene = scene;
            camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camera.transform.position = new Vector3(0,0,-10); camera.orthographic = true;
            raycastTexture = new RenderTexture(960,540,24); camera.targetTexture = raycastTexture;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var pointer = new UnityEngine.EventSystems.PointerEventData(eventObject.GetComponent<UnityEngine.EventSystems.EventSystem>())
            { position = RectTransformUtility.WorldToScreenPoint(camera, header.position) };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            root.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject != header.gameObject)
                throw new Exception("Pinned header must intercept input before controls behind it. Hits: " +
                    string.Join(", ", hits.ConvertAll(hit => hit.gameObject.name)) + " Header depth: " + header.GetComponent<UnityEngine.UI.Image>().depth);

            var controllerObject = new GameObject("Inactive controller fixture");
            controllerObject.transform.SetParent(root.transform); controllerObject.SetActive(false);
            var controller = controllerObject.AddComponent<GameController>();
            var pause = new GameObject("Inactive pause", typeof(RectTransform), typeof(Canvas));
            pause.transform.SetParent(root.transform); pause.GetComponent<Canvas>().overrideSorting = true; pause.SetActive(false);
            typeof(GameController).GetField("pausePanel", flags).SetValue(controller, pause);
            if ((Transform)Call(controller, "ResolveSpecialAbilityPopupParent") != root.transform)
                throw new Exception("Special cinematic must escape the inactive nested pause canvas.");

            var popupObject = new GameObject("Prewarmed dimmer fixture", typeof(RectTransform), typeof(SpecialAbilityPopup));
            popupObject.transform.SetParent(root.transform, false);
            var dimmer = Image(popupObject.transform, "Dimmer_Panel", new Vector2(100,100), Vector2.zero);
            dimmer.color = new Color(0,0,0,.6f);
            var popup = popupObject.GetComponent<SpecialAbilityPopup>();
            Call(popup, "PrepareIntroState"); popup.ResetIntroState(); Call(popup, "ApplyDimmerAlpha", 1f);
            if (Mathf.Abs(dimmer.color.a - .6f) > .001f)
                throw new Exception("Prewarming must retain the authored dimmer alpha.");

            var row = new GameObject("Result icon fixture", typeof(VictoryModifierRowUI)).GetComponent<VictoryModifierRowUI>();
            row.transform.SetParent(root.transform);
            var resultIcon = Image(row.transform,"IconImage",new Vector2(64,64),Vector2.zero);
            row.Bind(null, "", "", Color.green); row.Bind(null, "", "", Color.blue);
            if (resultIcon.transform.childCount != 4) throw new Exception("Rebinding must reuse four result icon edges.");
            foreach (Transform edge in resultIcon.transform)
                if (edge.GetComponent<UnityEngine.UI.Image>().color != Color.blue) throw new Exception("Result frame must update its rarity tint.");
            var board = new GameObject("Floor ordering fixture", typeof(RectTransform), typeof(Board)).GetComponent<Board>();
            board.transform.SetParent(root.transform, false);
            ((RectTransform)board.transform).sizeDelta = new Vector2(480,720);
            Call(board, "Awake"); board.RecomputeCellMetrics();
            var cell = new Vector2Int(2,2);
            board.SetFloorEffect(cell, Board.FloorEffectType.Poison, 1, 10, -1);
            board.AddBossLightning(cell, 1, 10, 1);
            board.SetFloorEffect(new Vector2Int(3,2), Board.FloorEffectType.Burn, 1, 10, -1);
            Call(board, "TickFloorEffects");
            var lightningLayer = board.overlayRoot.Find("Lightning floor layer");
            if (!lightningLayer || lightningLayer.childCount != 1) throw new Exception("Lightning needs its own upper floor layer.");
            foreach (Transform child in board.overlayRoot)
                if (child != lightningLayer && child.name.StartsWith("Border_") && child.GetSiblingIndex() > lightningLayer.GetSiblingIndex())
                    throw new Exception("Poison/fire borders must stay below lightning.");
            Call(board, "TickBossLightning", Time.time + 100f);
            if (!board.HasFloorEffectOfType(cell, Board.FloorEffectType.Poison) || board.HasFloorEffectOfType(cell, Board.FloorEffectType.Lightning))
                throw new Exception("Expiring lightning must preserve the original floor effect.");

            var option = new GameObject("Standard reward fixture", typeof(RectTransform), typeof(RunModOptionButton)).GetComponent<RunModOptionButton>();
            option.transform.SetParent(root.transform, false);
            option.icon = Image(option.transform, "Icon", new Vector2(64,64), Vector2.zero);
            var modifier = ScriptableObject.CreateInstance<RunModifier>();
            try
            {
                modifier.rarity = RunModRarity.Rare; modifier.isBuff = false;
                modifier.displayName = "Test"; modifier.description = "Test";
                option.Bind(modifier, null); option.SetSelected(true);
                var fx = option.GetComponentInChildren<RewardIconBackdrop>();
                if (!fx || !fx.IsAnimating || !fx.isDebuff || fx.rarity != RunModRarity.Rare)
                    throw new Exception("Standard/Chaos rewards must share rarity and debuff animation profiles.");
                option.SetSelected(false);
                if (fx.IsAnimating || option.transform.Find("Selected Rarity VFX").gameObject.activeSelf)
                    throw new Exception("Reward selection effects must stop when untargeted.");
            }
            finally { UnityEngine.Object.DestroyImmediate(modifier); }
            Debug.Log("Presentation repair validation passed: header raycast, inactive pause canvas, prewarmed dimmer, result frames, lightning layering/expiration and Standard/Chaos reward effects.");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            if (raycastTexture) { raycastTexture.Release(); UnityEngine.Object.DestroyImmediate(raycastTexture); }
        }
    }
    static Image Image(Transform parent,string name,Vector2 size,Vector2 position)
    {
        var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent,false); image.raycastTarget=false;
        image.rectTransform.sizeDelta=size; image.rectTransform.anchoredPosition=position; return image;
    }
    static void Label(Transform parent,TMP_FontAsset font,string text,Vector2 position,Vector2 size,float fontSize,Color color)
    {
        var label=new GameObject(text.Split('\n')[0],typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent,false); label.rectTransform.sizeDelta=size; label.rectTransform.anchoredPosition=position;
        label.font=font; label.fontSize=fontSize; label.text=text; label.color=color; label.alignment=TextAlignmentOptions.Center; label.raycastTarget=false;
    }
}
#endif

