#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class HelpScenarioValidation
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool okay, string message) { if (!okay) throw new Exception(message); }
    [MenuItem("Tetrabeasts/Validate and Render Help Scenarios")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run outside Play mode.");
        Directory.CreateDirectory("Logs/HelpScenarios");
        var scene=EditorSceneManager.NewPreviewScene();
        var random=UnityEngine.Random.state;
        float timeScale=Time.timeScale;
        string originalLanguage=TetrabeastsLocalization.CurrentLanguageCode;
        RenderTexture texture=null;
        try
        {
            TetrabeastsLocalization.SetLanguageCode("en",false);
            var art=GameplayPresentationAssets.Load();
            Check(art && art.castle && art.commander && art.pieces.Length==4 && art.monsters.Length==4,"Missing demonstration artwork.");
            Check(art.castleGauge && art.reserveGauge && art.specialGauge,"Gameplay gauge templates are missing.");
            Check(art.teleport && art.zipPad && art.lightningWarning && art.monsters[3].healSprite,"Missing transport, warning or healing artwork.");
            ValidateRotationAnchors();
            Check(art.lightningStrikes.Length==3 && art.lightningStrikes.All(p=>p && p.GetComponent<Animator>()),"All three authored strike prefabs are required.");
            Check(art.lightningSounds.Length>0 && art.lightningSounds.All(s=>s),"Strike audio references are missing.");
            var topics=AssetDatabase.FindAssets("t:HelpTopicSO").Select(g=>AssetDatabase.LoadAssetAtPath<HelpTopicSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Check(topics.All(t=>!t.videoClip),"A placeholder help video is still assigned.");
            var demos=topics.Where(t=>t.demonstration!=HelpDemoKind.None).ToArray();
            Check(demos.Length==46,"Expected all 46 scripted help topics, including every boss ability.");
            Check(art.magicShieldDome && art.rowBlastWarning && art.siphonParticles && art.uiHover && art.uiClick,"Missing native shield, boss, or UI sound assets.");
            Check(art.stoneDamaged && art.stoneCritical && art.obstacleBackground && art.fullBoardWarning && art.invulnerabilityShield && art.gravityBoost && art.forcedDuplication,"Missing native obstacle states or boss ability artwork.");
            Check(topics.Where(t=>t.name=="Landing_Hint"||t.name=="Loss_Condition_1"||t.name=="Loss_Condition_2").All(t=>!t.image),"Outdated development images are still assigned.");
            Check(topics.Any(t=>t.name=="Spike_Trap"&&t.title=="Spike Trap"),"Spike topic title was not updated.");
            var canvas=new GameObject("Help validation",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();
            SceneManager.MoveGameObjectToScene(canvas.gameObject,scene);
            var camera=new GameObject("Help preview camera",typeof(Camera)).GetComponent<Camera>();
            SceneManager.MoveGameObjectToScene(camera.gameObject,scene); camera.scene=scene;
            camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=300;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            texture=new RenderTexture(800,600,24);camera.targetTexture=texture;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(800,600);
            var view=HelpScenarioPlayer.Create((RectTransform)canvas.transform);
            var font=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/Help_Panel.prefab").GetComponent<HelpMenuUI>().descriptionText.font;
            var results=new List<string>();
            ValidateHelpPanelPresentation(canvas,topics);
            Time.timeScale=0; // Every scenario must complete even while the real game is paused.
            foreach(var topic in demos)
            {
                var stack=new Stack<IEnumerator>(); stack.Push(view.BeginPreview(topic.demonstration,font,.05f));
                int frames=0;
                int contactFrames=0;
                var seenSprites=new HashSet<Sprite>();
                bool sawEmptySiphon=false,sawInterruptedSiphon=false;
                while(stack.Count>0)
                {
                    var current=stack.Peek();
                    if(!current.MoveNext()){(current as IDisposable)?.Dispose();stack.Pop();continue;}
                    if(current.Current is IEnumerator nested){stack.Push(nested);continue;}
                    frames++; Check(frames<1200,"Scenario did not complete: "+topic.name);
                    foreach(var fx in view.GetComponentsInChildren<FloorAmbientVfx>()) {typeof(FloorAmbientVfx).GetField("clock",Private).SetValue(fx,frames*.05f);fx.SetVerticesDirty();}
                    foreach(var fx in view.GetComponentsInChildren<PixelDebrisVfx>()) typeof(PixelDebrisVfx).GetMethod("Advance",Private).Invoke(fx,new object[]{.05f});
                    foreach(var animator in view.GetComponentsInChildren<Animator>())if(animator.enabled)animator.Update(.05f);
                    Check(view.GetComponentsInChildren<CanvasGroup>().Where(g=>g.name=="800 x 600 demonstration").All(g=>g.alpha==1),"The help scene must stay opaque.");
                    if(frames==1) ValidateFormation(view,topic.demonstration);
                    if(topic.demonstration==HelpDemoKind.LightningBolt)
                    {
                        var bolt=view.GetComponentsInChildren<Image>().FirstOrDefault(i=>i.name=="MonsterPortrait" && i.sprite==art.bolt.specialSprite);
                        if(bolt && bolt.transform.parent is RectTransform tile && tile.GetComponent<CanvasGroup>().alpha>0)
                        {
                            Vector2 below=tile.anchoredPosition-Vector2.up*tile.rect.height;
                            if(view.GetComponentsInChildren<RectTransform>().Any(r=>r.name=="Example tile" && r.anchoredPosition==below))
                                contactFrames++;
                        }
                    }
                    foreach(var picture in view.GetComponentsInChildren<Image>())if(picture.sprite)seenSprites.Add(picture.sprite);
                    var action=view.GetComponentsInChildren<TMP_Text>().FirstOrDefault(t=>t.name=="Action");
                    if(action){string message=action.text.Replace('\n',' ');sawEmptySiphon|=message.Contains("Gauge empty");sawInterruptedSiphon|=message.Contains("siphon interrupted");}
                    if(frames==35 || frames==50 || frames==65 || frames==95 || frames==135 || frames==185) Capture(camera,texture,$"Logs/HelpScenarios/{topic.demonstration}-{frames}.png");
                }
                Check(frames>0,"Empty scenario: "+topic.name);
                if(topic.demonstration==HelpDemoKind.LightningBolt)
                    Check(contactFrames>=6,"Lightning must visibly land directly above the top unit before striking.");
                Check(view.GetComponentsInChildren<Graphic>(true).All(g=>!g.raycastTarget),"Help art must not intercept menu controls.");
                if(topic.demonstration==HelpDemoKind.Stone)Check(seenSprites.Contains(art.stoneDamaged)&&seenSprites.Contains(art.stoneCritical),"Stone did not show both damage states.");
                if(topic.demonstration==HelpDemoKind.Spike)Check(seenSprites.Contains(art.spikeLow)&&seenSprites.Contains(art.spikeHigh),"Spike trap did not alternate frames.");
                if(topic.demonstration==HelpDemoKind.SpecialSiphon)Check(sawEmptySiphon&&sawInterruptedSiphon,"Siphon must demonstrate both valid endings.");
                Capture(camera,texture,$"Logs/HelpScenarios/{topic.demonstration}-end.png");
                results.Add(topic.demonstration+": PASS ("+frames+" steps, paused clock)");
            }
            Check(JsonUtility.ToJson(random)==JsonUtility.ToJson(UnityEngine.Random.state),"Help demonstrations consumed gameplay RNG.");
            // Keep the preview alive for the localization pass. The preview scene
            // owns its lifetime and releases it in finally, including on failure.
            view.Stop();
            results.Add("PASS: all native loops completed; all old video references replaced; three authored strikes and audio wired; no RNG use.");
            results.Add("PASS: seven standard shape anchors, four-turn identity, inverse rotations, save-order stability, and no precompleted rows.");
            ValidateLocalizedCaptions(view,font,camera,texture);
            results.Add("PASS: localized caption bounds in seven languages; localized samples rendered.");
            File.WriteAllLines("Logs/HelpScenarios-validation.txt",results);
            Debug.Log(results.Last());
        }
        catch(Exception e){File.WriteAllText("Logs/HelpScenarios-validation.txt",e.ToString());throw;}
        finally
        {
            Time.timeScale=timeScale;UnityEngine.Random.state=random;
            TetrabeastsLocalization.SetLanguageCode(originalLanguage,false);
            EditorSceneManager.ClosePreviewScene(scene);
            if(texture){texture.Release();Object.DestroyImmediate(texture);}
        }
    }
    static void ValidateLocalizedCaptions(HelpScenarioPlayer view,TMP_FontAsset font,Camera camera,RenderTexture texture)
    {
        var explain=typeof(HelpScenarioPlayer).GetMethod("Explain",Private);
        string source=File.ReadAllText("Assets/Scripts/HelpScreen/HelpScenarioPlayer.cs");
        var captions=new HashSet<string>();
        foreach(System.Text.RegularExpressions.Match call in System.Text.RegularExpressions.Regex.Matches(source,@"Explain\((.*?)\);",System.Text.RegularExpressions.RegexOptions.Singleline))
            foreach(System.Text.RegularExpressions.Match value in System.Text.RegularExpressions.Regex.Matches(call.Groups[1].Value,"\"((?:\\\\.|[^\"\\\\])*)\""))
                if(!value.Groups[1].Value.StartsWith(" floor effect"))captions.Add(System.Text.RegularExpressions.Regex.Unescape(value.Groups[1].Value));
        foreach(string language in new[]{"en","es","pt-BR","de","fr","ru","zh-CN"})
        {
            TetrabeastsLocalization.SetLanguageCode(language,false);
            // Use the standard caption area, then the compact area beside the special gauge.
            foreach(var scenario in new[]{HelpDemoKind.Invulnerable,HelpDemoKind.SpecialSiphon})
            {
                var routine=view.BeginPreview(scenario,font,.05f);
                var label=view.GetComponentsInChildren<TMP_Text>().First(t=>t.name=="Action");
                foreach(string caption in captions)
                {
                    if(scenario==HelpDemoKind.SpecialSiphon &&
                       !new[]{"Boss channels Siphon\nYour special charge flows\nback to the castle", "Gauge empty: 0%\nThe siphon ends", "Another siphon begins\nClear a row to interrupt it", "The row-clear attack\ntravels to the castle", "Castle damaged: siphon interrupted\nRemaining charge is kept", "Special gauge full\nFiery fill and pulsing text\nmean your ability is ready", "At 100%, activate\nyour commander's ability"}.Contains(caption))continue;
                    explain.Invoke(view,new object[]{caption});label.ForceMeshUpdate();
                    // All text remains within the available demonstration area.
                    Check(label.preferredHeight<=label.rectTransform.rect.height+2,$"Caption overflows ({language}, {scenario}, height {label.preferredHeight:0.#}/{label.rectTransform.rect.height}, size {label.fontSize}): {caption}");
                }
                var stack=new Stack<IEnumerator>();stack.Push(routine);
                int frames=0;
                while(stack.Count>0 && frames<40)
                {
                    var current=stack.Peek();
                    if(!current.MoveNext()){(current as IDisposable)?.Dispose();stack.Pop();continue;}
                    if(current.Current is IEnumerator nested){stack.Push(nested);continue;}
                    frames++;
                }
                label.ForceMeshUpdate();
                Capture(camera,texture,$"Logs/HelpScenarios/Localized-{language}-{scenario}.png");
                while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();
            }
        }
    }
    static void ValidateHelpPanelPresentation(Canvas canvas,HelpTopicSO[] topics)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/Help_Panel.prefab");
        var instance=Object.Instantiate(prefab,canvas.transform,false);
        try
        {
            var menu=instance.GetComponent<HelpMenuUI>();
            // Exercise layout and dynamically created buttons without starting media coroutines.
            menu.videoRoot=null;menu.videoRawImage=null;menu.videoPlayer=null;
            foreach(Transform child in menu.contentRoot.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            menu.RebuildSidebar();
            var noImage=topics.First(t=>t.name=="Landing_Hint");
            var withImage=topics.First(t=>t.name=="Enemy_Attack");
            menu.ShowTopic(withImage);Canvas.ForceUpdateCanvases();
            var background=(RectTransform)menu.descriptionBackgroundBox.transform;
            float wide=background.rect.width;
            menu.ShowTopic(noImage);Canvas.ForceUpdateCanvases();
            Check(background.rect.width<wide-100,"No-image description background did not shrink.");
            var selected=instance.GetComponentsInChildren<HelpTopicButtonUI>(true).First(b=>b.Topic==noImage);
            var other=instance.GetComponentsInChildren<HelpTopicButtonUI>(true).First(b=>b.Topic==withImage);
            Check(selected.button.colors.normalColor!=other.button.colors.normalColor,"Selected topic lacks a persistent color.");
            Check(selected.button.colors.normalColor==(Color)new Color32(169,107,255,255),"Selected topic should match the Codex button.");
            Check(instance.GetComponentsInChildren<Button>(true).All(b=>b.GetComponent<UIButtonSFX>() && b.GetComponent<UIButtonSFX>().hoverClip && b.GetComponent<UIButtonSFX>().clickClip),"A help button is missing hover/click audio.");
            menu.ShowTopic(withImage);Canvas.ForceUpdateCanvases();
            Check(Mathf.Approximately(background.rect.width,wide),"Image description background did not restore its width.");
        }
        finally {Object.DestroyImmediate(instance);}
    }
    static void ValidateFormation(HelpScenarioPlayer view,HelpDemoKind kind)
    {
        var rows=new Dictionary<int,HashSet<int>>();
        var list=(IEnumerable)typeof(HelpScenarioPlayer).GetField("units",Private).GetValue(view);
        foreach(var unit in list)
        {
            var type=unit.GetType();int x=(int)type.GetField("x").GetValue(unit),y=(int)type.GetField("y").GetValue(unit);
            if(y<0 || y>=8)continue;
            if(!rows.TryGetValue(y,out var cells))rows[y]=cells=new HashSet<int>();
            Check(cells.Add(x),"Overlapping example units in "+kind+" at "+x+","+y);
        }
        Check(rows.Values.All(r=>r.Count<8),"A row was already complete before the demonstration: "+kind);
    }
    static void ValidateRotationAnchors()
    {
        var shapes=AssetDatabase.FindAssets("t:TetrominoData").Select(g=>AssetDatabase.LoadAssetAtPath<TetrominoData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t=>t && t.special==SpecialType.None && t.cells!=null && t.cells.Length==4).ToArray();
        Check(new[]{"I","J","L","O","S","T","Z"}.All(id=>shapes.Any(t=>t.id==id)),"Missing standard tetromino shapes.");
        foreach(var shape in shapes)
        {
            int index=shape.RotationAnchorIndex;Check(shape.cells[index]==shape.rotationAnchorCell,"Anchor must be an occupied cell: "+shape.name);
            var cells=shape.cells.Select(c=>c+new Vector2Int(4,8)).ToArray();var original=cells.ToArray();var anchor=cells[index];
            for(int turn=0;turn<4;turn++)
            {
                cells=cells.Select(c=>TetrominoData.RotateCell(c,anchor,true)).ToArray();
                Check(cells[index]==anchor,"Anchor moved: "+shape.name);
                Check(cells.Distinct().Count()==4,"Rotation merged cells: "+shape.name);
            }
            Check(cells.SequenceEqual(original),"Four turns did not restore formation: "+shape.name);
            foreach(var cell in original)Check(TetrominoData.RotateCell(TetrominoData.RotateCell(cell,anchor,true),anchor,false)==cell,"CW/CCW mismatch.");
            var snapshot=new MarathonMatchSnapshot.PieceState{cells=original.ToList()};
            var restored=JsonUtility.FromJson<MarathonMatchSnapshot.PieceState>(JsonUtility.ToJson(snapshot));
            Check(restored.cells[index]==anchor,"Save/restore changed the anchor cell order.");
        }
    }
    static void Capture(Camera camera,RenderTexture texture,string path)
    {
        Canvas.ForceUpdateCanvases();
        foreach(var label in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))if(label.gameObject.scene==camera.scene)label.ForceMeshUpdate();
        camera.Render();var previous=RenderTexture.active;RenderTexture.active=texture;
        var pixels=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
        try{pixels.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);pixels.Apply();File.WriteAllBytes(path,pixels.EncodeToPNG());}
        finally{RenderTexture.active=previous;Object.DestroyImmediate(pixels);}
    }
}
#endif
