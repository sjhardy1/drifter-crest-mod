using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrifterCrest;

/// <summary>A room that things are taken out of, since the game doesn't have them anywhere else.</summary>
internal sealed class SceneDonor(string sceneName)
{
    /// <summary>Keeps textures and sounds loaded without the room they came from.</summary>
    private AsyncOperationHandle<SceneInstance>? _assets;

    /// <summary>Logs and gives up on failure, without having called <paramref name="take"/>.</summary>
    /// <param name="take">
    /// Runs after everything in the room has woken up, but before it has started. It has to pass
    /// what it wants to keep to <see cref="Keep"/>. The rest is removed straight away, before any
    /// of it starts, can touch Hornet or gets written to the save file.
    /// </param>
    internal IEnumerator Load(Action<Scene> take)
    {
        Release();
        AsyncOperationHandle<SceneInstance> load = Addressables.LoadSceneAsync(
            $"Scenes/{sceneName}", LoadSceneMode.Additive, activateOnLoad: false);
        yield return load;
        if (load.Status != AsyncOperationStatus.Succeeded)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't load {sceneName}: {load.OperationException}");
            yield break;
        }

        // Unloading the room lets go of it once, and Release does so again.
        Addressables.ResourceManager.Acquire(load);
        _assets = load;

        SceneManager.sceneLoaded += OnLoaded;
        yield return load.Result.ActivateAsync();
        SceneManager.sceneLoaded -= OnLoaded;

        // What the rest of the room had prepared to spawn, like the game does when leaving one.
        PersonalObjectPool.PreUnloadingScene(sceneName);
        PersonalObjectPool.UnloadingScene(sceneName);
        yield return SceneManager.UnloadSceneAsync(load.Result.Scene);

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName)
                return;
            try
            {
                take(scene);
            }
            catch (Exception e)
            {
                DrifterCrestPlugin.Log.LogError($"Couldn't take what's needed from {sceneName}: {e}");
            }
            foreach (GameObject root in scene.GetRootGameObjects())
                Object.DestroyImmediate(root);
        }
    }

    /// <summary>Puts it aside, inactive, until it's moved to where it's needed.</summary>
    internal static void Keep(GameObject taken)
    {
        taken.SetActive(false);
        taken.transform.SetParent(null);
        Object.DontDestroyOnLoad(taken);
        AssignPools(taken);
    }

    internal static void Move(GameObject taken, Scene scene)
    {
        SceneManager.MoveGameObjectToScene(taken, scene);
        AssignPools(taken);
    }

    /// <summary>The game cleans up what things have spawned along with the room they're from.</summary>
    private static void AssignPools(GameObject taken)
    {
        foreach (PersonalObjectPool pool in taken.GetComponentsInChildren<PersonalObjectPool>(includeInactive: true))
            pool.sceneName = taken.scene.name;
    }

    /// <summary>For when nothing that was taken from the room is around anymore.</summary>
    internal void Release()
    {
        if (_assets is { } assets && assets.IsValid())
            Addressables.Release(assets);
        _assets = null;
    }
}
