using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// After binding with the evolved crest (see <see cref="CrestEvolution"/>), the next silk skill
/// within a few seconds costs no silk and has a bigger hitbox.
/// </summary>
/// <remarks>
/// Every silk skill reads its cost from <see cref="PlayerData.SilkSkillCost"/>, so that's what
/// becomes free. Rune Rage and Pale Nails spawn their damage from pooled objects, so only their
/// cost changes.
/// </remarks>
internal sealed class WindBlessing : MonoBehaviour
{
    /// <summary>
    /// The objects under the hero that make up the silk skills: what deals their damage and what
    /// they look like. Sharpdart's look is mostly Hornet herself, so only its burst grows.
    /// </summary>
    private static readonly string[] SkillParts =
    [
        "Special Attacks/Needle Throw",
        "Special Attacks/Silk Charge Damager", "Special Attacks/Silk Charge DashBurst",
        "Special Attacks/Sphere Ball", "Special Attacks/Sphere Flash",
        "Special Attacks/ParryDash Dmg", "Special Attacks/Parry Thread", "Special Attacks/Parry DashBurst",
        "Special Attacks/Parry Thread Zap", "Special Attacks/Parry Stance Flash", "Special Attacks/Parry Clash Effect",
    ];

    /// <summary>The longest a skill keeps its bigger size, in case its parts never turn off.</summary>
    private const float EnlargedTime = 6f;

    private static WindBlessing? _instance;

    private readonly List<Enlarged> _enlarged = [];
    private HeroController _hc = null!;
    private float _blessedUntil = -1f, _castAt = -1f, _shrinkAt = -1f, _nextStreak;

    /// <summary>Whether the blessing was active when the HUD was last told.</summary>
    private bool _hudActive;

    /// <summary>Whether a silk skill is free right now.</summary>
    internal static bool Active =>
        _instance && Time.time < _instance!._blessedUntil && DrifterCrestPlugin.IsEquipped;

    /// <summary>Starts the blessing. For the evolved crest's <c>BindCompleteEvent</c>.</summary>
    internal static void Grant()
    {
        if (!_instance || Settings.BlessingTime.Value <= 0f)
            return;
        WindBlessing self = _instance!;
        self._blessedUntil = Time.time + Settings.BlessingTime.Value;
        Vector2 centre = self._hc.transform.position;
        WindSprites.Play(WindSprites.Kind.Ring, centre, 0f, 2.5f, 1.8f, 0.4f);
        WindSprites.Play(WindSprites.Kind.Puff, centre, 0f, 2.4f, 1.5f, 0.35f);
        WindSwirl.Play(centre, 1.4f, 12, 12f, 1, lifetime: 0.4f, follow: self._hc.transform);
        WindSounds.Play(Settings.BlessingSound, 0.7f, pitch: 0.9f);
    }

    private void Awake()
    {
        _instance = this;
        _hc = GetComponent<HeroController>();
    }

    private void OnDestroy()
    {
        Shrink();
        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        if (_shrinkAt >= 0f)
        {
            if (Time.time >= _shrinkAt)
                Shrink();
            else
                ShrinkFinished();
        }
        if (Active != _hudActive)
            RefreshHud();
        if (!Active || Time.time < _nextStreak)
            return;
        // A breeze circling Hornet while the skill is free.
        _nextStreak = Time.time + 0.12f;
        WindSwirl.Play(_hc.transform.position, 1.1f, 1, 9f, 1, 0.7f, lifetime: 0.35f, follow: _hc.transform);
    }

    /// <summary>
    /// The HUD greys out silk skills that cost more silk than Hornet has, but only checks when her
    /// silk changes. This has it check again whenever the blessing starts or ends, and gives the
    /// skills their breeze.
    /// </summary>
    private void RefreshHud()
    {
        _hudActive = Active;
        if (_hudActive)
            HudBreeze.AddToHud();
        foreach (ToolHudIcon icon in FindObjectsByType<ToolHudIcon>(FindObjectsSortMode.None))
        {
            if (icon.CurrentTool && icon.CurrentTool.Type == ToolItemType.Skill)
                icon.UpdateDisplayInstant();
        }
    }

