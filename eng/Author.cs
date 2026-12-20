using System;
using System.Collections.Generic;
using System.Linq;
using Gi.Entities.Authoring;
using Gi.Entities.Editor;
using Gi.Entities.Samples.Stealth;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StudioGiAuthor
{
    private const string Sample = "Assets/Samples/Gi Entities/0.2.0/Stealth";
    private const float SightReach = 1f;
    private const short SightThreshold = 1;

    public static void Run()
    {
        var scenePath = Sample + "/StealthSubScene.unity";
        var profilePath = Sample + "/StealthProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<GiProfile>(profilePath);
        var noise = AssetDatabase.LoadAssetAtPath<GiLayerAsset>(Sample + "/StealthNoiseLayer.asset");
        var sight = AssetDatabase.LoadAssetAtPath<GiLayerAsset>(Sample + "/StealthSightLayer.asset");
        if (profile == null || noise == null || sight == null ||
            profile.LayerIndex(noise) < 0 || profile.LayerIndex(sight) < 0)
            throw new InvalidOperationException("The imported Stealth profile and both layers are required.");

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var player = scene.GetRootGameObjects()
            .SelectMany(item => item.GetComponentsInChildren<StealthPlayerAuthoring>(true)).Single();
        if (player.Profile != profile || player.Layer != noise)
            throw new InvalidOperationException("Player footstep authoring does not reference the expected Noise layer and profile.");

        var sensor = player.GetComponents<GiSensorAuthoring>().SingleOrDefault();
        var addSensor = sensor == null;
        if (addSensor)
        {
            sensor = Undo.AddComponent<GiSensorAuthoring>(player.gameObject);
            sensor.Profile = profile;
            sensor.Layer = sight;
            sensor.Moves = true;
            sensor.Nearest = true;
            sensor.NearestReach = SightReach;
            sensor.NearestThreshold = SightThreshold;
        }
        else if (sensor.Profile != profile || sensor.Layer != sight || !sensor.enabled || !sensor.Moves ||
                 sensor.Value || sensor.Gradient || sensor.Area || sensor.Max || !sensor.Nearest ||
                 sensor.NearestReach != SightReach || sensor.NearestThreshold != SightThreshold)
        {
            throw new InvalidOperationException("The player already has different sensor settings.");
        }

        var previous = profile.Bindings.ToArray();
        var addBinding = GiSensorBindings.Fix(sensor);
        if (addBinding && (profile.Bindings.Count != previous.Length + 1 ||
                           !previous.SequenceEqual(profile.Bindings.Take(previous.Length))))
            throw new InvalidOperationException("Adding Sight modified existing profile bindings.");

        var errors = new List<string>();
        if (!GiSensorResolve.Sensor(sensor, out _, errors))
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

        if (addSensor)
        {
            EditorUtility.SetDirty(sensor);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save " + scenePath);
        }
        if (addBinding) AssetDatabase.SaveAssetIfDirty(profile);
        Debug.Log("Stealth Sight is ready. Export " + scenePath + " and " + profilePath + ".");
    }
}
