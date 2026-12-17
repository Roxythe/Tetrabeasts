using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Values are serialized in HelpTopicSO assets. Append new scenarios rather than reordering.
public enum HelpDemoKind
{
    None=0, Movement=1, Rotation=2, QuickDrop=3, LandingHint=4, Pause=5,
    Bomb=6, LightningBolt=7, Death=8, Earthquake=9, Poison=10, Fire=11,
    LightningFloor=12, Spike=13, SpawnFloorEffects=14, SpawnObstacles=15,
    SpawnTraps=16, LightningStrike=17, Explosive=18, MagicExplosive=19,
    Stone=20, MagicPylon=21, MagicShield=22, RowClear=23, Score=24,
    AttackUnits=25, TankUnits=26, EnemyAttack=27, UnitDeath=28, UnitReserve=29,
    LossReserve=30, LossStack=31, Victory=32, SpecialGauge=33, ActivateSpecial=34,
    Commander=35, Teleport=36, ZipPad=37, Healing=38, BossTeleport=39, BossZipPad=40,
    SpecialSiphon=41, RowBlast=42, ForcedDuplication=43, FullBoardBlast=44,
    IncreasedGravity=45, Invulnerable=46
}

// An isolated presentation board: no live run objects, input, rewards or gameplay RNG.
// Artwork and feedback components are shared with gameplay; the scenario clock is unscaled.
public sealed class HelpScenarioPlayer : MonoBehaviour
{
    const float Cell=52;
    const int Columns=8;
    readonly List<Unit> units=new();
    readonly List<Action<float>> animations=new();
    GameplayPresentationAssets art;
    HelpDemoKind scenario;
    TMP_FontAsset font;
    RectTransform stage, castleShields, underlays, actors, effects;
    TMP_Text caption, counter;
    Slider castleHealth, meter;
    GameObject meterRoot;
    PixelDebrisVfx debris;
    FloatingDamageText damageText;
    Coroutine loop;
    float previewDelta;
    float Delta => previewDelta>0 ? previewDelta : Time.unscaledDeltaTime;
    bool SpecialDemo => scenario==HelpDemoKind.SpecialGauge || scenario==HelpDemoKind.ActivateSpecial || scenario==HelpDemoKind.Commander || scenario==HelpDemoKind.SpecialSiphon;

    sealed class Unit
    {
        public RectTransform root;
        public Image health, portrait, dead;
        public CanvasGroup group;
        public int x,y,type;
        public Color color;
        public bool Visible => root && group.alpha>0;
    }

