using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Slipstream;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Read-only inspection and preflight for the Windows player.</summary>
public static class ProjectCheck
{
    static readonly string[] Order = { "MainMenu", "AzureShift", "EmberStation" };
    const string Output = "Windows/WildlineRally.exe";

    [MenuItem("Wildline Rally/Inspect prefabs and loaded scenes")]
    public static void Inspect()
    {
        // In the interactive editor this command leaves the scene setup alone,
        // even while a teammate is still working on a new, unsaved scene.
        try { new Audit(false).Run(); }
        catch (Exception e) { Debug.LogWarning("Slipstream inspection stopped. " + e.Message); }
    }

    [MenuItem("Wildline Rally/Check project")]
    public static void Check()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
            throw new BuildFailedException("Check the project in Edit mode outside Prefab Mode.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isDirty)
                throw new BuildFailedException("Save changes to " + scene.name + " before checking the project.");
        }
        var report = new Audit(true);
        report.Run();
        if (report.Errors != 0)
            throw new BuildFailedException($"Slipstream has {report.Errors} validation errors. See the Console.");
    }

    [MenuItem("Wildline Rally/Build Windows player")]
    public static void Build()
    {
        Check();
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new BuildFailedException("Windows 64-bit build support is unavailable.");
        Directory.CreateDirectory("Windows");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EnabledScenes(),
            locationPathName = Output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        });
        if (report == null || report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Slipstream Windows build failed. See the build log.");
        Debug.Log($"Slipstream built {report.summary.outputPath} ({report.summary.totalSize:N0} bytes).");
    }

    static string[] EnabledScenes() =>
        EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

    sealed class Audit
    {
        readonly bool strict;
        readonly HashSet<Shader> checkedShaders = new HashSet<Shader>();
        public int Errors { get; private set; }
        public Audit(bool strict) { this.strict = strict; }

        void Require(bool valid, string message)
        {
            if (valid) return;
            Errors++;
            if (strict) Debug.LogError("Slipstream: " + message);
            else Debug.LogWarning("Slipstream: " + message);
        }

        void Examine(string path, Action action)
        {
            try { action(); }
            catch (Exception e) { Require(false, path + " — " + e.Message); }
        }

        public void Run()
        {
            var paths = EnabledScenes();
            Require(paths.Length == Order.Length, $"Expected three enabled scenes, found {paths.Length}.");
            for (int i = 0; i < Mathf.Min(Order.Length, paths.Length); ++i)
                Require(Path.GetFileNameWithoutExtension(paths[i]) == Order[i],
                    $"Build index {i} should be {Order[i]}, found {paths[i]}.");

            var assets = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/")).ToArray();
            var prefabs = assets.Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (string path in prefabs)
                Examine(path, () =>
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    Require(prefab, path + " failed to load as a prefab.");
                    if (prefab) Hierarchy(path, new[] { prefab }, false);
                });
            foreach (string path in assets.Where(p => p.EndsWith(".shader", StringComparison.OrdinalIgnoreCase)))
                Examine(path, () => CheckShader(AssetDatabase.LoadAssetAtPath<Shader>(path), path));
            Examine("Resources", ResourcesCheck);

            if (strict || Application.isBatchMode)
            {
                if (!strict)
                    paths = paths.Union(assets.Where(p => p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))).ToArray();
                foreach (string path in paths) Examine(path, () => ReadScene(path));
            }
            else
            {
                for (int i = 0; i < SceneManager.sceneCount; ++i)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene.isLoaded) Examine(scene.name, () => Hierarchy(scene.path, scene.GetRootGameObjects(), true));
                }
            }
            Debug.Log($"Slipstream {(strict ? "check" : "inspection")} complete. " +
                $"{prefabs.Length} prefabs, {checkedShaders.Count} shaders, {Errors} errors.");
        }

        void ReadScene(string path)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
            {
                Require(false, path + " is missing or unreadable.");
                return;
            }
            var original = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.IsValid();
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            Require(scene.IsValid() && scene.isLoaded, path + " could not be loaded.");
            if (!scene.IsValid() || !scene.isLoaded) return;
            try
            {
                if (strict && original != scene) SceneManager.SetActiveScene(scene);
                Hierarchy(path, scene.GetRootGameObjects(), true);
                if (strict && scene.name != Order[0])
                {
                    var sky = RenderSettings.skybox;
                    Require(sky, path + " has no skybox material.");
                    if (sky) CheckShader(sky.shader, path + " skybox");
                }
            }
            finally
            {
                if (strict && original.IsValid() && original.isLoaded && original != scene)
                    SceneManager.SetActiveScene(original);
                // Never close a scene belonging to the user or discard changes.
                if (openedHere && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
                else if (openedHere) Require(false, path + " changed on load and was left open.");
            }
        }

        void ResourcesCheck()
        {
            Require(Resources.Load<Texture2D>("KeyArt"), "Missing Resources/KeyArt.");
            Require(Resources.Load<Font>("RacingSansOne-Regular"), "Missing menu and HUD font.");
            Require(Resources.Load<Font>("Meter"), "Missing race display font.");
            CheckShader(Resources.Load<Shader>("NightLens"), "Resources/NightLens");
            CheckShader(Resources.Load<Shader>("Afterglow"), "Resources/Afterglow");
            foreach (string cue in new[] { "Engine", "Impact", "Pickup" })
            {
                var clip = Resources.Load<AudioClip>("Audio/" + cue);
                Require(clip && clip.samples > 0 && clip.channels > 0 && clip.frequency > 0,
                    "Missing or invalid audio clip Resources/Audio/" + cue);
            }
        }

        void CheckShader(Shader shader, string owner)
        {
            Require(shader && shader.name != "Hidden/InternalErrorShader", owner + " has a missing shader.");
            if (!shader || !checkedShaders.Add(shader)) return;
            Require(!ShaderUtil.ShaderHasError(shader), owner + " uses a broken shader " + shader.name);
        }

        void Hierarchy(string path, GameObject[] roots, bool scene)
        {
            int before = Errors;
            var objects = roots.Where(r => r).SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Select(t => t.gameObject).ToArray();
            Require(objects.Length > 0 && roots.All(r => r), path + " has empty or missing roots.");
            int meshes = 0, missingScripts = 0, missingPrefabs = 0;
            foreach (var obj in objects)
            {
                string label = path + " / " + obj.name;
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(obj);
                missingScripts += missing;
                Require(missing == 0, label + " contains missing scripts.");
                if (PrefabUtility.GetPrefabInstanceStatus(obj) == PrefabInstanceStatus.MissingAsset ||
                    (PrefabUtility.IsAnyPrefabInstanceRoot(obj) && !PrefabUtility.GetCorrespondingObjectFromSource(obj)))
                {
                    missingPrefabs++;
                    Require(false, label + " has a missing prefab source.");
                }
                var filter = obj.GetComponent<MeshFilter>();
                var renderer = obj.GetComponent<MeshRenderer>();
                if (filter || renderer)
                {
                    meshes++;
                    Require(filter && filter.sharedMesh && filter.sharedMesh.vertexCount > 0 &&
                        filter.sharedMesh.subMeshCount > 0, label + " has no usable mesh.");
                    Require(renderer, label + " is missing its MeshRenderer.");
                }
                var meshCollider = obj.GetComponent<MeshCollider>();
                if (meshCollider) Require(meshCollider.sharedMesh, label + " has a missing collision mesh.");
                if (renderer)
                {
                    var materials = renderer.sharedMaterials;
                    Require(materials.Length > 0 && materials.All(m => m), label + " has an unassigned material.");
                    foreach (var material in materials)
                        if (material) CheckShader(material.shader, label + " / " + material.name);
                }
            }

            T[] Active<T>() where T : Behaviour => objects.SelectMany(g => g.GetComponents<T>())
                .Where(item => item && item.enabled && item.gameObject.activeInHierarchy).ToArray();
            var cars = Active<Racer>();
            var cameras = Active<Camera>();
            var gates = Active<RaceGate>().OrderBy(g => g.transform.position.z).ToArray();
            var pads = Active<TrackPad>();
            if (strict && scene)
            {
                if (Path.GetFileNameWithoutExtension(path) == Order[0])
                {
                    Require(Active<FrontEnd>().Length == 1 && cameras.Length == 1,
                        path + " needs one active FrontEnd and one camera.");
                    Require(cars.Length == 0 && Active<RaceDirector>().Length == 0,
                        path + " should not start a race behind the menu.");
                }
                else
                {
                    var directors = Active<RaceDirector>();
                    Require(directors.Length == 1 && directors[0].LapCount == 1 &&
                        directors[0].TryGetComponent(out RaceDisplay hud) && hud.enabled,
                        path + " needs one active one-lap director and its HUD.");
                    Require(Active<AudioListener>().Length == 1, path + " needs exactly one active listener.");
                    Require(Active<FrontEnd>().Length == 0, path + " has an active main menu.");
                    Require(objects.Any(o => o.activeInHierarchy && o.GetComponents<Collider>()
                        .Any(c => c.enabled && !c.isTrigger && !c.attachedRigidbody)), path + " has no road collision.");
                    CheckRace(path, cars, cameras, gates, pads);
                }
            }
            Debug.Log($"Slipstream {path} — roots={roots.Length}, objects={objects.Length}, meshes={meshes}, " +
                $"cars={cars.Length}, cameras={cameras.Length}, gates={gates.Length}, pads={pads.Length}, " +
                $"missing scripts={missingScripts}, missing prefabs={missingPrefabs}, errors={Errors - before}.");
        }

        void CheckRace(string path, Racer[] cars, Camera[] cameras, RaceGate[] gates, TrackPad[] pads)
        {
            Require(cars.Length == 2 && cars.Count(c => c.player == 1) == 1 && cars.Count(c => c.player == 2) == 1,
                path + " must have active players 1 and 2.");
            Require(cameras.Length == 2, path + " needs two split-screen cameras.");
            foreach (var car in cars)
            {
                string label = path + " / Player " + car.player;
                var hull = car.GetComponent<BoxCollider>();
                var body = car.GetComponent<Rigidbody>();
                var effects = car.GetComponent<RacingEffects>();
                Require(hull && hull.enabled && !hull.isTrigger && hull.size.sqrMagnitude > 0 && body && !body.isKinematic,
                    label + " needs a dynamic Rigidbody and solid BoxCollider.");
                Require(effects && effects.enabled, label + " is missing its audio and particle effects.");
                var geometry = car.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh &&
                    AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith("Assets/Vehicles/") &&
                    f.TryGetComponent(out MeshRenderer r) && r.enabled && r.bounds.size.sqrMagnitude > 0).ToArray();
                Require(geometry.Sum(f => f.sharedMesh.vertexCount) > 50, label + " has no visible imported car model.");
                Require(cameras.Any(c => c.TryGetComponent(out ChaseCamera chase) && chase.enabled && chase.target == car &&
                    Mathf.Approximately(c.rect.x, (car.player - 1) * .5f) && Mathf.Approximately(c.rect.width, .5f) &&
                    Mathf.Approximately(c.rect.y, 0) && Mathf.Approximately(c.rect.height, 1)),
                    label + " needs its own correctly assigned half-screen chase camera.");
                if (gates.Length != 0)
                    Require(car.transform.position.z < gates[0].transform.position.z, label + " starts past a checkpoint.");
            }
            Require(gates.Length >= 2 && gates.Last().finish && gates.Count(g => g.finish) == 1,
                path + " needs checkpoints followed by a single finish.");
            for (int i = 1; i < gates.Length; i++)
                Require(gates[i].transform.position.z > gates[i - 1].transform.position.z,
                    path + " contains two gates at the same distance.");
            Require(pads.Length > 0, path + " has no active track tiles.");
            foreach (var pad in pads)
            {
                Require(Enum.IsDefined(typeof(PadKind), pad.kind), path + " has an invalid tile type on " + pad.name);
                var mesh = pad.GetComponent<MeshFilter>();
                var renderer = pad.GetComponent<MeshRenderer>();
                Require(mesh && mesh.sharedMesh && AssetDatabase.GetAssetPath(mesh.sharedMesh) == "Assets/Art/Inlay.obj"
                    && renderer && renderer.sharedMaterial && renderer.sharedMaterial.shader.name == "Slipstream/Induction"
                    && Mathf.Approximately(renderer.sharedMaterial.GetFloat("_Part"), (int)pad.kind + 1),
                    path + " has an incorrect model or symbol on " + pad.name);
            }
            foreach (var item in gates.Cast<Behaviour>().Concat(pads))
            {
                var zone = item.GetComponent<BoxCollider>();
                Require(zone && zone.isTrigger && zone.enabled && zone.size.sqrMagnitude > 0 &&
                    Vector3.Dot(item.transform.forward, Vector3.forward) > 0,
                    path + " / " + item.name + " needs a forward-facing trigger.");
            }
        }
    }
}