    /// <summary>The hero is about to cast a skill, which is free and enlarged if it's blessed.</summary>
    private void OnCast(ToolItem skill)
    {
        Shrink();
        _castAt = Active ? Time.time : -1f;
        if (Active)
            BlessedSkills.Begin(skill);
    }

    /// <summary>The cast took its silk, so it did happen: the blessing is used up.</summary>
    private void OnTakeSilk()
    {
        if (_castAt < 0f || Time.time > _castAt + 0.5f || !Active)
            return;
        _castAt = -1f;
        _blessedUntil = -1f;
        Grow();
        Vector2 centre = _hc.transform.position;
        WindSprites.Play(WindSprites.Kind.Ring, centre, 0f, 2f, 2.2f, 0.3f);
        WindFx.Burst(centre, 12, 14f);
        WindSounds.Play(Settings.BlessingSound, 0.6f, pitch: 1.2f);
    }

    /// <summary>
    /// Makes every part of the skills bigger, the way they look as well as what they hit. Each
    /// part goes back to its size once it has turned off after being used.
    /// </summary>
    private void Grow()
    {
        float size = Settings.BlessingHitbox.Value;
        foreach (string path in SkillParts)
        {
            Transform? part = _hc.transform.Find(path);
            if (!part)
                continue;
            _enlarged.Add(new Enlarged(part!));
            part!.localScale = Vector3.Scale(part.localScale, new Vector3(size, size, 1f));
        }
        _shrinkAt = Time.time + EnlargedTime;
    }

    private void Shrink()
    {
        foreach (Enlarged enlarged in _enlarged)
            enlarged.Restore();
        _enlarged.Clear();
        _shrinkAt = -1f;
    }

    /// <summary>Puts back the parts that have finished.</summary>
    private void ShrinkFinished()
    {
        for (int i = _enlarged.Count - 1; i >= 0; i--)
        {
            if (_enlarged[i].Finished)
            {
                _enlarged[i].Restore();
                _enlarged.RemoveAt(i);
            }
        }
        if (_enlarged.Count == 0)
            _shrinkAt = -1f;
    }

    /// <summary>A part made bigger, and how to put it back.</summary>
    private sealed class Enlarged(Transform part)
    {
        private readonly Vector3 _scale = part.localScale;
        private bool _wasActive = part.gameObject.activeInHierarchy;

        /// <summary>Whether it has been used and has turned off again.</summary>
        internal bool Finished
        {
            get
            {
                if (!part)
                    return true;
                bool active = part.gameObject.activeInHierarchy;
                bool finished = _wasActive && !active;
                _wasActive |= active;
                return finished;
            }
        }

        internal void Restore()
        {
            if (part)
                part.localScale = _scale;
        }
    }

    [HarmonyPatch(typeof(PlayerData), nameof(PlayerData.SilkSkillCost), MethodType.Getter)]
    private static class SilkSkillCostPatch
    {
        private static void Postfix(ref int __result)
        {
            if (Active)
                __result = 0;
        }
    }

    [HarmonyPatch(typeof(HeroController), nameof(HeroController.ThrowTool))]
    private static class ThrowToolPatch
    {
        private static void Prefix(HeroController __instance)
        {
            ToolItem? tool = __instance.willThrowTool;
            if (_instance && tool && tool!.Type == ToolItemType.Skill)
                _instance!.OnCast(tool!);
        }
    }

    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeSilk), typeof(int), typeof(SilkSpool.SilkTakeSource))]
    private static class TakeSilkPatch
    {
        private static void Prefix()
        {
            if (_instance)
                _instance!.OnTakeSilk();
        }
    }
}
