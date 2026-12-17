using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TeamCherry.Localization;
using TeamCherry.SharedUtils;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Events;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrifterCrest;

/// <summary>
/// The Chapel of the Drifter, where the crest is found: a small cave with the altar, behind a
/// door in the highest room of the Far Fields' Bone_East_14, which shuts for good once the crest
/// has been taken. It's a copy of the cave that Shakra sits in, which the game treats as a room
/// of its own, so nothing that happens in it affects the original.
/// </summary>
internal static class Chapel
{
    /// <param name="name">What the game and save files know it as.</param>
    /// <param name="template">The room that it's a copy of.</param>
    internal sealed class Room(string name, string template)
    {
        internal readonly string Name = name;
        internal readonly string Template = template;
    }

    private static readonly Room Altar = new("Bone_East_Drifter", "Bone_East_21");

    internal const string EntranceScene = "Bone_East_14";

    /// <summary>Where Hornet wakes up after having taken the crest.</summary>
    internal const string RespawnMarkerName = "Death Respawn Marker Drifter";

    // The game looks for directions like "left" in these, so they can't contain any.
    private const string EntranceDoor = "door_drifter";

    private const string AltarExit = "left1";

    /// <summary>The floor in the middle of the doorway, on the ledge at the left of the room.</summary>
    private static readonly Vector2 EntrancePosition = new(99.5f, 63f);

    /// <summary>The floor in the middle of the room, under the light that falls into it, where the altar is.</summary>
    internal static readonly Vector2 AltarFloor = new(15.5f, 4f);

    private static readonly Vector2 RespawnPosition = new(100.8f, 64.2f);

    /// <summary>
    /// Where Hornet's cocoon goes if she dies inside, since the game wouldn't find the chapel.
    /// </summary>
    private static readonly Vector2 CocoonPosition = new(100.8f, 64.5f);
    private static readonly Vector2 EntranceSceneSize = new(140f, 80f);

    private const int InteractLayer = 13;
    private const int HazardRespawnLayer = 2;

    /// <summary>
    /// Bushes and grass in front of where the door is, and how far from Hornet they are, since
    /// some names are used more than once.
    /// </summary>
    private static readonly (string Name, float MinZ, float MaxZ)[] EntranceClutter =
    [
        ("wilds_mid_bush (92)", 0f, 1f),
        ("scorch_bone_0013_5 (36)", 0f, 1f),
        ("wilds_mid_bush (193)", -4f, -3f),
        ("wilds_grass_bush (2)", -1f, 1f),
    ];

    /// <summary>Shakra and her things, and the scenery that she leaves behind.</summary>
    private static readonly HashSet<string> AltarClutter = ["Mapper Sit NPC", "Mapper_Ring_world", "FF_death0008"];

    private static bool _isPreparing;

    /// <summary>So that failing to load something doesn't keep the chapel from loading.</summary>
    private static bool _hasPrepared;

    /// <summary>The room of the chapel that Hornet is in, if any.</summary>
    internal static Room? Current { get; private set; }

    internal static Room? Find(string? sceneName) => sceneName == Altar.Name ? Altar : null;

    internal static void Init()
    {
        SceneEvents.Loaded += OnSceneLoaded;
        SceneEvents.Unloaded += OnSceneUnloaded;
    }

    /// <returns>Whether to go on with the transition now.</returns>
    internal static bool OnTransitionStarting(GameManager gm, GameManager.SceneLoadInfo info)
    {
        gm.NextSceneWillActivate -= OnNextSceneWillActivate;
        gm.NextSceneWillActivate += OnNextSceneWillActivate;

        if (info.IsFirstLevelForPlayer)
            CrestReset.RunIfRequested();
        CrestEvolution.CatchUp();

        Room? room = Find(info.SceneName);
        if (!_hasPrepared && Preparation(info.SceneName, room, info.IsFirstLevelForPlayer) is { } preparation)
        {
            // The door has faded the screen to black by now, so the wait isn't visible.
            if (!_isPreparing)
                gm.StartCoroutine(PrepareFirst(preparation, gm, info));
            return false;
        }
        _hasPrepared = false;

        if (room != null)
            info.SceneResourceLocation = FindScene(room.Template);
        return true;
    }

    /// <summary>What has to be loaded from other rooms before going into this one, if anything.</summary>
    private static IEnumerator? Preparation(string sceneName, Room? room, bool firstLevel)
    {
        if (room != null && ChapelShrine.IsNeeded && !ChapelShrine.IsLoaded)
            return ChapelShrine.Load();
        // Loading a save file straight into her room, the crest evolving loads it then instead.
        if (sceneName == SeamstressTalk.SceneName && !firstLevel && SeamstressTalk.WillEvolve && !EvolveScreen.IsLoaded)
            return EvolveScreen.Load();
        return null;
    }

