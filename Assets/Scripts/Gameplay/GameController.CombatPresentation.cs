using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    internal LightningStrikeOverlay[] lightningOverlays;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal int LastLightningFrame = -1;
    public int DiagnosticActiveProjectileCount => _snapshotProjectiles.Count;
    public int DiagnosticBoardVisualCount => gameBoard && gameBoard.gridRoot ? gameBoard.gridRoot.childCount : 0;
#endif
    IEnumerator PrewarmCombatPresentation()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!GetComponent<GameplayFrameDiagnostics>()) gameObject.AddComponent<GameplayFrameDiagnostics>();
#endif
        if (!gameBoard) yield break;
        // Load strike art/audio under the loading screen, not on the first impact.
        yield return LightningStrikeAssets.Preload();
        yield return LightningStrikeOverlay.Prewarm(this);
        var root = projectileRoot ? projectileRoot : gameBoard ? gameBoard.gridRoot : null;
        if (!root) yield break;
        // A dedicated projectile root can rebuild without rebuilding the static HUD.
        // Do not add a canvas to the board grid: its tiles and overlays share ordering.
        if (root != gameBoard.gridRoot && root.parent && !root.GetComponent<Canvas>())
            root.gameObject.AddComponent<Canvas>();
        var held = new List<RectTransform>();
        try
        {
            int count = Mathf.Clamp(gameBoard.width * 2, 8, 32);
            for (int kind = 0; kind < 2; kind++)
            {
                string key = kind == 0 ? "CastleDownshot" : "AttackProjectile";
                for (int i = 0; i < count; i++)
                {
                    var rt = GetRuntimeVfxRoot(key, key, root, withImage: kind == 0);
                    if (!rt) continue;
                    if (kind == 1)
                    {
                        GetRuntimeVfxChildImage(rt, "Img");
                        GetRuntimeVfxChildImage(rt, "Top");
                        GetRuntimeVfxChildImage(rt, "Bot");
                    }
                    rt.gameObject.SetActive(false);
                    held.Add(rt);
                    if (i % 4 == 3) yield return null;
                }
                foreach (var rt in held) ReleaseRuntimeVfxRoot(rt, key);
                held.Clear();
            }
        }
        finally
        {
            // These are only unclaimed warmup objects if loading is cancelled.
            foreach (var rt in held) if (rt) Destroy(rt.gameObject);
        }
        if (battleLog) yield return battleLog.Prewarm();
    }
}
