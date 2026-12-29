using System;
using System.IO;
using Py.Unity;
using Tl.Generated;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class PyPresetCreator : EditorWindow
    {
        [SerializeField] PyPhysicsBlocksWindow blocks;
        [SerializeField] GameObject owner;
        [SerializeField] PyBodyAsset draft;
        [SerializeField] bool geometry, surface, layers;
        SerializedObject fields;
        Vector2 scroll;
        string error;

        internal static void Open(PyPhysicsBlocksWindow window, GameObject actor, PyBodyAsset source, PyPhysicsBlock choice)
        {
            var editor = CreateInstance<PyPresetCreator>();
            editor.owner = actor;
            editor.blocks = window;
            editor.draft = Instantiate(source);
            editor.draft.hideFlags = HideFlags.HideAndDontSave;
            editor.draft.name = source.name;
            bool all = choice.Type == typeof(Py_Timeline_ColliderClip_TlData);
            editor.geometry = all || choice.Type == typeof(Py_Timeline_ShapeClip_TlData);
            editor.surface = all || choice.Type == typeof(Py_Timeline_SurfaceClip_TlData);
            editor.layers = all || choice.Type == typeof(Py_Timeline_LayersClip_TlData);
            editor.titleContent = new GUIContent("New " + choice.Name + " preset");
            editor.minSize = new Vector2(350f, 325f);
            editor.ShowUtility();
        }

        void OnDisable()
        {
            fields?.Dispose();
            fields = null;
        }

        void OnDestroy()
        {
            if (draft && !EditorUtility.IsPersistent(draft)) DestroyImmediate(draft);
        }

        void Field(string field) => EditorGUILayout.PropertyField(fields.FindProperty(field));

        void OnGUI()
        {
            if (!owner || !draft)
            {
                EditorGUILayout.HelpBox("Reopen the preset from Physics Blocks on a scene actor.", MessageType.Info);
                return;
            }
            fields ??= new SerializedObject(draft);
            fields.Update();
            EditorGUILayout.LabelField(owner.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Copy of " + draft.name, EditorStyles.miniLabel);
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                if (geometry)
                {
                    Field(nameof(draft.Shape));
                    var kind = (PyShapeKind)fields.FindProperty(nameof(draft.Shape)).intValue;
                    if (kind == PyShapeKind.Box) Field(nameof(draft.BoxSize));
                    else
                    {
                        Field(nameof(draft.Radius));
                        if (kind != PyShapeKind.Sphere) Field(nameof(draft.Height));
                    }
                    Field(nameof(draft.Center));
                    EditorGUILayout.HelpBox("Dimensions are in metres before actor scaling. Assign optional artwork on Timeline Presets to change the model too.", MessageType.Info);
                }
                if (surface)
                {
                    Field(nameof(draft.Friction));
                    Field(nameof(draft.FrictionCombine));
                    Field(nameof(draft.Restitution));
                    Field(nameof(draft.RestitutionCombine));
                    Field(nameof(draft.Response));
                    Field(nameof(draft.Climbable));
                }
                if (layers)
                {
                    Field(nameof(draft.BelongsTo));
                    Field(nameof(draft.CollidesWith));
                    Field(nameof(draft.GroupIndex));
                }
                if (fields.ApplyModifiedPropertiesWithoutUndo()) error = null;
            }
            var problem = Problem(owner, draft);
            if (problem != null || error != null) EditorGUILayout.HelpBox(problem ?? error, MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel")) { Close(); GUIUtility.ExitGUI(); }
                using (new EditorGUI.DisabledScope(problem != null))
                    if (GUILayout.Button("Save and select preset"))
                    {
                        var path = EditorUtility.SaveFilePanelInProject("New physics preset", draft.name + " Variant", "asset",
                            "Save a new Body asset. Undo removes the slot and keeps this asset available.");
                        if (!string.IsNullOrEmpty(path) && TrySave(owner, draft, path, out int slot, out error))
                        {
                            if (blocks) blocks.SelectPreset(owner, slot);
                            if (AnimationMode.InAnimationMode() && PyTimelinePreview.Current is { } active &&
                                owner.transform.IsChildOf(active.Scene.transform))
                                PyTimelinePreview.Refresh(active.Director);
                            Close();
                        }
                        GUIUtility.ExitGUI();
                    }
            }
        }

        static bool Positive(float value) => value > 0f && float.IsFinite(value);

        static string Problem(GameObject actor, PyBodyAsset source)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode to add a preset.";
            if (!actor || !actor.activeInHierarchy || EditorUtility.IsPersistent(actor) ||
                !actor.scene.isLoaded || PrefabStageUtility.GetPrefabStage(actor) != null ||
                !actor.GetComponentInParent<PyTimelineScene>() ||
                !actor.TryGetComponent<PyBodyAuthoring>(out var body) || !body.isActiveAndEnabled || !body.Body)
                return "Choose a py Body in a Timeline Scene in an open scene.";
            if (!source) return "Select an assigned preset to copy.";
            if (!float.IsFinite(source.Center.sqrMagnitude)) return "Use a finite shape centre.";
            if (source.Shape == PyShapeKind.Box)
            {
                if (!Positive(source.BoxSize.x) || !Positive(source.BoxSize.y) || !Positive(source.BoxSize.z))
                    return "Box dimensions must be positive.";
            }
            else
            {
                if (!Positive(source.Radius)) return "Radius must be positive.";
                if (source.Shape != PyShapeKind.Sphere && !Positive(source.Height)) return "Height must be positive.";
                if (source.Shape == PyShapeKind.Capsule && source.Height < 2f * source.Radius)
                    return "Capsule height must include both caps and be at least twice the radius.";
            }
            if (!float.IsFinite(source.Friction) || source.Friction < 0f || !float.IsFinite(source.Restitution) ||
                source.Restitution < 0f || source.Restitution > 1f)
                return "Use nonnegative friction and restitution from 0 to 1.";
            return null;
        }

        public static bool TrySave(PlayableDirector actor, PyBodyAsset source, string path, out int slot, out string error)
        {
            if (!actor || !actor.isActiveAndEnabled || !(actor.playableAsset is TimelineAsset))
            {
                slot = 0;
                error = "Choose an enabled Timeline director.";
                return false;
            }
            return TrySave(actor.gameObject, source, path, out slot, out error);
        }

        static bool TrySave(GameObject actor, PyBodyAsset source, string path, out int slot, out string error)
        {
            slot = 0;
            error = Problem(actor, source);
            if (error != null) return false;
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || path.Contains("/../") || path.Contains("/./") ||
                path.Contains("\\") || !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path)?.Replace('\\', '/')) ||
                File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path))
            {
                error = "Choose a new .asset file in an existing Assets folder.";
                return false;
            }
            const string action = "Add physics preset";
            var asset = Instantiate(source);
            asset.hideFlags = HideFlags.None;
            asset.name = Path.GetFileNameWithoutExtension(path);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                AssetDatabase.CreateAsset(asset, path);
                if (!AssetDatabase.Contains(asset)) throw new IOException("The preset could not be saved.");
                if (!actor.TryGetComponent<PyTimelinePresets>(out var palette))
                    palette = Undo.AddComponent<PyTimelinePresets>(actor);
                Undo.RecordObject(palette, action);
                var items = palette.Presets ?? Array.Empty<PyBodyAsset>();
                Array.Resize(ref items, items.Length + 1);
                items[items.Length - 1] = asset;
                palette.Presets = items;
                if (PrefabUtility.IsPartOfPrefabInstance(palette))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(palette);
                Undo.FlushUndoRecordObjects();
                EditorSceneManager.MarkSceneDirty(actor.scene);
                Undo.SetCurrentGroupName(action);
                Undo.CollapseUndoOperations(group);
                slot = items.Length;
                EditorGUIUtility.PingObject(asset);
                return true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(group);
                if (AssetDatabase.LoadMainAssetAtPath(path) == asset) AssetDatabase.DeleteAsset(path);
                else if (!EditorUtility.IsPersistent(asset)) DestroyImmediate(asset);
                error = "Could not create the preset. " + exception.Message;
                return false;
            }
            finally
            {
                Undo.IncrementCurrentGroup();
            }
        }
    }
}
