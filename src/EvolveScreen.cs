using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Needleforge.Data;
using Silksong.FsmUtil;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DrifterCrest;

/// <summary>
/// The message Eva's upgrades show on the black screen: the old crest glows white and becomes
/// the new one, with its name and what's new. The game only has it in Eva's room, along with
/// her sounds for the upgrade, so that room is loaded for them while the crest might evolve.
/// </summary>
internal static class EvolveScreen
{
    private const string DonorScene = "Weave_10";
    private const string PrefabName = "UI Msg Crest Evolve";

    /// <summary>What the message is told to show: the Hunter crest's first evolution.</summary>
    private const string Item = "Hunter Combo 1";
    private const string ItemState = "Set H Combo 1";
    private const string IconVariable = "Combo 1 Evolve";

    /// <summary>
    /// This crest is taller than the Hunter crest, so the text moves down as far as the game moves
    /// it for the Seafarer crest, which it keeps in this variable.
    /// </summary>
    private const string TextOffsetVariable = "Seafarer Text Offset Y";

    private static readonly string[] TextVariables = ["Fleur", "Item Name", "Item Name Prefix", "Msg 1", "Stop"];

    /// <summary>Longest to wait for the message to be closed, in case something goes wrong with it.</summary>
    private const float MaxShowTime = 120f;

    private static readonly SceneDonor Donor = new(DonorScene);
    private static GameObject? _prefab;
    private static bool _loading;

    internal static bool IsLoaded => _prefab;

    /// <summary>Logs and gives up on failure: the crest evolves without the message.</summary>
    internal static IEnumerator Load()
    {
        if (_loading)
        {
            while (_loading)
                yield return null;
            yield break;
        }
        if (IsLoaded)
            yield break;
        _loading = true;
        yield return Donor.Load(Take);
        _loading = false;
        if (!_prefab)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't find the {PrefabName} message.");
            Donor.Release();
        }
    }

    /// <summary>Eva's room references the message, so it's loaded along with the room.</summary>
    private static void Take(Scene scene) =>
        _prefab = Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go && go.name == PrefabName && !go.scene.IsValid());

    /// <summary>For when the crest has evolved, or Hornet has left without it doing so.</summary>
    internal static void Release()
    {
        if (_loading)
            return;
        _prefab = null;
        Donor.Release();
    }

    /// <summary>Shows the message, and waits for it to be closed.</summary>
    internal static IEnumerator Show(CrestData plain, CrestData evolved)
    {
        if (!_prefab)
            yield break;
        GameObject msg;
        try
        {
            msg = Object.Instantiate(_prefab!, Vector3.zero, Quaternion.identity);
            Setup(msg, plain, evolved);
        }
        catch (System.Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't show the crest evolving: {e}");
            yield break;
        }

        // It turns itself off once it's been closed.
        for (float timer = 0f; msg && msg.activeSelf && timer < MaxShowTime; timer += Time.unscaledDeltaTime)
            yield return null;
        if (msg)
            Object.Destroy(msg);
    }

    private static void Setup(GameObject msg, CrestData plain, CrestData evolved)
    {
        PlayMakerFSM fsm = msg.GetComponents<PlayMakerFSM>().First(fsm => fsm.FsmName == "Msg Control");
        fsm.FsmVariables.GetFsmString("Item").Value = Item;

        // This crest's name and what's new, after the game's "Evolved the Crest of".
        GetLanguageString[] texts = fsm.MustGetState(ItemState).Actions.OfType<GetLanguageString>().ToArray();
        SetText(texts[0], "CREST_NAME");
        SetText(texts[1], "EVOLVE_DESC");

        // The Hunter crest's pictures, as the animation changes them, become this crest's.
        GameObject icon = fsm.FsmVariables.GetFsmGameObject(IconVariable).Value;
        float offset = fsm.FsmVariables.FindFsmFloat(TextOffsetVariable)?.Value ?? -1.2f;
        foreach (string name in TextVariables)
        {
            if (fsm.FsmVariables.GetFsmGameObject(name)?.Value is { } text && text)
                text.transform.position += new Vector3(0f, offset);
        }
        foreach (SpriteRenderer renderer in icon.GetComponentsInChildren<SpriteRenderer>(includeInactive: true))
        {
            if (renderer.name == "Crest")
                renderer.gameObject.AddComponent<EvolveIconSwap>().Setup(plain.RealSprite!, evolved.RealSprite!);
            else if (renderer.name == "Crest_Glow")
                renderer.gameObject.AddComponent<EvolveIconSwap>().Setup(plain.CrestGlow!, evolved.CrestGlow!);
        }
    }

    private static void SetText(GetLanguageString text, string key)
    {
        text.sheetName = new FsmString { Value = $"Mods.{DrifterCrestPlugin.Id}" };
        text.convName = new FsmString { Value = key };
    }
}

/// <summary>
/// Puts this crest's pictures in place of the Hunter crest's, which the message's animation
/// sets. The first one it shows is the crest before evolving, and any other is after.
/// </summary>
internal sealed class EvolveIconSwap : MonoBehaviour
{
    private SpriteRenderer _renderer = null!;
    private Sprite _before = null!, _after = null!;
    private Sprite? _first;
    private Vector3 _scale;

    internal void Setup(Sprite before, Sprite after)
    {
        _renderer = GetComponent<SpriteRenderer>();
        _before = before;
        _after = after;
        _scale = transform.localScale;
    }

    /// <summary>After the animation has set its picture for this frame.</summary>
    private void LateUpdate()
    {
        Sprite shown = _renderer.sprite;
        if (!shown || shown == _before || shown == _after)
            return;
        if (!_first)
            _first = shown;
        Sprite mine = shown == _first ? _before : _after;
        _renderer.sprite = mine;
        // As tall as the picture it replaces.
        float height = mine.bounds.size.y;
        transform.localScale = height > 0f ? _scale * (shown.bounds.size.y / height) : _scale;
    }
}
