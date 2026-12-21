using System;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Silksong.FsmUtil;
using UnityEngine.SceneManagement;

namespace DrifterCrest;

/// <summary>
/// The Seamstress has something to say about the Drifter crest, the first time Hornet talks to
/// her after taking it. She promises to share her memories of a Drifter as Hornet grows
/// stronger, and later gives her a memory locket for each of the crest's locked slots: after
/// Widow, once the Citadel has woken, and after Lace in the Cradle. The second one evolves the
/// crest, which happens there and then.
/// </summary>
internal static class SeamstressTalk
{
    internal const string SceneName = "Bone_East_Umbrella";
    private const string NpcName = "Seamstress";
    private const string FsmName = "Dialogue";

    /// <summary>Where she decides what to say, once she's met Hornet.</summary>
    private const string ChoiceState = "First Talk?";

    /// <summary>One of her other one-off talks, which these are made from.</summary>
    private const string TemplateState = "Badge";

    /// <summary>How her talks end, which the ones that give a locket are made from.</summary>
    private const string EndState = "Talk End 2";
    private const string LocketEndState = "Drifter Locket";
    private const string EvolveState = "Drifter Evolve";
    private const string EvolveEvent = "DRIFTER EVOLVE";

    /// <param name="id">Saved with the rest of the save file once heard, like the game's own.</param>
    private sealed class Talk(string id, string textKey, Func<PlayerData, bool> isDue, bool givesLocket)
    {
        internal readonly string Id = id;
        internal readonly string TextKey = textKey;
        internal readonly Func<PlayerData, bool> IsDue = isDue;
        internal readonly bool GivesLocket = givesLocket;

        internal string State => "Drifter " + Id;
        internal string Event => "DRIFTER " + Id.ToUpperInvariant();
        internal bool IsHeard => SceneData.instance.PersistentBools.GetValueOrDefault(SceneName, Id);
    }

    private static readonly Talk Promise = new("Drifter Crest Talk", "SEAMSTRESS_DRIFTER_CREST",
        _ => DrifterCrestPlugin.Crest.ToolCrest is { } crest && crest && crest.IsUnlocked, givesLocket: false);

    /// <summary>In the order she says them, at most one each time Hornet talks to her.</summary>
    private static readonly Talk[] Talks =
    [
        Promise,
        new("Drifter Locket Widow", "SEAMSTRESS_DRIFTER_WIDOW",
            save => Promise.IsHeard && save.spinnerDefeated, givesLocket: true),
        new("Drifter Locket Citadel", "SEAMSTRESS_DRIFTER_CITADEL",
            save => Promise.IsHeard && save.citadelWoken, givesLocket: true),
        new("Drifter Locket Cradle", "SEAMSTRESS_DRIFTER_CRADLE",
            save => Promise.IsHeard && save.defeatedLaceTower, givesLocket: true),
    ];

    internal static void Init()
    {
        SceneEvents.Loaded += OnSceneLoaded;
        SceneEvents.Unloaded += OnSceneUnloaded;
    }

    /// <summary>Whether what she says next gives the locket that evolves the crest.</summary>
    internal static bool WillEvolve
    {
        get
        {
            PlayerData save = PlayerData.instance;
            return save.MetSeamstress && !CrestEvolution.IsEvolved
                && Talks.FirstOrDefault(talk => !talk.IsHeard && talk.IsDue(save)) is { GivesLocket: true }
                && LocketsGiven + 1 >= CrestEvolution.LocketsToEvolve;
        }
    }

    /// <summary>The memory lockets that she's given in this save file.</summary>
    internal static int LocketsGiven => SceneData.instance is { } scenes
        ? Talks.Count(talk => talk.GivesLocket && scenes.PersistentBools.GetValueOrDefault(SceneName, talk.Id))
        : 0;