    public static HelpScenarioPlayer Create(RectTransform videoArea)
    {
        var root=new GameObject("Scripted help demonstration",typeof(RectTransform),typeof(RectMask2D),typeof(HelpScenarioPlayer));
        var rect=(RectTransform)root.transform;
        rect.SetParent(videoArea,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        return root.GetComponent<HelpScenarioPlayer>();
    }
    public void Show(HelpDemoKind kind,TMP_FontAsset textFont)
    {
        Stop();previewDelta=0;scenario=kind;font=textFont;art=GameplayPresentationAssets.Load();
        if(!art || kind==HelpDemoKind.None)return;
        gameObject.SetActive(true);loop=StartCoroutine(RepeatScenario());
    }
    public void Stop()
    {
        if(loop!=null)StopCoroutine(loop);
        loop=null;ClearScene();
    }
    void OnDisable()=>Stop();
    static void Dispose(UnityEngine.Object value)
    {
        if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);
    }
    void ClearScene()
    {
        if(stage){stage.gameObject.SetActive(false);Dispose(stage.gameObject);}
        stage=null;units.Clear();animations.Clear();
    }
#if UNITY_EDITOR
    public IEnumerator BeginPreview(HelpDemoKind kind,TMP_FontAsset textFont,float stepSeconds)
    {
        Stop();scenario=kind;font=textFont;art=GameplayPresentationAssets.Load();previewDelta=stepSeconds;
        BuildScene();return PlayScenario();
    }
#endif
    void LateUpdate()
    {
        if(!stage)return;
        Vector2 size=((RectTransform)transform).rect.size;
        stage.localScale=Vector3.one*Mathf.Max(.001f,Mathf.Min(size.x/800,size.y/600));
    }
    IEnumerator RepeatScenario()
    {
        while(true)
        {
            BuildScene();yield return PlayScenario();yield return Wait(1.4f);
            // Destroy and rebuild in the same frame. The board never fades or exposes the video.
            ClearScene();
        }
    }
    static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=Vector2.one*.5f;
        rect.anchoredPosition=position;rect.sizeDelta=size;return rect;
    }
    static Image Image(string name,Transform parent,Sprite sprite,Color color,Vector2 position,Vector2 size)
    {
        var image=Rect(name,parent,position,size).gameObject.AddComponent<Image>();
        image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;
    }
    TMP_Text Text(string name,Transform parent,string value,Vector2 position,Vector2 size,float pointSize)
    {
        var text=Rect(name,parent,position,size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font=font;text.text=TetrabeastsLocalization.LocalizeText(value);text.fontSize=pointSize;text.color=Color.white;
        text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
        text.enableAutoSizing=true;text.fontSizeMin=pointSize*.8f;text.fontSizeMax=pointSize;return text;
    }
    Vector2 Position(float x,float y)=>new Vector2(-277+x*Cell,-207+y*Cell);
    void Explain(string value)
    {
        string localized=TetrabeastsLocalization.LocalizeText(value);
        // TMP's auto sizing only reacts to overflow: it can leave a single trailing
        // word even when a much more balanced break fits at the same readable size.
        caption.enableAutoSizing=false;
        caption.textWrappingMode=TextWrappingModes.NoWrap;
        float width=caption.rectTransform.rect.width-8;
        float height=caption.rectTransform.rect.height;
        for(float size=27;size>=22;size--)
        {
            caption.fontSize=size;
            caption.textWrappingMode=TextWrappingModes.NoWrap;
            caption.text=BalanceCaption(localized,width);
            caption.textWrappingMode=TextWrappingModes.Normal;
            if(caption.GetPreferredValues(caption.text,width,float.PositiveInfinity).y<=height)break;
        }
        // Retain native character wrapping for unusually long words/translations.
        caption.textWrappingMode=TextWrappingModes.Normal;
    }
    string BalanceCaption(string value,float width)
    {
        var paragraphs=value.Split('\n');
        for(int paragraph=0;paragraph<paragraphs.Length;paragraph++)
        {
            var words=paragraphs[paragraph].Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            if(words.Length<2)continue; // Intentional short headings such as "Invulnerable".
            var costs=new float[words.Length+1];var breaks=new int[words.Length];
            for(int start=words.Length-1;start>=0;start--)
            {
                costs[start]=float.PositiveInfinity;string line="";
                for(int end=start;end<words.Length;end++)
                {
                    line+=(end==start?"":" ")+words[end];
                    float measured=caption.GetPreferredValues(line,float.PositiveInfinity,float.PositiveInfinity).x;
                    if(measured>width && end>start)break;
                    float slack=Mathf.Max(0,width-measured);
                    float cost=slack*slack+width*width*.18f+costs[end+1];
                    if(end==start)cost+=width*width*10; // Avoid orphan words in explanatory sentences.
                    if(cost<costs[start]){costs[start]=cost;breaks[start]=end+1;}
                }
            }
            var lines=new List<string>();
            for(int start=0;start<words.Length;start=breaks[start])
                lines.Add(string.Join(" ",words,start,breaks[start]-start));
            paragraphs[paragraph]=string.Join("\n",lines);
        }
        return string.Join("\n",paragraphs);
    }
    void BuildScene()
    {
        stage=Rect("800 x 600 demonstration",transform,Vector2.zero,new Vector2(800,600));
        stage.gameObject.AddComponent<Canvas>();
        var group=stage.gameObject.AddComponent<CanvasGroup>();group.alpha=1;group.blocksRaycasts=false;
        Image("Backdrop",stage,null,new Color(.025f,.035f,.05f),Vector2.zero,new Vector2(800,600));
        Image("Enemy castle",stage,art.castle.damageStages[0],Color.white,new Vector2(-95,238),new Vector2(455,100));
        // Match gameplay: the board hides the lower half of the shield, while the HUD stays above it.
        castleShields=Rect("Castle shields behind board and gauge",stage,Vector2.zero,new Vector2(800,600));
        Image("Board background",stage,art.castle.boardBackgroundSprite,Color.white,new Vector2(-95,-25),Vector2.one*416);
        for(int i=0;i<=Columns;i++)
        {
            Image("Column line",stage,null,new Color(1,1,1,.45f),new Vector2(-303+i*Cell,-25),new Vector2(1,416));
            Image("Row line",stage,null,new Color(1,1,1,.45f),new Vector2(-95,-233+i*Cell),new Vector2(416,1));
        }
        castleHealth=Gauge(art.castleGauge,"Castle health",new Vector2(-95,214),.4f,out _);
        Bar(castleHealth,1);
        caption=Text("Action",stage,"",new Vector2(250,60),new Vector2(250,235),27);
        counter=Text("Counter",stage,"",new Vector2(250,-145),new Vector2(235,100),26);
        meter=Gauge(SpecialDemo?art.specialGauge:art.reserveGauge,"Player gauge",
            SpecialDemo?new Vector2(250,40):new Vector2(250,150),SpecialDemo?.37f:.55f,out meterRoot);
        meterRoot.SetActive(false);
        if(SpecialDemo)
        {
            // Leave room for longer translations below the native special gauge.
            caption.rectTransform.anchoredPosition=new Vector2(250,-217);caption.rectTransform.sizeDelta=new Vector2(270,130);
            counter.rectTransform.anchoredPosition=new Vector2(250,263);counter.rectTransform.sizeDelta=new Vector2(235,45);
        }
        underlays=Rect("Floor effects under units",stage,Vector2.zero,new Vector2(800,600));
        actors=Rect("Demo pieces and effects",stage,Vector2.zero,new Vector2(800,600));
        effects=Rect("Floor and attack effects above units",stage,Vector2.zero,new Vector2(800,600));
        var textRoot=Rect("Gameplay floating text",stage,Vector2.zero,new Vector2(800,600));
        damageText=textRoot.gameObject.AddComponent<FloatingDamageText>();damageText.ConfigureHelpPreview(textRoot,font);
#if UNITY_EDITOR
        if(previewDelta>0)damageText.EnableManualHelpPreview();
#endif
        debris=PixelDebrisVfx.Create(stage.GetComponent<Canvas>());debris.useUnscaledTime=true;
        LateUpdate();
    }
    Slider Gauge(GameObject prefab,string label,Vector2 position,float scale,out GameObject root)
    {
        root=Instantiate(prefab,stage,false);root.name=label;
        var rect=(RectTransform)root.transform;rect.anchorMin=rect.anchorMax=Vector2.one*.5f;
        rect.anchoredPosition=position;rect.localScale=Vector3.one*scale;
        foreach(var graphic in root.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
        var slider=root.GetComponentInChildren<Slider>(true);
        slider.interactable=false;slider.transition=Selectable.Transition.None;
        slider.wholeNumbers=false;slider.minValue=0;slider.maxValue=1;
        foreach(var labelText in root.GetComponentsInChildren<TMP_Text>(true))
            if(labelText.name.Contains("ActivateSpecial"))labelText.gameObject.SetActive(false);
        return slider;
    }
    void Bar(Slider slider,float value)
    {
        value=Mathf.Clamp01(value);var motion=slider.GetComponent<GaugeLiquidMotion>();
        if(motion)motion.SetTarget(value,!Application.isPlaying);else slider.normalizedValue=value;
        foreach(var label in slider.GetComponentsInChildren<TMP_Text>())
        {
            if(label.name.Contains("Special"))label.text=Mathf.RoundToInt(value*100)+"%";
            else if(slider==castleHealth)label.text=Mathf.RoundToInt(value*1000)+" / 1000";
            else label.text=Mathf.RoundToInt(value*22)+" / 22";
        }
    }
    Unit Tile(int x,int y,int type=0,Sprite icon=null,Color? tint=null)
    {
        Color color=tint??art.pieces[type%art.pieces.Length].color;
        var root=Rect("Example tile",actors,Position(x,y),Vector2.one*Cell);
        var u=new Unit{root=root,x=x,y=y,type=type,color=color,group=root.gameObject.AddComponent<CanvasGroup>()};
        Image("Border",root,null,Color.white,Vector2.zero,Vector2.one*Cell);
        Image("Depleted health",root,art.pieces[0].backgroundImage,new Color(.2f,.2f,.2f),Vector2.zero,Vector2.one*(Cell-2));
        u.health=Image("HealthFill",root,art.pieces[0].backgroundImage,color,Vector2.zero,Vector2.one*(Cell-2));
        u.health.type=UnityEngine.UI.Image.Type.Filled;u.health.fillMethod=UnityEngine.UI.Image.FillMethod.Vertical;u.health.fillOrigin=0;
        var pulse=u.health.gameObject.AddComponent<TetrominoBackgroundPulse>();
        pulse.Configure(color,true,3,1.4f,.22f,.08f,1.18f,.25f,0,1,1.6f,.56f,1,true,(x+y)*.17f);
        var monster=art.monsters[type%art.monsters.Length];
        u.portrait=Image("MonsterPortrait",root,icon?icon:MonsterSkinStore.GetPortrait(monster,MonsterSkinStore.GetValidSelected(monster)),Color.white,Vector2.zero,Vector2.one*(Cell-5));
        u.portrait.preserveAspect=true;
        u.dead=Image("DeadOverlay",root,art.dead,Color.red,Vector2.zero,Vector2.one*(Cell-3));
        u.dead.gameObject.SetActive(false);units.Add(u);return u;
    }
    void HP(Unit u,float health)
    {
        u.health.fillAmount=Mathf.Clamp01(health);u.dead.gameObject.SetActive(health<=0);
        u.portrait.color=health<=0?Color.gray:Color.white;
    }
    void Hit(Unit u,float health,FloatingDamageText.DamageKind kind=FloatingDamageText.DamageKind.Normal)
    {
        int amount=Mathf.RoundToInt(Mathf.Abs(u.health.fillAmount-health)*100);HP(u,health);
        if(amount>0)damageText.Show(u.root,amount,kind,health<=0);
    }
    List<Unit> Formation(int x,int y,int type=0)
    {
        var result=new List<Unit>();
        foreach(var cell in art.pieces[0].cells)result.Add(Tile(x+cell.x,y+cell.y,type));
        return result;
    }
    void ContextUnits()
    {
        Tile(0,0,2);Tile(0,1,2);Tile(1,0,1);Tile(6,0,3);Tile(7,0,0);Tile(7,1,0);
    }
    IEnumerator Tween(float seconds,Action<float> frame)
    {
        for(float elapsed=0;elapsed<seconds;elapsed+=Delta)
        {
            frame(Mathf.Clamp01(elapsed/seconds));
            foreach(var animation in animations)animation(Delta);
#if UNITY_EDITOR
            if(previewDelta>0)
            {
                damageText.AdvanceHelpPreview(Delta);
                foreach(var u in units)if(u.Visible)
                {var pulse=u.health.GetComponent<TetrominoBackgroundPulse>();if(pulse.enabled)pulse.Advance(Delta);}
            }
#endif
            yield return null;
        }
        frame(1);
    }
    IEnumerator Wait(float seconds)=>Tween(seconds,_=>{});
    IEnumerator Move(Unit u,int x,int y,float seconds,bool gravity=false)
    {
        Vector2 from=u.root.anchoredPosition,to=Position(x,y);
        yield return Tween(seconds,p=>u.root.anchoredPosition=Vector2.Lerp(from,to,gravity?p*p:p));u.x=x;u.y=y;
    }
    IEnumerator Shift(List<Unit> shape,Vector2Int offset,float seconds,bool gravity=false)
    {
        var from=new Vector2[shape.Count];for(int i=0;i<shape.Count;i++)from[i]=shape[i].root.anchoredPosition;
        yield return Tween(seconds,p=>{for(int i=0;i<shape.Count;i++)shape[i].root.anchoredPosition=from[i]+(Vector2)offset*Cell*(gravity?p*p:p);});
        foreach(var u in shape){u.x+=offset.x;u.y+=offset.y;}
    }
    IEnumerator Fall(List<Unit> shape,int rows,float seconds)
    {
        // Automatic gravity advances by cells; only quick drops and settling interpolate.
        for(int row=0;row<rows;row++)
        {
            yield return Wait(seconds/Mathf.Max(1,rows));
            foreach(var unit in shape){unit.y--;unit.root.anchoredPosition=Position(unit.x,unit.y);}
        }
    }
    IEnumerator Fall(Unit unit,int destinationRow,float seconds)=>Fall(new List<Unit>{unit},unit.y-destinationRow,seconds);
    IEnumerator LandBolt(Unit bolt, int occupiedRow, float seconds)
    {
        yield return Fall(bolt, occupiedRow + 1, seconds);
        // Fall sets the last cell on return. Show contact before removing the block.
        yield return Wait(.35f);
    }
    IEnumerator Projectile(Vector2 from,Vector2 to,MonsterData attacker=null)
    {
        if(attacker)to.x=from.x;else from.x=to.x;
        Sprite sprite=attacker?MonsterSkinStore.GetAttackSprite(attacker):art.castle.projectileSprite;
        var p=Image(attacker?"Monster attack projectile":"Enemy downshot",actors,sprite,Color.white,from,
            Vector2.one*Cell*(attacker?1:art.castle.projectileVisualScale));p.preserveAspect=true;
        Sprite alternate=attacker?MonsterSkinStore.GetAttackAltSprite(attacker):null;
        yield return Tween(.65f,t=>
        {
            p.rectTransform.anchoredPosition=Vector2.Lerp(from,to,t);
            if(attacker && attacker.attackAnim==AttackAnimType.SpinClockwise)p.rectTransform.localEulerAngles=new Vector3(0,0,-t*.65f*attacker.spinDegreesPerSecond);
            if(attacker && attacker.attackAnim==AttackAnimType.MirrorToggle && alternate)
                p.sprite=Mathf.FloorToInt(t*.65f/Mathf.Max(.03f,attacker.attackToggleInterval))%2==0?sprite:alternate;
        });
        Dispose(p.gameObject);
    }
    IEnumerator ClearRow(List<Unit> row,int origin)
    {
        var outlineRect=Rect("Native row-clear outline",effects,Position(3.5f,row[0].y),new Vector2(Cell*Columns,Cell));
        var outline=outlineRect.gameObject.AddComponent<RowAttackOutlineVFX>();
        outline.manualClock=true;
        outline.Initialize(new Vector2(Cell*Columns,Cell),Columns,new[]{origin},.16f,.09f,.2f,3,new Color(1,.76f,.08f));
        animations.Add(dt=>{if(outline)outline.Advance(dt);});
        foreach(var u in row)
        {
            float distance=Mathf.Abs(u.x-origin)/(float)Mathf.Max(origin,Columns-1-origin);
            u.health.GetComponent<TetrominoBackgroundPulse>().PlayRowClearPulse(distance*.16f,.055f,.08f,.88f,1,1.04f);
        }
        yield return Wait(.3f);outline.Release();foreach(var u in row)Remove(u);
    }
    void Remove(Unit u,bool explosion=false,bool dissolve=false,Vector2? origin=null)
    {
        if(!u.Visible)return;
        if(explosion||dissolve)debris.Burst(u.root.position,Cell,u.color,u.root.anchoredPosition-(origin??u.root.anchoredPosition),explosion,dissolve);
        u.group.alpha=0;
    }
    Image Floor(int x,int y,Board.FloorEffectType type)
    {
        Sprite sprite=type==Board.FloorEffectType.Poison?art.poison:type==Board.FloorEffectType.Burn?art.fire:art.lightning;
        var image=Image(type.ToString(),effects,sprite,Color.white,Position(x,y),Vector2.one*Cell);
        FloorAmbientVfx.Attach(image,type);image.GetComponentInChildren<FloorAmbientVfx>().useUnscaledTime=true;return image;
    }
    IEnumerator Warning(int x,int y,Sprite sprite,float seconds=1.1f)
    {
        var warning=Image("Boss cell warning",actors,sprite,new Color(1,1,1,.65f),Position(x,y),Vector2.one*Cell);warning.preserveAspect=true;
        yield return Tween(seconds,p=>warning.enabled=Mathf.FloorToInt(p*seconds/.16f)%2==0);Dispose(warning.gameObject);
    }
    float OneShot(GameObject instance,float speed=1)
    {
        float duration=0;
        foreach(var graphic in instance.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
        foreach(var animator in instance.GetComponentsInChildren<Animator>(true))
        {
            animator.Rebind();animator.Update(0);if(!animator.runtimeAnimatorController)continue;
            var state=animator.GetCurrentAnimatorStateInfo(0);var clips=animator.GetCurrentAnimatorClipInfo(0);if(clips.Length==0)continue;
            var clip=clips[0].clip;float rate=Mathf.Max(.01f,Mathf.Abs(speed*animator.speed*state.speed*state.speedMultiplier));
            duration=Mathf.Max(duration,clip.length/rate);animator.enabled=false;float time=0;
            // Explicit clip sampling clamps the authored looping clips to exactly one play.
            animations.Add(dt=>{if(!instance||!instance.activeSelf)return;time+=dt*rate;
                clip.SampleAnimation(animator.gameObject,Mathf.Min(time,Mathf.Max(0,clip.length-.0001f)));});
        }
        return Mathf.Max(.1f,duration);
    }
    GameObject DemoStrike(int column,out float duration)
    {
        var strike=Instantiate(art.lightningStrikes[0],actors,false);var rect=(RectTransform)strike.transform;
        rect.anchorMin=rect.anchorMax=Vector2.one*.5f;rect.anchoredPosition=new Vector2(Position(column,0).x,rect.anchoredPosition.y*.5f);rect.localScale*=.5f;
        duration=OneShot(strike);return strike;
    }
    IEnumerator Controls()
    {
        var shape=Formation(3,5);
        if(scenario==HelpDemoKind.Rotation)
        {
            Explain("Rotate clockwise\nThe same anchor cell stays fixed");
            for(int turn=0;turn<4;turn++)
            {
                yield return Wait(.8f);
                var anchorUnit=shape[art.pieces[0].RotationAnchorIndex];var anchor=new Vector2Int(anchorUnit.x,anchorUnit.y);
                var from=new Vector2[shape.Count];var to=new Vector2[shape.Count];
                for(int i=0;i<shape.Count;i++)
                {
                    var u=shape[i];from[i]=u.root.anchoredPosition;
                    var cell=TetrominoData.RotateCell(new Vector2Int(u.x,u.y),anchor,true);
                    u.x=cell.x;u.y=cell.y;to[i]=Position(u.x,u.y);
                }
                yield return Tween(.16f,p=>{for(int i=0;i<shape.Count;i++)shape[i].root.anchoredPosition=Vector2.Lerp(from[i],to[i],p*p*(3-2*p));});
            }
            yield break;
        }
        if(scenario==HelpDemoKind.Movement)
        {
            foreach(var step in new[]{Vector2Int.left,Vector2Int.left,Vector2Int.right,Vector2Int.right,Vector2Int.down,Vector2Int.down})
            {
                Explain(step.y<0?"Soft drop\nMove down one row":step.x<0?"Move left":"Move right");
                yield return Shift(shape,step,.12f);yield return Wait(.55f);
            }
            yield break;
        }
        if(scenario==HelpDemoKind.Pause)
        {
            Explain("Pieces fall during gameplay");yield return Fall(shape,1,1);
            var pause=Image("Pause shade",actors,null,new Color(0,0,0,.8f),new Vector2(-95,-25),new Vector2(416,416));
            Text("Paused",pause.transform,"Paused",Vector2.zero,new Vector2(350,80),40);
            Explain("Pause\nThe board stops");yield return Wait(2);Dispose(pause.gameObject);
            Explain("Resume\nPlay continues");yield return Fall(shape,1,1);yield break;
        }
        var hints=new List<Image>();
        foreach(var u in shape)hints.Add(Image("Landing hint",underlays,null,new Color(1,0,0,.45f),Position(u.x,u.y-5),Vector2.one*Cell));
        Explain(scenario==HelpDemoKind.LandingHint?"Red cells show\nwhere this piece will land":"Quick drop\nLand immediately");
        yield return Wait(1.5f);
        if(scenario==HelpDemoKind.LandingHint)yield return Fall(shape,5,1.8f);
        else yield return Shift(shape,new Vector2Int(0,-5),.12f);
        foreach(var hint in hints)Dispose(hint.gameObject);Explain("Piece locks in place");
    }
    IEnumerator Specials()
    {
        bool quake=scenario==HelpDemoKind.Earthquake,bolt=scenario==HelpDemoKind.LightningBolt,death=scenario==HelpDemoKind.Death;
        var victims=new List<Unit>();
        if(quake)
        {
            // Holes can remain after specials destroy supporting units. Quake resettles them.
            for(int x=0;x<8;x++)
            {
                victims.Add(Tile(x,2+x%3,x%4));
                if(x%2==0)victims.Add(Tile(x,5,x%4,art.stone,Color.gray));
            }
        }
        else if(bolt)
        {
            ContextUnits();
            for(int y=0;y<5;y++)victims.Add(Tile(3,y,y%4));
            Tile(2,0,1);Tile(4,0,2);Floor(3,2,Board.FloorEffectType.Poison);
        }
        else if(death)
        {
            ContextUnits();victims.Add(Tile(3,0));victims.Add(Tile(3,1));victims.Add(Tile(4,0));
            // Include matching contextual units, while leaving different types alone.
            foreach(var u in units)if(u.type==0&&!victims.Contains(u))victims.Add(u);
            Tile(2,0,1);Tile(6,1,2);
        }
        else
        {
            ContextUnits();
            for(int x=2;x<=4;x++)for(int y=0;y<2;y++)victims.Add(Tile(x,y,(x+y)%4));
            victims.Add(Tile(2,2,0,art.stone,Color.gray));victims.Add(Tile(4,2,1));
        }
        var data=quake?art.earthquake:bolt?art.bolt:death?art.death:art.bomb;
        var active=Tile(3,7,0,data.specialSprite,data.color);
        Explain("Special block falls\nand activates when set");
        yield return Wait(.5f);
        if(bolt) yield return LandBolt(active,victims[victims.Count-1].y,1.8f);
        else yield return Fall(active,quake?3:2,1.8f);
        Remove(active);
        if(quake)
        {
            Explain("Earthquake\nLift, fall and settle\ncolumn by column");
            var starts=new Vector2[victims.Count];var targets=new Vector2[victims.Count];
            for(int i=0;i<victims.Count;i++){var u=victims[i];starts[i]=u.root.anchoredPosition;targets[i]=Position(u.x,u.portrait.sprite==art.stone?1:0);}
            yield return Tween(1.6f,p=>
            {
                float time=p*1.6f;
                for(int i=0;i<victims.Count;i++)
                {
                    var u=victims[i];float local=time-Mathf.Abs(u.x-3)*.09f;if(local<0)continue;
                    float y=local<.16f?starts[i].y+18*Mathf.Sin(local/.16f*Mathf.PI*.5f):Mathf.Max(targets[i].y,starts[i].y+18-650*(local-.16f)*(local-.16f));
                    u.root.anchoredPosition=new Vector2(starts[i].x,y);
                }
            });
        }
        else if(bolt)
        {
            Explain("Lightning\nUnits in this column disintegrate\nfrom top to bottom");
            var spark=LightningColumnSpark.Create(effects,Position(3,active.y)-Vector2.up*Cell*.5f,Position(3,0)-Vector2.up*Cell*.5f,Vector2.one*Cell);
            var strike=DemoStrike(3,out float duration);
            yield return Tween(1.4f,p=>
            {
                if(p*1.4f>=duration)strike.SetActive(false);
                spark.SetProgress(p,1);
                foreach(var u in victims)if(u.Visible&&p>=spark.ProgressPastCell(Position(u.x,u.y).y-Cell*.5f))Remove(u,false,true);
            });
            Dispose(strike);
            foreach(var floor in effects.GetComponentsInChildren<FloorAmbientVfx>())Dispose(floor.transform.parent.gameObject);
            yield return Tween(.25f,p=>spark.SetProgress(1,1-p));Dispose(spark.gameObject);
        }
        else if(death)
        {
            Explain("Death\nMatching units wither away\nOther types remain");
            yield return Tween(.8f,p=>{foreach(var u in victims){u.group.alpha=1-p;u.root.localScale=new Vector3(1-p*.45f,1-p*.85f,1);u.portrait.color=Color.Lerp(Color.white,new Color(.25f,.15f,.1f),p);}});
        }
        else
        {
            Explain("Bomb\nDestroys the surrounding 3 x 3 area\nDistant units are safe");
            foreach(var u in victims)if(Mathf.Abs(u.x-3)<=1&&Mathf.Abs(u.y-2)<=1)Remove(u,true,false,Position(3,2));
            yield return Wait(.7f);
        }
    }
    IEnumerator FloorDamage(Board.FloorEffectType type)
    {
        ContextUnits();
        var hazard=Floor(3,0,type);
        var formation=Formation(3,5,1);var target=formation[0];
        string name=type==Board.FloorEffectType.Poison?"Poison":type==Board.FloorEffectType.Burn?"Fire":"Lightning";
        Explain(name+" floor effect\nOnly units on affected cells take damage");
        yield return Fall(formation,5,2);
        float health=1;
        var kind=type==Board.FloorEffectType.Poison?FloatingDamageText.DamageKind.Poison:
            type==Board.FloorEffectType.Burn?FloatingDamageText.DamageKind.Fire:FloatingDamageText.DamageKind.Lightning;
        Explain(type==Board.FloorEffectType.Poison?"Poison damage grows\nwith each tick on this unit":
            type==Board.FloorEffectType.Burn?"Fire deals small hits\nin quick succession":"Lightning damages this cell\nfor a limited time");
        for(int tick=0;tick<5;tick++)
        {
            yield return Wait(type==Board.FloorEffectType.Burn?.5f:.8f);
            health-=type==Board.FloorEffectType.Poison?Mathf.Min(.14f,.07f+tick*.02f):type==Board.FloorEffectType.Burn?.06f:.12f;
            Hit(target,health,kind);counter.text=Mathf.RoundToInt(health*100)+" / 100";
        }
        if(type==Board.FloorEffectType.Lightning){Dispose(hazard.gameObject);Explain("The lightning floor expires\nDamage stops");}
    }
    IEnumerator Floors()
    {
        ContextUnits();
        bool spike=scenario==HelpDemoKind.Spike||scenario==HelpDemoKind.SpawnTraps;
        bool spawn=scenario==HelpDemoKind.SpawnFloorEffects||scenario==HelpDemoKind.SpawnTraps;
        bool boss=scenario==HelpDemoKind.LightningStrike;
        var type=scenario==HelpDemoKind.Poison?Board.FloorEffectType.Poison:scenario==HelpDemoKind.Fire?Board.FloorEffectType.Burn:Board.FloorEffectType.Lightning;
        Image hazard=null;
        if(spawn){Explain("The boss marks cells before spawning hazards");yield return Warning(3,0,spike?art.spikeHigh:art.lightningWarning);}
        if(!boss)
        {
            hazard=spike?Image("Spike underlay",underlays,art.spikeLow,Color.white,Position(3,0),Vector2.one*Cell):Floor(3,0,type);
            if(spike)
            {
                hazard.rectTransform.sizeDelta=Vector2.one*Cell*.9f;
                float spikeTime=0;
                animations.Add(dt=>{if(!hazard)return;spikeTime+=dt;hazard.sprite=Mathf.FloorToInt(spikeTime/.35f)%2==0?art.spikeLow:art.spikeHigh;});
            }
            if(spawn&&!spike){Floor(2,0,Board.FloorEffectType.Poison);Floor(5,0,Board.FloorEffectType.Burn);}
        }
        var shape=Formation(3,5,1);var u=shape[0];
        Explain("A complete piece lands\nUnits outside the hazard remain safe");yield return Fall(shape,5,1.8f);float hp=1;
        if(boss)
        {
            Explain("Boss lightning warns, strikes one cell,\nthen leaves a temporary lightning floor");
            yield return Warning(3,0,art.lightningWarning,1.4f);Hit(u,.65f,FloatingDamageText.DamageKind.Lightning);hp=.65f;hazard=Floor(3,0,type);
        }
        if(spike)
        {
            Explain("Spikes hurt the unit that lands here\nThe other units are unharmed");
            Hit(u,.4f,FloatingDamageText.DamageKind.Spike);counter.text="100 → 40";
            yield return Wait(1.5f);yield break;
        }
        Explain(type==Board.FloorEffectType.Poison?"Poison damage grows\nwhile the same unit stays":type==Board.FloorEffectType.Burn?"Fire deals frequent\nsmall damage":"Lightning deals damage\nthen expires");
        var kind=type==Board.FloorEffectType.Poison?FloatingDamageText.DamageKind.Poison:type==Board.FloorEffectType.Burn?FloatingDamageText.DamageKind.Fire:FloatingDamageText.DamageKind.Lightning;
        for(int tick=0;tick<4;tick++)
        {
            yield return Wait(type==Board.FloorEffectType.Burn?.5f:.85f);
            hp-=type==Board.FloorEffectType.Poison?.07f+tick*.02f:type==Board.FloorEffectType.Burn?.06f:.12f;
            Hit(u,hp,kind);counter.text=Mathf.RoundToInt(hp*100)+" / 100";
            if(spawn)Hit(shape[1],1-(tick+1)*.07f,FloatingDamageText.DamageKind.Poison);
        }
        if(type==Board.FloorEffectType.Lightning){Dispose(hazard.gameObject);Explain("The lightning effect expires\nDamage stops");}
    }
    IEnumerator Obstacles()
    {
        if(scenario==HelpDemoKind.MagicPylon||scenario==HelpDemoKind.MagicShield){yield return Pylon();yield break;}
        ContextUnits();
        if(scenario==HelpDemoKind.SpawnObstacles)
        {
            Explain("The boss marks cells,\nthen adds stone obstacles");
            foreach(var cell in new[]{new Vector2Int(2,0),new Vector2Int(3,0),new Vector2Int(2,1),new Vector2Int(3,1)})
            {yield return Warning(cell.x,cell.y,art.stone,.5f);Tile(cell.x,cell.y,0,art.stone,Color.gray);}
            yield break;
        }
        if(scenario==HelpDemoKind.Explosive||scenario==HelpDemoKind.MagicExplosive)
        {
            var neighbors=new List<Unit>();
            for(int x=2;x<=4;x++)for(int y=0;y<=2;y++)if(x!=3||y!=1)neighbors.Add(Tile(x,y,(x+y)%4));
            if(scenario==HelpDemoKind.MagicExplosive){Explain("The boss marks a cell\nthen creates an explosive");yield return Warning(3,1,art.explosive);}
            var bomb=Tile(3,1,0,art.explosive,Color.gray);
            bomb.health.GetComponent<TetrominoBackgroundPulse>().enabled=false;
            bomb.health.sprite=art.obstacleBackground;bomb.health.color=new Color(.86f,.86f,.86f);
            var fuse=Image("ExplosiveFuseFill",bomb.root,art.obstacleBackground,new Color(.3077478f,1,.25098038f),Vector2.zero,Vector2.one*(Cell-2));
            fuse.type=UnityEngine.UI.Image.Type.Filled;fuse.fillMethod=UnityEngine.UI.Image.FillMethod.Radial360;
            fuse.fillOrigin=(int)UnityEngine.UI.Image.Origin360.Top;fuse.fillClockwise=false;
            fuse.transform.SetSiblingIndex(bomb.health.transform.GetSiblingIndex()+1);
            var flash=Image("ExplosiveFlash",bomb.root,null,Color.clear,Vector2.zero,Vector2.one*(Cell-2));
            Explain("Fuse countdown (sped up)\nClear its row before detonation");
            yield return Tween(3,p=>
            {
                counter.text=TetrabeastsLocalization.LocalizeFormat("{0} s", Mathf.CeilToInt((1-p)*15));fuse.fillAmount=1-p;
                bool pulse=p>=.25f&&p<.29f||p>=.5f&&p<.54f||p>=.75f&&Mathf.FloorToInt((p-.75f)*60)%2==0;
                flash.color=new Color(1,0,0,pulse?.45f:0);
            });
            foreach(var u in neighbors){Hit(u,0,FloatingDamageText.DamageKind.MagicExplosive);Remove(u,true,false,Position(3,1));}
            Remove(bomb,true);Explain("Nearby units are destroyed\nUnits outside the blast are safe");yield break;
        }
        var stone=Tile(3,0,0,art.stone,Color.gray);
        Explain("Stone needs three row-clear or lightning hits\nA bomb destroys it immediately");
        for(int hit=1;hit<=3;hit++)
        {
            var bolt=Tile(3,7,0,art.bolt.specialSprite,art.bolt.color);yield return LandBolt(bolt,stone.y,1.2f);Remove(bolt);
            var spark=LightningColumnSpark.Create(effects,Position(3,0)+Vector2.up*Cell*.5f,Position(3,0)-Vector2.up*Cell*.5f,Vector2.one*Cell);
            yield return Tween(.45f,p=>spark.SetProgress(p,1));Dispose(spark.gameObject);
            counter.text=(3-hit)+" / 3";
            if(hit<3)stone.portrait.sprite=hit==1?art.stoneDamaged:art.stoneCritical;
            else Remove(stone,false,true);
            yield return Wait(.65f);
        }
        Remove(stone,false,true);
    }
    IEnumerator Pylon()
    {
        var row=new List<Unit>();
        foreach(int x in new[]{0,1,5,7})row.Add(Tile(x,0,x%4));
        if(scenario==HelpDemoKind.MagicShield){Explain("The boss marks a cell before creating a magic pylon");yield return Warning(6,0,art.pylon);}
        row.Add(Tile(6,0,0,art.pylon,Color.cyan));var upper=Tile(1,1,2);
        var dome=Image("Native magic pylon shield dome",castleShields,art.magicShieldDome,new Color(1,1,1,.4509804f),new Vector2(-95,183),new Vector2(Cell*Columns,210));
        Explain("Magic pylons shield the castle\nComplete the row to break the pylon");counter.text=TetrabeastsLocalization.LocalizeText("Shield: 50% damage reduction");
        var shape=Formation(3,6);yield return Wait(.6f);yield return Fall(shape,6,1.8f);
        for(int i=0;i<3;i++)row.Add(shape[i]);yield return ClearRow(row,3);Dispose(dome.gameObject);
        yield return Shift(new List<Unit>{upper,shape[3]},Vector2Int.down,.4f,true);
        Explain("The row clear breaks the pylon\nFull attack damage returns");counter.text=TetrabeastsLocalization.LocalizeText("Shield removed");
        yield return Projectile(Position(3,0),new Vector2(-95,214),art.monsters[0]);Bar(castleHealth,.75f);
    }
    IEnumerator Damage()
    {
        ContextUnits();bool tank=scenario==HelpDemoKind.TankUnits;bool lose=scenario==HelpDemoKind.LossReserve;
        var shape=Formation(3,0,tank?2:0);var unit=shape[3];
        Explain(tank?"Defenders have\nmore health and\nsurvive more attacks":"Enemy attacks travel straight down\nand hit the top unit in a column");
        meterRoot.SetActive(true);Bar(meter,lose?1f/22:1);
        for(int hit=1;hit<=3;hit++)
        {
            yield return Wait(.65f);yield return Projectile(new Vector2(Position(unit.x,0).x,214),unit.root.anchoredPosition);
            float health=Mathf.Max(0,1-hit*(tank?.15f:1f/3));Hit(unit,health);counter.text=Mathf.RoundToInt(health*100)+" / 100";
        }
        if(tank){Explain("More health helps\ndefenders withstand\nrepeated attacks");yield break;}
        Explain("At zero health, the unit dies\nReserve decreases by one");Bar(meter,lose?0:21f/22);
        counter.text=TetrabeastsLocalization.LocalizeFormat("Reserves: {0} → {1}", lose?1:22, lose?0:21);
        if(lose){yield return Wait(.8f);Explain("No reserves remain\nRun ends");}
        else if(scenario==HelpDemoKind.UnitReserve){yield return Wait(1);Explain("Castle victory restores reserves\nup to the maximum");counter.text=TetrabeastsLocalization.LocalizeFormat("Reserves: {0} → {1}", 21, 22);Bar(meter,1);}
        else{yield return Wait(.8f);Explain("Dead units contribute\nno attack or special charge");}
    }
    IEnumerator Transport()
    {
        ContextUnits();bool zip=scenario==HelpDemoKind.ZipPad||scenario==HelpDemoKind.BossZipPad;
        bool boss=scenario==HelpDemoKind.BossTeleport||scenario==HelpDemoKind.BossZipPad;
        if(boss&&!zip)
        {
            var shape=Formation(3,0,1);Explain("The boss marks set units\nthen teleports them to open cells");
            yield return Warning(3,0,art.teleport);yield return Warp(shape[0],5,0);
            yield return Warning(2,0,art.teleport);yield return Warp(shape[1],1,1);yield break;
        }
        int row=zip?3:0;
        if(boss){Explain("The boss creates a Zip Pad\nin an empty cell");yield return Warning(3,row,art.zipPad);}
        Image pad;
        if(zip)
        {
            pad=Image("Zip pad backdrop",underlays,art.pieces[0].backgroundImage,new Color(1,.05f,.05f),Position(3,row),Vector2.one*Cell);pad.gameObject.AddComponent<RectMask2D>();
            var arrows=new Image[5];for(int i=0;i<5;i++)arrows[i]=Image("Scrolling zip arrow",pad.transform,art.zipPad,Color.white,Vector2.zero,Vector2.one*Cell*.9f);
            float clock=0;animations.Add(dt=>{if(!pad)return;clock+=dt;for(int i=0;i<5;i++)arrows[i].rectTransform.anchoredPosition=new Vector2(0,Cell*.5f+Cell/3f-i*Cell/3f-Mathf.Repeat(clock*40,Cell/3f));});
        }
        else
        {
            pad=Image("Rotating teleport floor",underlays,art.teleport,Color.white,Position(3,0),Vector2.one*Cell*.9f);
            animations.Add(dt=>{if(pad)pad.rectTransform.Rotate(0,0,-180*dt);});
        }
        var falling=Formation(3,6,1);
        Explain(zip?"Touch a Zip Pad with the active piece\nThe whole piece quick drops":"Land on a teleport floor\nOnly the unit on that cell warps");
        yield return Fall(falling,zip?3:6,1.8f);
        if(zip){yield return Shift(falling,new Vector2Int(0,-3),.12f);Explain("The entire formation locks\nSet units do not trigger Zip Pads");}
        else
        {
            yield return Wait(.25f);yield return Warp(falling[0],5,0);Dispose(pad.gameObject);
            Explain("The floor disappears after activation\nThe other units stay in place");
        }
    }
    IEnumerator Warp(Unit unit,int x,int y)
    {
        yield return Tween(.18f,p=>unit.root.localScale=Vector3.one*(1-p));unit.x=x;unit.y=y;unit.root.anchoredPosition=Position(x,y);
        yield return Tween(.18f,p=>unit.root.localScale=Vector3.one*p);
    }
    IEnumerator Healing()
    {
        ContextUnits();Tile(3,0,3);var left=Tile(2,0,0);var right=Tile(4,0,2);var remote=Tile(7,2,1);
        HP(left,.35f);HP(right,.55f);HP(remote,.4f);
        Explain("Healers restore nearby injured units\nUnits outside healing range stay injured");
        for(int tick=0;tick<3;tick++)
        {
            yield return Wait(.85f);var flashes=new List<Image>();
            foreach(var target in new[]{left,right})
            {
                Hit(target,Mathf.Min(1,target.health.fillAmount+.2f),FloatingDamageText.DamageKind.Heal);
                var flash=Image("Native heal effect",actors,art.monsters[3].healSprite,Color.white,target.root.anchoredPosition,Vector2.one*(Cell-6));flash.preserveAspect=true;flashes.Add(flash);
            }
            yield return Tween(.75f,p=>{foreach(var flash in flashes)flash.color=new Color(1,1,1,.95f*(1-Mathf.SmoothStep(0,1,p)));});
            foreach(var flash in flashes)Dispose(flash.gameObject);
        }
    }
    IEnumerator TopOut()
    {
        // Keep an open well: these rows would not have been cleared already.
        for(int x=0;x<8;x++)if(x!=5)for(int y=0;y<(x==3?8:5+x%3);y++)Tile(x,y,(x+y)%4);
        Explain("Leave room for incoming pieces");var shape=Formation(3,10);yield return Wait(.8f);yield return Fall(shape,2,.8f);
        Explain("The formation locks above the top row\nRun ends");Image("Top boundary",actors,null,Color.red,new Vector2(-95,183),new Vector2(416,5));
    }
    IEnumerator RowAttack()
    {
        var row=new List<Unit>();foreach(int x in new[]{0,1,5,6,7})row.Add(Tile(x,0,x%4));
        var upper=Tile(1,1,2);var upper2=Tile(6,1,1);var shape=Formation(3,6);
        for(int i=0;i<3;i++)row.Add(shape[i]);
        if(SpecialDemo){meterRoot.SetActive(true);Bar(meter,.75f);counter.text=TetrabeastsLocalization.LocalizeFormat("Special: {0}%", 75);}
        Explain(scenario==HelpDemoKind.AttackUnits?"Attack units contribute\nmore damage to a row clear":"Complete a row\nto launch an attack");
        yield return Fall(shape,6,1.8f);yield return Wait(.3f);yield return ClearRow(row,3);
        var settled=new List<Unit>{upper,upper2,shape[3]};yield return Shift(settled,Vector2Int.down,.4f,true);
        yield return Projectile(Position(3,0),new Vector2(-95,214),art.monsters[0]);
        bool victory=scenario==HelpDemoKind.Victory;yield return Tween(.5f,p=>Bar(castleHealth,Mathf.Lerp(1,victory?0:.65f,p)));
        if(scenario==HelpDemoKind.Score){Explain("Row clears increase your score");yield return Tween(.65f,p=>counter.text=TetrabeastsLocalization.LocalizeFormat("Score: {0}", Mathf.RoundToInt(p*100)));}
        else if(victory)Explain("Castle health reaches zero\nVictory!");
        else if(SpecialDemo)
        {
            Explain("Cleared units charge\nthe special gauge");
            yield return Tween(.7f,p=>{Bar(meter,Mathf.Lerp(.75f,1,p));counter.text=TetrabeastsLocalization.LocalizeFormat("Special: {0}%", Mathf.RoundToInt(Mathf.Lerp(75,100,p)));});
            yield return ChargedGauge();
            if(scenario!=HelpDemoKind.Commander)yield break;
            Explain("At 100%, activate\nyour commander's ability");
            settled.Add(Tile(5,0,1));settled.Add(Tile(5,1,2));settled.Add(Tile(7,0,3));Bar(meter,0);counter.text=TetrabeastsLocalization.LocalizeFormat("Special: {0}%", 0);
            if(art.commander.specialAbilityAnimationPrefab)
            {
                var animation=Instantiate(art.commander.specialAbilityAnimationPrefab,actors,false);
                if(animation.transform is RectTransform rect)
                {
                    rect.anchorMin=rect.anchorMax=Vector2.one*.5f;rect.anchoredPosition=new Vector2(-95,20);
                    rect.localScale=Vector3.one*Mathf.Min(390/Mathf.Max(1,rect.rect.width),390/Mathf.Max(1,rect.rect.height));
                }
                yield return Wait(OneShot(animation,art.commander.specialAbilityAnimationPlaybackSpeed));Dispose(animation);
            }
            Explain("Bosco: Charge!\nUnits in the bottom three rows\nattack without complete rows");
            foreach(var u in settled)Remove(u);yield return Projectile(Position(3,0),new Vector2(-95,214),art.monsters[0]);
            yield return Tween(.5f,p=>Bar(castleHealth,Mathf.Lerp(.65f,.25f,p)));
        }
        else Explain("Row cleared\nAttack damages the castle\nBlocks above settle down");
    }
    IEnumerator ChargedGauge()
    {
        Explain("Special gauge full\nFiery fill and pulsing text\nmean your ability is ready");
        var prompt=meterRoot.transform.GetComponentsInChildren<TMP_Text>(true);
        var ready=new List<TMP_Text>();var scales=new List<Vector3>();
        foreach(var label in prompt)if(label.name.Contains("ActivateSpecial"))
        {
            label.text=TetrabeastsControls.ResolveControlPromptTokens(TetrabeastsLocalization.LocalizeText("Special Ready Press [R]"));
            label.transform.SetParent(stage,false);
            label.rectTransform.anchorMin=label.rectTransform.anchorMax=Vector2.one*.5f;
            label.rectTransform.anchoredPosition=new Vector2(-95,-266);
            label.rectTransform.sizeDelta=new Vector2(416,45);label.rectTransform.localScale=Vector3.one;
            label.fontSize=24;label.enableAutoSizing=true;label.fontSizeMin=20;label.fontSizeMax=24;
            label.gameObject.SetActive(true);ready.Add(label);scales.Add(Vector3.one);
        }
        var fill=meter.fillRect.GetComponent<Image>();
        float time=0;
        System.Action<float> animateReady=dt=>
        {
            time+=dt;float phase=time*1.25f;
            if(fill)fill.color=GameController.SpecialReadyFireColor(phase);
            for(int i=0;i<ready.Count;i++)
            {
                ready[i].rectTransform.localScale=scales[i]*Mathf.Lerp(1,1.15f,.5f+.5f*Mathf.Sin(time*2.25f*Mathf.PI*2));
                ready[i].color=Color.white;ready[i].enableVertexGradient=true;
                ready[i].colorGradient=new VertexGradient(GameController.SpecialReadyFireColor(phase),GameController.SpecialReadyFireColor(phase+.17f),
                    Color.Lerp(GameController.SpecialReadyFireColor(phase+.45f),new Color(.55f,.05f,.05f),.45f),
                    Color.Lerp(GameController.SpecialReadyFireColor(phase+.62f),new Color(.55f,.05f,.05f),.45f));
            }
        };
        animations.Add(animateReady);
        yield return Wait(3);
        if(scenario==HelpDemoKind.Commander)
        {
            animations.Remove(animateReady);
            foreach(var label in ready)label.gameObject.SetActive(false);
            if(fill)fill.color=new Color(.8f,.1f,.1f);
        }
    }
    IEnumerator Siphon()
    {
        var row=new List<Unit>();
        foreach(int x in new[]{0,1,5,6,7})row.Add(Tile(x,0,x%4));
        var upperLeft=Tile(0,1,2);var upperRight=Tile(7,1,0);
        meterRoot.SetActive(true);Bar(meter,.9f);
        Explain("Boss channels Siphon\nYour special charge flows\nback to the castle");
        yield return Wait(.8f);
        var target=Rect("Siphon castle target",effects,new Vector2(-95,245),new Vector2(30,30));
        var instance=Instantiate(art.siphonParticles,stage,false);instance.transform.localScale=Vector3.one*.02f;
        var siphon=instance.GetComponent<SpecialSiphonParticleController>()??instance.AddComponent<SpecialSiphonParticleController>();
        siphon.enabled=false;
        var rootCanvas=stage.GetComponent<Canvas>().rootCanvas;
        siphon.Configure(meter,meter.fillRect,target,rootCanvas.worldCamera,5,.15f,1000,null,0,null,effects);
        // Isolate the native effect's cosmetic randomness from the player's run.
        var saved=UnityEngine.Random.state;var random=saved;
        try {UnityEngine.Random.InitState(317);siphon.Begin();random=UnityEngine.Random.state;}
        finally {UnityEngine.Random.state=saved;}
        animations.Add(dt=>
        {
            if(!siphon)return;
            var previous=UnityEngine.Random.state;
            try {UnityEngine.Random.state=random;siphon.AdvanceHelpPreview(dt);random=UnityEngine.Random.state;}
            finally {UnityEngine.Random.state=previous;}
        });
        yield return Tween(3.2f,p=>{float amount=Mathf.Lerp(.9f,0,p);Bar(meter,amount);counter.text=TetrabeastsLocalization.LocalizeFormat("Special: {0}%", Mathf.RoundToInt(amount*100));});
        siphon.StopEmittingAndDrain();Explain("Gauge empty: 0%\nThe siphon ends");
        yield return Wait(1.2f);

        Explain("Another siphon begins\nClear a row to interrupt it");
        Bar(meter,.9f);yield return Wait(.65f);
        saved=UnityEngine.Random.state;
        try {UnityEngine.Random.state=random;siphon.Begin();random=UnityEngine.Random.state;}
        finally {UnityEngine.Random.state=saved;}
        float charge=.9f;
        Action<float> drain=dt=>{charge=Mathf.Max(0,charge-dt*.12f);Bar(meter,charge);counter.text=TetrabeastsLocalization.LocalizeFormat("Special: {0}%", Mathf.RoundToInt(charge*100));};
        animations.Add(drain);
        var shape=Formation(3,6);yield return Fall(shape,6,1.8f);
        for(int i=0;i<3;i++)row.Add(shape[i]);
        yield return ClearRow(row,3);
        Explain("The row-clear attack\ntravels to the castle");
        yield return Projectile(Position(3,0),new Vector2(-95,214),art.monsters[0]);
        // Stop on impact, not when the row clears or the projectile launches.
        Bar(castleHealth,.75f);animations.Remove(drain);siphon.StopEmittingAndDrain();
        Explain("Castle damaged: siphon interrupted\nRemaining charge is kept");
        yield return Shift(new List<Unit>{upperLeft,upperRight,shape[3]},Vector2Int.down,.4f,true);
        yield return Wait(1.2f);Dispose(instance);
    }
    Image BossStatus(Sprite sprite)
    {
        var icon=Image("Native boss ability indicator",effects,sprite,Color.white,new Vector2(250,185),Vector2.one*84);
        icon.preserveAspect=true;
        caption.rectTransform.anchoredPosition=new Vector2(250,-15);
        caption.rectTransform.sizeDelta=new Vector2(250,180);
        return icon;
    }
    IEnumerator DuplicatePieces()
    {
        Tile(7,0,2);Tile(7,1,2);
        var icon=BossStatus(art.forcedDuplication);float clock=0;
        animations.Add(dt=>{clock+=dt;if(icon)icon.rectTransform.localEulerAngles=new Vector3(0,0,clock*50);});
        Explain("Forced duplication\nThe next three pieces\nhave the same shape");
        var next=Rect("Repeated next-piece preview",effects,new Vector2(250,90),new Vector2(110,70));
        foreach(var cell in art.pieces[0].cells)
        {
            var position=(Vector2)cell*25;
            Image("Preview tile",next,art.pieces[0].backgroundImage,art.pieces[0].color,position,Vector2.one*24);
            Image("Preview unit",next,MonsterSkinStore.GetPortrait(art.monsters[0],MonsterSkinStore.GetValidSelected(art.monsters[0])),Color.white,position,Vector2.one*23).preserveAspect=true;
        }
        for(int i=0;i<3;i++)
        {
            counter.text=TetrabeastsLocalization.LocalizeFormat("Duplicates left: {0}", 3-i);
            var shape=Formation(i==0?1:4,6);
            yield return Wait(.5f);yield return Fall(shape,i==2?4:6,1.5f);
        }
        icon.gameObject.SetActive(false);next.gameObject.SetActive(false);
        counter.text=TetrabeastsLocalization.LocalizeFormat("Duplicates left: {0}", 0);Explain("Duplication ends\nThe normal piece queue resumes");
        yield return Wait(1);
    }
    IEnumerator GravityBoost()
    {
        Tile(7,0,2);Tile(7,1,2);
        Explain("Normal gravity\nOne row per falling step");counter.text=TetrabeastsLocalization.LocalizeFormat("Gravity: {0:0.0}", 2f);
        yield return Fall(Formation(1,6),6,3);
        var icon=BossStatus(art.gravityBoost);counter.color=new Color(.8f,.25f,1);
        Explain("Increased gravity\nFalling steps happen\ntwice as often");counter.text=TetrabeastsLocalization.LocalizeFormat("Gravity: {0:0.0}", 4f);
        yield return Fall(Formation(4,6),6,1.5f);
        yield return Tween(.7f,p=>icon.enabled=Mathf.FloorToInt(p/.12f)%2==0);
        icon.gameObject.SetActive(false);counter.color=Color.white;counter.text=TetrabeastsLocalization.LocalizeFormat("Gravity: {0:0.0}", 2f);
        Explain("The boost expires\nNormal falling speed returns");
        yield return Fall(Formation(4,6),4,2);
    }
    IEnumerator FullBoardBlast()
    {
        ContextUnits();Formation(3,0);Tile(2,1,1);Tile(2,2,1);Tile(6,1,3);Tile(6,2,3);
        Explain("Full Board Blast\nEvery settled unit is targeted");yield return Wait(.7f);
        var warnings=new List<Image>();
        foreach(var unit in units)
        {
            var warning=Image("Native full-board warning",effects,art.fullBoardWarning,new Color(1,1,1,.65f),Position(unit.x,unit.y),Vector2.one*Cell);
            warning.preserveAspect=true;warnings.Add(warning);
        }
        yield return Tween(1.4f,p=>{foreach(var warning in warnings)warning.enabled=Mathf.FloorToInt(p*1.4f/.16f)%2==0;});
        foreach(var warning in warnings)Dispose(warning.gameObject);
        foreach(var unit in units)Hit(unit,.8f,FloatingDamageText.DamageKind.BossAbility);
        Explain("All settled units take damage\nNo safe row or column");yield return Wait(1.5f);
    }
    IEnumerator Invulnerability()
    {
        var row=new List<Unit>();foreach(int x in new[]{0,1,5,6,7})row.Add(Tile(x,0,x%4));
        var left=Image("Invulnerable shield left",effects,art.invulnerabilityShield,Color.white,new Vector2(-280,216),new Vector2(35,45));
        var right=Image("Invulnerable shield right",effects,art.invulnerabilityShield,Color.white,new Vector2(90,216),new Vector2(35,45));
        left.preserveAspect=right.preserveAspect=true;
        var fill=castleHealth.fillRect.GetComponent<Image>();var normal=fill.color;fill.color=new Color(.75f,.75f,.75f);
        Explain("Invulnerable\nGray health gauge and shields\nThe castle takes no damage");
        var shape=Formation(3,6);yield return Wait(.7f);yield return Fall(shape,6,1.8f);
        for(int i=0;i<3;i++)row.Add(shape[i]);yield return ClearRow(row,3);
        yield return Projectile(Position(3,0),new Vector2(-95,214),art.monsters[0]);
        counter.text=TetrabeastsLocalization.LocalizeFormat("Blocked!\n{0} / {1}", 1000, 1000);
        yield return Move(shape[3],3,0,.4f,true);yield return Wait(1.3f);
        left.gameObject.SetActive(false);right.gameObject.SetActive(false);fill.color=normal;
        Explain("Invulnerability expires\nShields disappear\nThe castle can take damage again");yield return Wait(1);
    }
    IEnumerator RowBlast()
    {
        ContextUnits();
        for(int x=2;x<=4;x++)for(int y=0;y<8-x;y++)Tile(x,y,(x+y)%4);
        Explain("Row Blast targets\nthe top three rows\ncontaining your units");yield return Wait(.7f);
        var warnings=new List<Image>();
        for(int y=3;y<=5;y++)for(int x=0;x<Columns;x++)
        {
            var warning=Image("Native row-blast warning",effects,art.rowBlastWarning,new Color(1,1,1,.65f),Position(x,y),Vector2.one*Cell);
            warning.preserveAspect=true;warnings.Add(warning);
        }
        yield return Tween(1.4f,p=>{foreach(var warning in warnings)warning.enabled=Mathf.FloorToInt(p*1.4f/.16f)%2==0;});
        foreach(var warning in warnings)Dispose(warning.gameObject);
        foreach(var unit in units)if(unit.y>=3&&unit.y<=5)Hit(unit,.65f,FloatingDamageText.DamageKind.BossAbility);
        Explain("Marked units take damage together\nUnits in lower rows are unharmed");yield return Wait(1);
    }
    IEnumerator PlayScenario()
    {
        switch(scenario)
        {
            case HelpDemoKind.Movement:case HelpDemoKind.Rotation:case HelpDemoKind.QuickDrop:case HelpDemoKind.LandingHint:case HelpDemoKind.Pause:yield return Controls();break;
            case HelpDemoKind.Bomb:case HelpDemoKind.LightningBolt:case HelpDemoKind.Death:case HelpDemoKind.Earthquake:yield return Specials();break;
            case HelpDemoKind.Poison:yield return FloorDamage(Board.FloorEffectType.Poison);break;
            case HelpDemoKind.Fire:yield return FloorDamage(Board.FloorEffectType.Burn);break;
            case HelpDemoKind.LightningFloor:yield return FloorDamage(Board.FloorEffectType.Lightning);break;
            case HelpDemoKind.Spike:case HelpDemoKind.SpawnTraps:case HelpDemoKind.SpawnFloorEffects:case HelpDemoKind.LightningStrike:yield return Floors();break;
            case HelpDemoKind.SpawnObstacles:case HelpDemoKind.Stone:case HelpDemoKind.Explosive:case HelpDemoKind.MagicExplosive:case HelpDemoKind.MagicPylon:case HelpDemoKind.MagicShield:yield return Obstacles();break;
            case HelpDemoKind.TankUnits:case HelpDemoKind.EnemyAttack:case HelpDemoKind.UnitDeath:case HelpDemoKind.UnitReserve:case HelpDemoKind.LossReserve:yield return Damage();break;
            case HelpDemoKind.Teleport:case HelpDemoKind.ZipPad:case HelpDemoKind.BossTeleport:case HelpDemoKind.BossZipPad:yield return Transport();break;
            case HelpDemoKind.Healing:yield return Healing();break;
            case HelpDemoKind.SpecialSiphon:yield return Siphon();break;
            case HelpDemoKind.RowBlast:yield return RowBlast();break;
            case HelpDemoKind.ForcedDuplication:yield return DuplicatePieces();break;
            case HelpDemoKind.IncreasedGravity:yield return GravityBoost();break;
            case HelpDemoKind.FullBoardBlast:yield return FullBoardBlast();break;
            case HelpDemoKind.Invulnerable:yield return Invulnerability();break;
            case HelpDemoKind.LossStack:yield return TopOut();break;
            default:yield return RowAttack();break;
        }
    }
}
