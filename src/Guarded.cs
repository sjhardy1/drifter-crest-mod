using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker;

namespace DrifterCrest;

/// <summary>
/// Keeps an error from leaving the game stuck. Other mods hook much of what this mod calls, such
/// as Hornet's animations and crest changes, and an exception from one of their hooks lands in
/// this mod's code. Where that could leave Hornet without control, or a vanilla state machine
/// half-run, the error is logged and the game carries on as if the feature had finished.
/// </summary>
internal static class Guarded
{
    /// <summary>Runs <paramref name="action"/>, logging what it throws instead.</summary>
    /// <returns>Whether it ran without an error.</returns>
    internal static bool Run(Action action, string what)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Error while {what}: {e}");
            return false;
        }
    }

    /// <summary>
    /// Runs a coroutine, and the coroutines it yields, as one, stopping at the first error and
    /// handing it to <paramref name="onError"/>. Unity would otherwise stop the coroutine there
    /// without telling whatever was waiting for it.
    /// </summary>
    /// <param name="onStep">Called each time the coroutine moves on, to show that it's alive.</param>
    internal static IEnumerator Routine(IEnumerator routine, Action<Exception> onError, Action? onStep = null)
    {
        Stack<IEnumerator> running = new();
        running.Push(routine);
        while (running.Count > 0)
        {
            IEnumerator top = running.Peek();
            object? current;
            try
            {
                onStep?.Invoke();
                if (!top.MoveNext())
                {
                    running.Pop();
                    continue;
                }
                current = top.Current;
            }
            catch (Exception e)
            {
                onError(e);
                yield break;
            }
            if (current is IEnumerator nested)
                running.Push(nested);
            else
                yield return current;
        }
    }

    /// <summary>
    /// Applies the patches one class at a time, so that one that can't be applied, after a game
    /// update or because of another mod, only loses its own feature instead of every patch after it.
    /// </summary>
    internal static void PatchAll(Harmony harmony, Assembly assembly)
    {
        foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            Run(() => harmony.CreateClassProcessor(type).Patch(), $"patching the game for {type.FullName}");
    }
}

/// <summary>
/// A move or sequence that runs as a state of a state machine, mostly Hornet's own. An error in
/// it, from this mod or from another mod's hook, ends it as if it had finished: the state machine
/// moves on and gives Hornet control back as usual, instead of staying in the state forever.
/// </summary>
internal abstract class GuardedAction : FsmStateAction
{
    private bool _failed;

    public sealed override void OnEnter()
    {
        _failed = false;
        try
        {
            Begin();
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    public sealed override void OnUpdate()
    {
        if (_failed)
            return;
        try
        {
            Step();
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    public sealed override void OnExit() => Guarded.Run(End, $"ending {GetType().Name}");

    protected abstract void Begin();

    protected virtual void Step()
    {
    }

    /// <summary>Also runs when the action has failed, to put things back.</summary>
    protected virtual void End()
    {
    }

    /// <summary>Logs the error and leaves the state.</summary>
    protected void Fail(Exception e)
    {
        if (_failed)
            return;
        _failed = true;
        DrifterCrestPlugin.Log.LogError($"{GetType().Name} stopped early because of an error: {e}");
        if (!Guarded.Run(() => Fsm.Event(FsmEvent.Finished), $"leaving {GetType().Name}'s state"))
            Rescue();
    }

    /// <summary>The last resort, if the state machine couldn't move on either.</summary>
    private static void Rescue()
    {
        HeroController hc = HeroController.instance;
        if (!hc)
            return;
        Guarded.Run(() => hc.AffectedByGravity(true), "restoring Hornet's gravity");
        Guarded.Run(hc.StartAnimationControl, "giving Hornet's animations back");
        Guarded.Run(hc.RegainControl, "giving Hornet control back");
    }
}
