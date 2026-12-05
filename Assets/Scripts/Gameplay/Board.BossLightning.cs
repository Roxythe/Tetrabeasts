using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class Board
{
    readonly Dictionary<Vector2Int, FloorEffectState> bossLightningEffects = new();
    readonly Dictionary<Vector2Int, Image> bossLightningBorders = new();
    readonly List<Vector2Int> bossLightningKeys = new();
    RectTransform lightningFloorLayer;

    RectTransform LightningFloorLayer()
    {
        if (!lightningFloorLayer && overlayRoot)
        {
            lightningFloorLayer = new GameObject("Lightning floor layer", typeof(RectTransform)).GetComponent<RectTransform>();
            lightningFloorLayer.SetParent(overlayRoot, false);
            lightningFloorLayer.anchorMin = Vector2.zero; lightningFloorLayer.anchorMax = Vector2.one;
            lightningFloorLayer.offsetMin = lightningFloorLayer.offsetMax = Vector2.zero;
        }
        return lightningFloorLayer;
    }

    void OrderFloorBorder(Image border, FloorEffectType kind)
    {
        if (kind == FloorEffectType.Lightning)
        {
            var layer = LightningFloorLayer();
            if (layer && border.transform.parent != layer) border.transform.SetParent(layer, false);
        }
        else if (lightningFloorLayer && border.transform.GetSiblingIndex() > lightningFloorLayer.GetSiblingIndex())
            border.transform.SetSiblingIndex(lightningFloorLayer.GetSiblingIndex());
    }

    public bool AddBossLightning(Vector2Int cell, float damage, float interval, int ticks)
    {
        if (!InBounds(cell) || IsCraterCell(cell)) return false;
        bossLightningEffects[cell] = FloorEffectState.Lightning(damage, interval, ticks);
        EnsureBorderOverlay(cell, lightningBorderSprite, bossLightningBorders);
        return true;
    }
    void ClearBossLightning(Vector2Int cell)
    {
        bossLightningEffects.Remove(cell);
        if (bossLightningBorders.TryGetValue(cell, out var visual) && visual)
        {
            if (Application.isPlaying) Destroy(visual.gameObject); else DestroyImmediate(visual.gameObject);
        }
        bossLightningBorders.Remove(cell);
    }
    void TickBossLightning(float now)
    {
        bossLightningKeys.Clear(); bossLightningKeys.AddRange(bossLightningEffects.Keys);
        foreach (var cell in bossLightningKeys)
        {
            if (!bossLightningEffects.TryGetValue(cell, out var effect)) continue;
            if (now < effect.nextTickTime) continue;
            TryDamageMonsterFromFloorEffect(cell, FloorEffectType.Lightning, effect.damage);
            if (effect.ticksRemaining > 0) effect.ticksRemaining--;
            if (effect.ticksRemaining == 0) { ClearBossLightning(cell); continue; }
            effect.nextTickTime = now + effect.interval;
            bossLightningEffects[cell] = effect;
        }
    }
    void ClearAllBossLightning()
    {
        foreach (var cell in new List<Vector2Int>(bossLightningEffects.Keys)) ClearBossLightning(cell);
    }
}