    private static IEnumerator PrepareFirst(IEnumerator preparation, GameManager gm, GameManager.SceneLoadInfo info)
    {
        _isPreparing = true;
        yield return preparation;
        _isPreparing = false;
        _hasPrepared = true;
        gm.BeginSceneTransition(info);
    }

    private static void OnNextSceneWillActivate()
    {
        GameManager gm = GameManager.instance;
        Room? next = Find(gm.LastSceneLoad?.TargetSceneName);
        if (next == Current)
            return;
        Current = next;

        // It only looks at a room's name again if it changed, which it might not have.
        gm.rawSceneName = null;
    }

    internal static IResourceLocation FindScene(string sceneName)
    {
        foreach (IResourceLocator locator in Addressables.ResourceLocators)
        {
            if (locator.Locate($"Scenes/{sceneName}", typeof(SceneInstance), out IList<IResourceLocation> scenes))
                return scenes[0];
        }
        throw new KeyNotFoundException($"{sceneName} isn't in the catalog.");
    }

    /// <summary>Runs after everything in the room has woken up, but before it has started.</summary>
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        try
        {
            if (scene.name == EntranceScene)
                SetUpEntrance(scene);
            else if (Current != null && scene.name == Current.Template)
                SetUpAltar(scene);
        }
        catch (Exception e)
        {
            DrifterCrestPlugin.Log.LogError($"Couldn't set up the Chapel of the Drifter: {e}");
        }
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        if (scene.name == Altar.Template && Current != Altar)
            ChapelShrine.Release();
    }

    private static void SetUpEntrance(Scene scene)
    {
        Remove(scene, t => EntranceClutter.Any(clutter => clutter.Name == t.name
            && t.position.z >= clutter.MinZ && t.position.z <= clutter.MaxZ)
            && Mathf.Abs(t.position.x - EntrancePosition.x) < 6f
            && t.position.y - EntrancePosition.y is > -5f and < 8f);

        GameObject respawn = new(RespawnMarkerName);
        respawn.SetActive(false);
        SceneManager.MoveGameObjectToScene(respawn, scene);
        respawn.transform.position = RespawnPosition;
        RespawnMarker marker = respawn.AddComponent<RespawnMarker>();
        marker.customFadeDuration ??= new OverrideFloat();
        marker.overrideMapZone ??= new OverrideMapZone();
        respawn.SetActive(true);

        bool isShut = ChapelShrine.IsCrestTaken;
        bool isLeaving = GameManager.instance.LastSceneLoad?.SceneLoadInfo is { } load
            && load.SceneName == EntranceScene && load.EntryGateName == EntranceDoor;

        SpriteRenderer[] stone = ChapelDecor.Add(scene, EntrancePosition, ChapelDecor.Entrance);
        DrifterCrestPlugin.Log.LogInfo(
            $"Set up the Chapel of the Drifter's entrance, {(isShut ? "shut" : "open")}, with {stone.Length} pieces.");
        // Still open as she comes out with the crest, to shut behind her.
        SpriteRenderer[] light = [];
        if (!isShut || isLeaving)
        {
            light = ChapelDecor.Add(scene, EntrancePosition, ChapelDecor.EntranceLight);
            AddDoor(scene, EntranceDoor, EntrancePosition, Altar, AltarExit, isInactive: isShut);
        }
        if (stone.Length == 0)
            return;
        ChapelGate? gate = ChapelGate.Make(stone[0], light, isShut);
        if (gate && isShut && isLeaving)
            gate!.CloseBehindHero();
    }

    /// <param name="isInactive">For when it can only be come out of.</param>
    private static void AddDoor(
        Scene scene, string name, Vector2 floor, Room target, string entryPoint, bool isInactive = false)
    {
        GameObject door = new(name) { layer = InteractLayer };
        door.SetActive(false);
        SceneManager.MoveGameObjectToScene(door, scene);
        door.transform.position = new Vector3(floor.x, floor.y + 0.7f, 0.2f);

        BoxCollider2D trigger = door.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.offset = new Vector2(0f, -0.59f);
        trigger.size = new Vector2(2.13f, 0.23f);

        GameObject respawn = new("Hazard Respawn Marker") { layer = HazardRespawnLayer };
        respawn.transform.SetParent(door.transform, worldPositionStays: false);
        respawn.transform.localPosition = new Vector3(0f, 1.2f, 0f);

        GameObject prompt = new("Prompt Marker");
        prompt.transform.SetParent(door.transform, worldPositionStays: false);
        prompt.transform.localPosition = new Vector3(0f, 4f, 0f);

        TransitionPoint transition = door.AddComponent<TransitionPoint>();
        transition.isADoor = true;
        transition.isInactive = isInactive;
        transition.alwaysEnterLeft = true;
        transition.targetScene = target.Name;
        transition.entryPoint = entryPoint;
        transition.skipSceneMapCheck = true;
        transition.respawnMarker = respawn.AddComponent<HazardRespawnMarker>();
        transition.PromptMarker = prompt.transform;
        transition.OnDoorEnter ??= new UnityEvent();

        door.SetActive(true);
        transition.InteractLabel = InteractableBase.PromptLabels.Enter;
    }

    private static void SetUpAltar(Scene scene)
    {
        Remove(scene, t => AltarClutter.Contains(t.name));

        Connect(scene, AltarExit, EntranceScene, EntranceDoor);
        AddAreaTitle(scene);
        ChapelDecor.Add(scene, AltarFloor, ChapelDecor.Room);
        ChapelLights.Darken(scene, AltarFloor);
        ChapelShrine.Place(scene);
        if (ChapelShrine.IsCrestTaken)
            ChapelLights.PutOut(scene);
    }

    private static void Connect(Scene scene, string exitName, string targetScene, string entryPoint)
    {
        TransitionPoint? exit = InScene<TransitionPoint>(scene).FirstOrDefault(point => point.name == exitName);
        if (!exit)
            return;
        exit!.targetScene = targetScene;
        exit.entryPoint = entryPoint;
        exit.skipSceneMapCheck = true;
    }

    /// <summary>Runs right after the game has saved where Hornet died.</summary>
    internal static void SendCocoonOutside()
    {
        PlayerData save = PlayerData.instance;
        if (Find(save.HeroCorpseScene) == null)
            return;
        save.HeroCorpseScene = EntranceScene;
        save.HeroCorpseMarkerGuid = null;
        save.HeroDeathScenePos = CocoonPosition;
        save.HeroDeathSceneSize = EntranceSceneSize;
    }

    /// <summary>Dying or quitting after this returns to right outside of the chapel.</summary>
    internal static void RespawnOutside() =>
        PlayerData.instance.SetBenchRespawn(RespawnMarkerName, EntranceScene, spawnType: 0, facingRight: true);

    /// <summary>The game starts over from the first room if it doesn't know the place to respawn at.</summary>
    internal static void RegisterRespawnPoint()
    {
        if (SceneTeleportMap.GetTeleportMap().TryGetValue(EntranceScene, out SceneTeleportMap.SceneInfo info)
            && !info.RespawnPoints.Contains(RespawnMarkerName))
            info.RespawnPoints.Add(RespawnMarkerName);
    }

    private static void AddAreaTitle(Scene scene)
    {
        const string vanilla = "CHAPEL_REAPER";
        const string ours = "CHAPEL_DRIFTER";
        if (!Language._currentEntrySheets.TryGetValue("Titles", out Dictionary<string, string> titles))
            return;
        titles[$"{ours}_SUPER"] = titles.TryGetValue($"{vanilla}_SUPER", out string super) ? super : "Chapel of the";
        titles[$"{ours}_MAIN"] = new LocalisedString($"Mods.{DrifterCrestPlugin.Id}", "CHAPEL_TITLE");
        titles[$"{ours}_SUB"] = "";

        GameObject title = new("Area Title Controller");
        title.SetActive(false);
        SceneManager.MoveGameObjectToScene(title, scene);
        AreaTitleController controller = title.AddComponent<AreaTitleController>();
        controller.orderedAreas =
        [
            new AreaTitleController.Area
            {
                Test = new PlayerDataTest(),
                Identifier = ours,
                IsSubArea = true,
                VisitedBool = "",
            },
        ];
        controller.displayRight = true;
        title.SetActive(true);
    }

    internal static IEnumerable<T> InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<T>(includeInactive: true)).ToArray();

    private static void Remove(Scene scene, Predicate<Transform> match)
    {
        foreach (GameObject found in FindAll(scene, match))
            Object.DestroyImmediate(found);
    }

    /// <summary>Leaves out anything whose parent already matches, since it'd be destroyed with it.</summary>
    private static List<GameObject> FindAll(Scene scene, Predicate<Transform> match)
    {
        List<GameObject> found = [];
        foreach (GameObject root in scene.GetRootGameObjects())
            Search(root.transform);
        return found;

        void Search(Transform transform)
        {
            if (match(transform))
            {
                found.Add(transform.gameObject);
                return;
            }
            foreach (Transform child in transform)
                Search(child);
        }
    }
}