    /// <summary>
    /// For when the crest is taken away again, to hear it all again. Takes back the lockets that
    /// she's given, so that they aren't given twice.
    /// </summary>
    internal static void Forget()
    {
        if (SceneData.instance is not { } scenes)
            return;
        int given = LocketsGiven;
        foreach (Talk talk in Talks)
            scenes.PersistentBools.Remove(SceneName, talk.Id);
        if (given == 0)
            return;

        PlayerData save = PlayerData.instance;
        CollectableItemsData.Data lockets = save.Collectables.GetData(CrestReset.LocketName);
        lockets.Amount = Math.Max(0, lockets.Amount - given);
        save.Collectables.SetData(CrestReset.LocketName, lockets);
        DrifterCrestPlugin.Log.LogInfo($"Took back the {given} memory lockets that the Seamstress gave.");
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName)
            return;
        try
        {
            PlayMakerFSM? fsm = Chapel.InScene<PlayMakerFSM>(scene)
                .FirstOrDefault(fsm => fsm.name == NpcName && fsm.FsmName == FsmName);
            if (fsm)
                AddTalks(fsm!);
            else
                DrifterCrestPlugin.Log.LogWarning("Couldn't find the Seamstress.");
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't give the Seamstress her talks about the crest: {e}");
        }
    }

    /// <summary>Eva's message isn't needed outside of here.</summary>
    private static void OnSceneUnloaded(Scene scene)
    {
        if (scene.name == SceneName)
            EvolveScreen.Release();
    }

    private static void AddTalks(PlayMakerFSM fsm)
    {
        if (fsm.GetState(LocketEndState) != null)
            return;
        fsm.MustGetState(TemplateState);
        fsm.MustGetState(ChoiceState);
        fsm.MustGetState(EndState);

        // Ends the talk as usual, then hands over the locket.
        fsm.CopyState(EndState, LocketEndState);
        fsm.AddMethod(LocketEndState, _ => GiveLocket());

        // Or, if it evolves the crest, the same as Eva: the talk closes but Hornet doesn't get
        // control back yet, and the crest evolves before the talk ends as usual.
        FsmState evolve = fsm.AddState(EvolveState);
        evolve.AddAction(new EndDialogue
        {
            ReturnControl = false,
            ReturnHUD = false,
            Target = new FsmOwnerDefault(),
            UseChildren = false,
        });
        evolve.AddMethod(_ => GiveLocket());
        evolve.AddAction(new EvolveSequence());
        evolve.AddTransition("FINISHED", EndState);
        fsm.InsertMethod(LocketEndState, 0, action =>
        {
            // If that can't be told, the talk ends as usual and the crest evolves at the next load.
            bool due = false;
            Guarded.Run(() => due = CrestEvolution.IsDue, "checking whether the crest evolves");
            if (due)
                action.Fsm.Event(FsmEvent.GetFsmEvent(EvolveEvent));
        });
        fsm.AddTransition(LocketEndState, EvolveEvent, EvolveState);

        foreach (Talk talk in Talks)
        {
            // The same as her talk about the badge, but with these words, and without remembering
            // that one as heard.
            FsmState state = fsm.CopyState(TemplateState, talk.State);
            state.RemoveActionsOfType<SetPlayerDataBool>();
            RunDialogue dialogue = state.Actions.OfType<RunDialogue>().Single();
            dialogue.Sheet = new FsmString { Value = $"Mods.{DrifterCrestPlugin.Id}" };
            dialogue.Key = new FsmString { Value = talk.TextKey };
            if (talk.GivesLocket)
                fsm.ChangeTransition(talk.State, "CONVO_END", LocketEndState);
            fsm.AddTransition(ChoiceState, talk.Event, talk.State);
        }

        // Before anything else she'd say, but after first meeting her.
        // If that goes wrong, she says what she would have instead.
        fsm.InsertMethod(ChoiceState, 0, action =>
        {
            Talk? due = null;
            Guarded.Run(() => due = ChooseTalk(), "choosing what the Seamstress says");
            if (due != null)
                action.Fsm.Event(FsmEvent.GetFsmEvent(due.Event));
        });
    }

    /// <summary>The talk that she has to have next, remembered as heard, if there is one.</summary>
    private static Talk? ChooseTalk()
    {
        PlayerData save = PlayerData.instance;
        if (!save.MetSeamstress || Talks.FirstOrDefault(talk => !talk.IsHeard && talk.IsDue(save)) is not { } due)
            return null;
        SceneData.instance.PersistentBools.SetValue(new PersistentItemData<bool>
        {
            SceneName = SceneName,
            ID = due.Id,
            Value = true,
        });
        return due;
    }

    private static void GiveLocket() => Guarded.Run(GiveLocketNow, "giving a memory locket");

    private static void GiveLocketNow()
    {
        if (CollectableItemManager.GetItemByName(CrestReset.LocketName) is { } locket && locket)
            locket.Get(1, showPopup: true);
        else
            DrifterCrestPlugin.Log.LogError("Couldn't find the memory locket to give.");
    }
}
