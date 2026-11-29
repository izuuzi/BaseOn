using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BaseOn.Editor.BuildSprite
{
    public static class DualLayerCharacterSetup
    {
        private const string DefaultCharacterName = "K9";
        private static readonly string[] Directions = { "up", "left", "down", "right" };
        private static readonly Vector2[] DirectionVectors =
        {
            Vector2.up,
            Vector2.left,
            Vector2.down,
            Vector2.right
        };

        [MenuItem("Tools/LPC/Setup Body & Head (Idle & Walk)", false, 120)]
        public static void OpenSetupWindow()
        {
            DualLayerSetupWindow.ShowWindow();
        }

        public static void SetupDualLayerCharacter(string lpcSourceFolder, string spritesRootFolder, string characterName, float pixelsPerUnit = 32f)
        {
            pixelsPerUnit = Mathf.Max(1f, pixelsPerUnit);
            string normalizedSpritesRoot = BuildSpriteProcessor.NormalizeAssetFolderPath(spritesRootFolder);
            if (string.IsNullOrEmpty(normalizedSpritesRoot))
            {
                EditorUtility.DisplayDialog("Setup Body & Head", "Đường dẫn Output Sprites không hợp lệ.", "OK");
                return;
            }

            if (string.IsNullOrEmpty(characterName))
            {
                characterName = Path.GetFileName(normalizedSpritesRoot.TrimEnd('/'));
            }

            string bodyIdlePng = $"{normalizedSpritesRoot}/Body/idle.png";
            string bodyWalkPng = $"{normalizedSpritesRoot}/Body/walk.png";
            string headIdlePng = $"{normalizedSpritesRoot}/Head/idle.png";
            string headWalkPng = $"{normalizedSpritesRoot}/Head/walk.png";

            // Nếu chưa tách Body/Head, tự động chạy Build Sprite với chế độ SplitBodyAndHead nếu có thư mục nguồn LPC.
            if (!FileExistsInAssets(bodyIdlePng) || !FileExistsInAssets(bodyWalkPng)
                || !FileExistsInAssets(headIdlePng) || !FileExistsInAssets(headWalkPng))
            {
                string normalizedSource = BuildSpriteProcessor.NormalizeAssetFolderPath(lpcSourceFolder);
                if (string.IsNullOrEmpty(normalizedSource) || !AssetDatabase.IsValidFolder(normalizedSource))
                {
                    EditorUtility.DisplayDialog(
                        "Setup Body & Head",
                        $"Chưa tìm thấy sprite Body/Head trong '{normalizedSpritesRoot}/Body' và '{normalizedSpritesRoot}/Head'.\nHãy chạy Build Sprite với Layer Split Mode = SplitBodyAndHead trước.",
                        "OK");
                    return;
                }

                var autoSettings = new BuildSpriteSettings
                {
                    sourceFolderPath = normalizedSource,
                    outputFolderPath = normalizedSpritesRoot,
                    outputMode = OutputMode.SpriteSheetPerAnimation,
                    layerSplitMode = LayerSplitMode.SplitBodyAndHead,
                    preserveSubfolders = false,
                    trimEmptyTrailingFrames = true,
                    overwriteExisting = true,
                    useCharacterJsonLayerOrder = true,
                    pixelsPerUnit = pixelsPerUnit,
                    filterMode = FilterMode.Point,
                    compression = TextureImporterCompression.Uncompressed,
                    pivotPreset = PivotPreset.Center
                };

                List<AnimationScanEntry> scanned = BuildSpriteProcessor.ScanSourceFolder(normalizedSource, autoSettings);
                // Chỉ cần build tối thiểu idle và walk (hoặc build tất cả nếu muốn, ở đây chỉ build idle & walk cho nhanh).
                foreach (AnimationScanEntry item in scanned)
                {
                    item.enabled = !item.hasError && (item.animationName == "idle" || item.animationName == "walk");
                }

                BuildReport report = BuildSpriteProcessor.Build(scanned, autoSettings);
                if (report.errors.Count > 0)
                {
                    EditorUtility.DisplayDialog("Setup Body & Head", $"Lỗi khi tách sprite Body/Head:\n{string.Join("\n", report.errors)}", "OK");
                    return;
                }
            }
            else
            {
                EnsureSpritesPixelsPerUnit(new[] { bodyIdlePng, bodyWalkPng, headIdlePng, headWalkPng }, pixelsPerUnit);
            }

            string animRoot = $"Assets/Animations/{characterName}";
            string bodyAnimFolder = $"{animRoot}/Body";
            string headAnimFolder = $"{animRoot}/Head";
            BuildSpriteProcessor.EnsureAssetFolderExists($"{bodyAnimFolder}/Idle");
            BuildSpriteProcessor.EnsureAssetFolderExists($"{bodyAnimFolder}/Walk");
            BuildSpriteProcessor.EnsureAssetFolderExists($"{headAnimFolder}/Idle");
            BuildSpriteProcessor.EnsureAssetFolderExists($"{headAnimFolder}/Walk");

            AnimatorController bodyController = BuildPartAnimatorController(
                characterName,
                "Body",
                bodyIdlePng,
                bodyWalkPng,
                bodyAnimFolder,
                $"{animRoot}/{characterName}_Body_Animator.controller");

            AnimatorController headController = BuildPartAnimatorController(
                characterName,
                "Head",
                headIdlePng,
                headWalkPng,
                headAnimFolder,
                $"{animRoot}/{characterName}_Head_Animator.controller");

            if (bodyController == null || headController == null)
            {
                EditorUtility.DisplayDialog("Setup Body & Head", "Không tạo được AnimatorController. Kiểm tra Console để xem chi tiết.", "OK");
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            bool sceneUpdated = SetupPlayerInActiveScene(bodyController, headController, bodyIdlePng, headIdlePng);

            string msg = sceneUpdated
                ? $"Đã tạo xong sprite Body/Head, 16 Animation Clips, 2 Animator Controller tại '{animRoot}' và cập nhật GameObject 'Player' trong Scene.\nHãy bấm Ctrl+S để lưu Scene và bấm Play để test!"
                : $"Đã tạo xong sprite Body/Head, 16 Animation Clips và 2 Animator Controller tại '{animRoot}'.\nHãy gắn 'BodyVisual' & 'HeadVisual' vào nhân vật của bạn.";

            EditorUtility.DisplayDialog("Setup Body & Head Hoàn tất", msg, "OK");
        }

        private static AnimatorController BuildPartAnimatorController(
            string characterName,
            string partName,
            string idlePngPath,
            string walkPngPath,
            string clipOutputFolder,
            string controllerAssetPath)
        {
            Dictionary<string, Sprite> idleSprites = LoadSpritesByName(idlePngPath);
            Dictionary<string, Sprite> walkSprites = LoadSpritesByName(walkPngPath);

            var idleClips = new AnimationClip[Directions.Length];
            var walkClips = new AnimationClip[Directions.Length];

            for (int i = 0; i < Directions.Length; i++)
            {
                string dir = Directions[i];
                string dirTitle = char.ToUpperInvariant(dir[0]) + dir.Substring(1);

                List<Sprite> dirIdleFrames = CollectDirectionalFrames(idleSprites, "idle", dir);
                List<Sprite> dirWalkFrames = CollectDirectionalFrames(walkSprites, "walk", dir);

                if (dirIdleFrames.Count == 0 || dirWalkFrames.Count == 0)
                {
                    Debug.LogError($"[DualLayerSetup] Thiếu frame '{partName}' hướng '{dir}' trong '{idlePngPath}' hoặc '{walkPngPath}'.");
                    return null;
                }

                idleClips[i] = CreateOrUpdateSpriteClip($"{clipOutputFolder}/Idle/{characterName}_{partName}_Idle_{dirTitle}.anim", dirIdleFrames, 4f, true);
                walkClips[i] = CreateOrUpdateSpriteClip($"{clipOutputFolder}/Walk/{characterName}_{partName}_Walk_{dirTitle}.anim", dirWalkFrames, 10f, true);
            }

            if (FileExistsInAssets(controllerAssetPath))
            {
                AssetDatabase.DeleteAsset(controllerAssetPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerAssetPath);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "MoveX",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0f
            });
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "MoveY",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = -1f
            });
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "IsMoving",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = false
            });

            AnimatorState idleState = controller.CreateBlendTreeInController("Idle", out BlendTree idleTree, 0);
            ConfigureDirectionalBlendTree(idleTree, idleClips);

            AnimatorState walkState = controller.CreateBlendTreeInController("Walk", out BlendTree walkTree, 0);
            ConfigureDirectionalBlendTree(walkTree, walkClips);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            rootSm.defaultState = idleState;
            idleState.motion = idleTree;
            walkState.motion = walkTree;

            AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            AnimatorStateTransition toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void ConfigureDirectionalBlendTree(BlendTree tree, AnimationClip[] clipsByDirection)
        {
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveY";
            tree.useAutomaticThresholds = false;

            for (int i = 0; i < Directions.Length; i++)
            {
                tree.AddChild(clipsByDirection[i], DirectionVectors[i]);
            }
        }

        private static AnimationClip CreateOrUpdateSpriteClip(string clipAssetPath, List<Sprite> frames, float fps, bool loop)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipAssetPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.frameRate = fps;

            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var keyframes = new ObjectReferenceKeyframe[frames.Count];
            float frameDuration = 1f / fps;
            for (int i = 0; i < frames.Count; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i * frameDuration,
                    value = frames[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = frames.Count * frameDuration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, clipAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }

            return clip;
        }

        private static bool SetupPlayerInActiveScene(
            AnimatorController bodyController,
            AnimatorController headController,
            string bodyIdlePng,
            string headIdlePng)
        {
            PlayerController playerController = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (playerController == null)
            {
                GameObject playerObj = GameObject.Find("Player");
                if (playerObj != null)
                {
                    playerController = Undo.AddComponent<PlayerController>(playerObj);
                }
            }

            if (playerController == null)
            {
                return false;
            }

            GameObject root = playerController.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(root, "Setup Dual Layer Player");

            SortingGroup sortingGroup = root.GetComponent<SortingGroup>();
            if (sortingGroup == null)
            {
                sortingGroup = Undo.AddComponent<SortingGroup>(root);
            }
            sortingGroup.sortingLayerName = "Entities";
            sortingGroup.sortingOrder = 0;

            // Xóa SpriteRenderer/Animator cũ trên object gốc để tránh vẽ chồng 2 lần.
            Animator rootAnim = root.GetComponent<Animator>();
            if (rootAnim != null)
            {
                Undo.DestroyObjectImmediate(rootAnim);
            }
            SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
            if (rootSr != null)
            {
                Undo.DestroyObjectImmediate(rootSr);
            }

            Sprite defaultBodySprite = FindSprite(bodyIdlePng, "idle_down_0");
            Sprite defaultHeadSprite = FindSprite(headIdlePng, "idle_down_0");

            Animator bodyAnim = EnsureVisualChild(root.transform, "BodyVisual", 0, defaultBodySprite, bodyController);
            Animator headAnim = EnsureVisualChild(root.transform, "HeadVisual", 1, defaultHeadSprite, headController);

            var so = new SerializedObject(playerController);
            so.FindProperty("bodyAnimator").objectReferenceValue = bodyAnim;
            so.FindProperty("headAnimator").objectReferenceValue = headAnim;
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(root);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            return true;
        }

        private static Animator EnsureVisualChild(
            Transform parent,
            string childName,
            int sortingOrder,
            Sprite defaultSprite,
            AnimatorController controller)
        {
            Transform child = parent.Find(childName);
            GameObject childGo;
            if (child == null)
            {
                childGo = new GameObject(childName);
                Undo.RegisterCreatedObjectUndo(childGo, $"Create {childName}");
                childGo.transform.SetParent(parent, false);
                childGo.transform.localPosition = Vector3.zero;
                childGo.layer = parent.gameObject.layer;
            }
            else
            {
                childGo = child.gameObject;
            }

            SpriteRenderer sr = childGo.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = Undo.AddComponent<SpriteRenderer>(childGo);
            }
            sr.sortingLayerName = "Entities";
            sr.sortingOrder = sortingOrder;
            if (defaultSprite != null)
            {
                sr.sprite = defaultSprite;
            }

            Animator anim = childGo.GetComponent<Animator>();
            if (anim == null)
            {
                anim = Undo.AddComponent<Animator>(childGo);
            }
            anim.runtimeAnimatorController = controller;

            return anim;
        }

        private static Dictionary<string, Sprite> LoadSpritesByName(string pngAssetPath)
        {
            var map = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(pngAssetPath);
            if (assets == null) return map;

            foreach (UnityEngine.Object obj in assets)
            {
                if (obj is Sprite sprite && !map.ContainsKey(sprite.name))
                {
                    map.Add(sprite.name, sprite);
                }
            }
            return map;
        }

        private static Sprite FindSprite(string pngAssetPath, string spriteName)
        {
            Dictionary<string, Sprite> map = LoadSpritesByName(pngAssetPath);
            return map.TryGetValue(spriteName, out Sprite sprite) ? sprite : null;
        }

        private static List<Sprite> CollectDirectionalFrames(Dictionary<string, Sprite> map, string animPrefix, string dir)
        {
            var list = new List<Sprite>();
            for (int frame = 0; frame < 64; frame++)
            {
                string key = $"{animPrefix}_{dir}_{frame}";
                if (map.TryGetValue(key, out Sprite s))
                {
                    list.Add(s);
                }
                else
                {
                    break;
                }
            }
            return list;
        }

        private static bool FileExistsInAssets(string assetRelativePath)
        {
            return File.Exists(BuildSpriteProcessor.ToAbsolutePath(assetRelativePath));
        }

        private static void EnsureSpritesPixelsPerUnit(string[] pngAssetPaths, float pixelsPerUnit)
        {
            float targetPpu = Mathf.Max(1f, pixelsPerUnit);
            foreach (string path in pngAssetPaths)
            {
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                var tis = new TextureImporterSettings();
                importer.ReadTextureSettings(tis);
                if (!Mathf.Approximately(tis.spritePixelsPerUnit, targetPpu) || !Mathf.Approximately(importer.spritePixelsPerUnit, targetPpu))
                {
                    importer.spritePixelsPerUnit = targetPpu;
                    tis.spritePixelsPerUnit = targetPpu;
                    importer.SetTextureSettings(tis);
                    importer.SaveAndReimport();
                }
            }
        }
    }

    public class DualLayerSetupWindow : EditorWindow
    {
        [SerializeField] private string _lpcSourceFolder = "Assets/LPC/K9";
        [SerializeField] private string _spritesOutputFolder = "Assets/Sprites/Characters/K9";
        [SerializeField] private string _characterName = "K9";
        [SerializeField] private float _pixelsPerUnit = 32f;

        public static void ShowWindow()
        {
            var window = GetWindow<DualLayerSetupWindow>("Setup Body & Head");
            window.minSize = new Vector2(440f, 210f);
            window.maxSize = new Vector2(680f, 260f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Setup Dual Layer Character (Body & Head)", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            _lpcSourceFolder = EditorGUILayout.TextField("LPC Source Folder", _lpcSourceFolder);
            _spritesOutputFolder = EditorGUILayout.TextField("Sprites Output Folder", _spritesOutputFolder);
            _characterName = EditorGUILayout.TextField("Character Name", _characterName);

            using (new EditorGUILayout.HorizontalScope())
            {
                _pixelsPerUnit = EditorGUILayout.FloatField("Pixels Per Unit", _pixelsPerUnit);
                if (_pixelsPerUnit < 1f) _pixelsPerUnit = 1f;

                if (GUILayout.Button("16", GUILayout.Width(30))) _pixelsPerUnit = 16f;
                if (GUILayout.Button("32", GUILayout.Width(30))) _pixelsPerUnit = 32f;
                if (GUILayout.Button("64", GUILayout.Width(30))) _pixelsPerUnit = 64f;
                if (GUILayout.Button("100", GUILayout.Width(36))) _pixelsPerUnit = 100f;
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("Setup Body & Head (Idle & Walk)", GUILayout.Height(32)))
            {
                DualLayerCharacterSetup.SetupDualLayerCharacter(
                    _lpcSourceFolder,
                    _spritesOutputFolder,
                    _characterName,
                    _pixelsPerUnit);
            }
        }
    }
}
