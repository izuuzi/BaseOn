using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BaseOn.Editor.WandSetup
{
    /// <summary>
    /// Tool 1-click tạo đầy đủ AnimatorController, Fireball.prefab và Wand.prefab
    /// để kéo trực tiếp vào Scene và test bắn cầu lửa (tầm 6 đơn vị).
    /// </summary>
    public static class WandCharacterSetup
    {
        private const string SpritesRoot = "Assets/Sprites/Characters/Wand";
        private const string AnimRoot = "Assets/Animations/Wand";
        private const string CharPrefabsRoot = "Assets/Prefabs/Characters";
        private const string ProjPrefabsRoot = "Assets/Prefabs/Projectiles";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";

        private static readonly string[] Directions = { "up", "left", "down", "right" };
        private static readonly Vector2[] DirectionVectors =
        {
            Vector2.up,
            Vector2.left,
            Vector2.down,
            Vector2.right
        };

        [MenuItem("Tools/LPC/Setup Wand & Fireball Prefabs", false, 130)]
        public static void BuildWandAndFireballPrefabs()
        {
            EnsureFolder(CharPrefabsRoot);
            EnsureFolder(ProjPrefabsRoot);
            EnsureFolder($"{AnimRoot}/Body/Idle");
            EnsureFolder($"{AnimRoot}/Head/Idle");
            EnsureFolder($"{AnimRoot}/Skill1");

            // 1. Tạo Fireball Prefab
            Projectile fireballPrefab = BuildFireballPrefab();
            if (fireballPrefab == null)
            {
                EditorUtility.DisplayDialog("Setup Wand", "Không tạo được Fireball.prefab. Kiểm tra Console.", "OK");
                return;
            }

            // 2. Tạo Wand_Body_Animator & Wand_Head_Animator
            AnimatorController bodyController = BuildPartAnimator("Body", $"{AnimRoot}/Body/Wand_Body_Animator.controller");
            AnimatorController headController = BuildPartAnimator("Head", $"{AnimRoot}/Head/Wand_Head_Animator.controller");

            if (bodyController == null || headController == null)
            {
                EditorUtility.DisplayDialog("Setup Wand", "Thiếu Animation Clip của Wand trong Assets/Animations/Wand/. Kiểm tra Console.", "OK");
                return;
            }

            // 3. Tạo Wand.prefab
            string wandPrefabPath = $"{CharPrefabsRoot}/Wand.prefab";
            GameObject root = new GameObject("Wand");
            try
            {
                root.tag = "Player";
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) root.layer = playerLayer;

                // SortingGroup
                SortingGroup sg = root.AddComponent<SortingGroup>();
                sg.sortingLayerName = "Entities";
                sg.sortingOrder = 0;

                // Physics 2D
                Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                CapsuleCollider2D col = root.AddComponent<CapsuleCollider2D>();
                col.direction = CapsuleDirection2D.Horizontal;
                col.offset = new Vector2(0f, -0.8f);
                col.size = new Vector2(0.4f, 0.25f);

                // Visual Children: BodyVisual & HeadVisual
                Sprite defaultBodySprite = FindFirstSprite($"{SpritesRoot}/Body/walk.png", "walk_down_0");
                Sprite defaultHeadSprite = FindFirstSprite($"{SpritesRoot}/Head/walk.png", "walk_down_0");

                Animator bodyAnim = CreateVisualChild(root.transform, "BodyVisual", 0, defaultBodySprite, bodyController, playerLayer);
                Animator headAnim = CreateVisualChild(root.transform, "HeadVisual", 1, defaultHeadSprite, headController, playerLayer);

                // Input Actions
                InputActionReference moveRef = FindInputActionReference("Player/Move");
                InputActionReference attackRef = FindInputActionReference("Player/Attack");

                // PlayerController
                PlayerController pc = root.AddComponent<PlayerController>();
                var pcSo = new SerializedObject(pc);
                if (moveRef != null) pcSo.FindProperty("moveAction").objectReferenceValue = moveRef;
                pcSo.FindProperty("bodyAnimator").objectReferenceValue = bodyAnim;
                pcSo.FindProperty("headAnimator").objectReferenceValue = headAnim;
                pcSo.ApplyModifiedPropertiesWithoutUndo();

                // AimController
                root.AddComponent<AimController>();

                // PlayerCombat (RangedProjectile - Fireball - Range 6)
                PlayerCombat combat = root.AddComponent<PlayerCombat>();
                var combatSo = new SerializedObject(combat);
                combatSo.FindProperty("attackMode").enumValueIndex = (int)PlayerCombat.AttackMode.RangedProjectile;
                if (attackRef != null) combatSo.FindProperty("attackAction").objectReferenceValue = attackRef;
                combatSo.FindProperty("bodyAnimator").objectReferenceValue = bodyAnim;
                combatSo.FindProperty("headAnimator").objectReferenceValue = headAnim;
                combatSo.FindProperty("windupDelay").floatValue = 0.15f;
                combatSo.FindProperty("attackCooldown").floatValue = 0.5f;
                combatSo.FindProperty("projectilePrefab").objectReferenceValue = fireballPrefab;
                combatSo.FindProperty("projectileSpeed").floatValue = 8f;
                combatSo.FindProperty("projectileRange").floatValue = 6f;
                combatSo.FindProperty("projectileSpawnOffset").floatValue = 0.5f;
                combatSo.FindProperty("baseDamage").floatValue = 10f;

                int enemyLayer = LayerMask.NameToLayer("Enemy");
                if (enemyLayer >= 0)
                {
                    combatSo.FindProperty("hitLayers").intValue = 1 << enemyLayer;
                }

                Sprite wandSkill1Art = FindFirstSprite("Assets/Sprites/UI/Characters/Wand/wand_skill1_fireball.png", "skill1_wand_art_0");
                if (wandSkill1Art != null)
                {
                    SerializedProperty iconsProp = combatSo.FindProperty("skillIcons");
                    iconsProp.arraySize = 4;
                    iconsProp.GetArrayElementAtIndex(0).objectReferenceValue = wandSkill1Art;
                }

                combatSo.ApplyModifiedPropertiesWithoutUndo();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, wandPrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (savedPrefab != null)
                {
                    EditorGUIUtility.PingObject(savedPrefab);
                }

                EditorUtility.DisplayDialog(
                    "Setup Wand Hoàn tất",
                    $"Đã tạo xong:\n- {ProjPrefabsRoot}/Fireball.prefab (Layer: PlayerProjectile, Range: 6)\n- {CharPrefabsRoot}/Wand.prefab (RangedProjectile)\n- Wand_Body_Animator & Wand_Head_Animator\n\nHãy kéo Wand.prefab từ {CharPrefabsRoot}/ vào Scene để test!",
                    "OK");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Projectile BuildFireballPrefab()
        {
            string fireballPng = $"{SpritesRoot}/fireball.png";
            EnsureSpritePpu(fireballPng, 32f);

            string fireballAnimPath = $"{AnimRoot}/Skill1/Fireball/Wand_Fireball.anim";
            string boomAnimPath = $"{AnimRoot}/Skill1/Effect/Wand_Boom.anim";
            AnimationClip fireballClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(fireballAnimPath);
            AnimationClip boomClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(boomAnimPath);
            if (fireballClip != null)
            {
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(fireballClip);
                if (!settings.loopTime)
                {
                    settings.loopTime = true;
                    AnimationUtility.SetAnimationClipSettings(fireballClip, settings);
                    EditorUtility.SetDirty(fireballClip);
                }
            }

            string fbCtrlPath = $"{AnimRoot}/Skill1/Wand_Fireball_Animator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(fbCtrlPath) != null)
            {
                AssetDatabase.DeleteAsset(fbCtrlPath);
            }
            AnimatorController fbController = AnimatorController.CreateAnimatorControllerAtPath(fbCtrlPath);
            if (fireballClip != null)
            {
                AnimatorState flyState = fbController.layers[0].stateMachine.AddState("Fireball");
                flyState.motion = fireballClip;
                flyState.speed = 3f;
                fbController.layers[0].stateMachine.defaultState = flyState;
            }
            if (boomClip != null)
            {
                fbController.AddParameter(new AnimatorControllerParameter
                {
                    name = "Boom",
                    type = AnimatorControllerParameterType.Trigger
                });
                AnimatorState boomState = fbController.layers[0].stateMachine.AddState("Wand_Boom");
                boomState.motion = boomClip;
                boomState.speed = 1.5f;

                AnimatorStateTransition toBoom = fbController.layers[0].stateMachine.AddAnyStateTransition(boomState);
                toBoom.hasExitTime = false;
                toBoom.duration = 0f;
                toBoom.canTransitionToSelf = false;
                toBoom.AddCondition(AnimatorConditionMode.If, 0f, "Boom");
            }
            EditorUtility.SetDirty(fbController);
            AssetDatabase.SaveAssets();

            string fbPrefabPath = $"{ProjPrefabsRoot}/Fireball.prefab";
            GameObject fbGo = new GameObject("Fireball");
            try
            {
                int projLayer = LayerMask.NameToLayer("PlayerProjectile");
                if (projLayer >= 0) fbGo.layer = projLayer;

                SpriteRenderer sr = fbGo.AddComponent<SpriteRenderer>();
                sr.sprite = FindFirstSprite(fireballPng, "fireball_0");
                sr.sortingLayerName = "Entities";
                sr.sortingOrder = 5;

                Animator anim = fbGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = fbController;

                CircleCollider2D col = fbGo.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.25f;

                Rigidbody2D rb = fbGo.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;

                Projectile proj = fbGo.AddComponent<Projectile>();
                var so = new SerializedObject(proj);
                so.FindProperty("speed").floatValue = 8f;
                so.FindProperty("maxRange").floatValue = 6f;
                so.FindProperty("damage").floatValue = 10f;

                int enemyLayer = LayerMask.NameToLayer("Enemy");
                if (enemyLayer >= 0) so.FindProperty("hitLayers").intValue = 1 << enemyLayer;

                int obstacleLayer = LayerMask.NameToLayer("Obstacle");
                if (obstacleLayer >= 0) so.FindProperty("obstacleLayers").intValue = 1 << obstacleLayer;

                so.FindProperty("rotateToDirection").boolValue = true;
                so.FindProperty("rotationOffsetDegrees").floatValue = -90f;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(fbGo, fbPrefabPath);
                return saved != null ? saved.GetComponent<Projectile>() : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fbGo);
            }
        }

        private static AnimatorController BuildPartAnimator(string partName, string controllerPath)
        {
            var idleClips = new AnimationClip[Directions.Length];
            var walkClips = new AnimationClip[Directions.Length];
            var castClips = new AnimationClip[Directions.Length];

            string walkPng = $"{SpritesRoot}/{partName}/walk.png";

            for (int i = 0; i < Directions.Length; i++)
            {
                string dir = Directions[i];
                string dirTitle = char.ToUpperInvariant(dir[0]) + dir.Substring(1);

                string walkClipPath = $"{AnimRoot}/{partName}/Walk/Wand_{partName}_Walk_{dirTitle}.anim";
                string castClipPath = $"{AnimRoot}/{partName}/Thrust/Wand_{partName}_Thrust_{dirTitle}.anim";
                string idleClipPath = $"{AnimRoot}/{partName}/Idle/Wand_{partName}_Idle_{dirTitle}.anim";

                walkClips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(walkClipPath);
                castClips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(castClipPath);

                if (walkClips[i] == null || castClips[i] == null)
                {
                    Debug.LogError($"[WandSetup] Thiếu clip '{walkClipPath}' hoặc '{castClipPath}'.");
                    return null;
                }

                // Đảm bảo Walk loop = true và Spellcast loop = false
                SetClipLoop(walkClips[i], true);
                SetClipLoop(castClips[i], false);

                // Tạo Idle clip từ frame 0 của walk.png nếu chưa có
                idleClips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(idleClipPath);
                if (idleClips[i] == null)
                {
                    Sprite idleFrame = FindFirstSprite(walkPng, $"walk_{dir}_0");
                    if (idleFrame == null)
                    {
                        Debug.LogError($"[WandSetup] Không tìm thấy sprite 'walk_{dir}_0' trong '{walkPng}'.");
                        return null;
                    }
                    idleClips[i] = CreateSingleFrameIdleClip(idleClipPath, idleFrame);
                }
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
            {
                AssetDatabase.DeleteAsset(controllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter(new AnimatorControllerParameter { name = "MoveX", type = AnimatorControllerParameterType.Float, defaultFloat = 0f });
            controller.AddParameter(new AnimatorControllerParameter { name = "MoveY", type = AnimatorControllerParameterType.Float, defaultFloat = -1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "IsMoving", type = AnimatorControllerParameterType.Bool, defaultBool = false });
            controller.AddParameter(new AnimatorControllerParameter { name = "Attack", type = AnimatorControllerParameterType.Trigger });

            AnimatorState idleState = controller.CreateBlendTreeInController("Idle", out BlendTree idleTree, 0);
            ConfigureDirectionalBlendTree(idleTree, idleClips);

            AnimatorState walkState = controller.CreateBlendTreeInController("Walk", out BlendTree walkTree, 0);
            ConfigureDirectionalBlendTree(walkTree, walkClips);

            AnimatorState castState = controller.CreateBlendTreeInController("Thrust", out BlendTree castTree, 0);
            ConfigureDirectionalBlendTree(castTree, castClips);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            rootSm.defaultState = idleState;
            idleState.motion = idleTree;
            walkState.motion = walkTree;
            castState.motion = castTree;

            // Idle <-> Walk
            AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            AnimatorStateTransition toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            // Any State -> Spellcast (Attack) -> Idle
            AnimatorStateTransition toCast = rootSm.AddAnyStateTransition(castState);
            toCast.hasExitTime = false;
            toCast.duration = 0f;
            toCast.canTransitionToSelf = false;
            toCast.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            AnimatorStateTransition castToIdle = castState.AddTransition(idleState);
            castToIdle.hasExitTime = true;
            castToIdle.exitTime = 1f;
            castToIdle.duration = 0f;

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

        private static AnimationClip CreateSingleFrameIdleClip(string clipAssetPath, Sprite frame)
        {
            var clip = new AnimationClip { frameRate = 4f };
            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var keyframes = new[]
            {
                new ObjectReferenceKeyframe { time = 0f, value = frame }
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.stopTime = 0.25f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, clipAssetPath);
            return clip;
        }

        private static void SetClipLoop(AnimationClip clip, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime != loop)
            {
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
            }
        }

        private static Animator CreateVisualChild(
            Transform parent,
            string childName,
            int sortingOrder,
            Sprite defaultSprite,
            AnimatorController controller,
            int layer)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(parent, false);
            if (layer >= 0) child.layer = layer;

            SpriteRenderer sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = defaultSprite;
            sr.sortingLayerName = "Entities";
            sr.sortingOrder = sortingOrder;

            Animator anim = child.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            return anim;
        }

        private static Sprite FindFirstSprite(string pngAssetPath, string exactName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(pngAssetPath);
            Sprite fallback = null;
            foreach (UnityEngine.Object obj in assets)
            {
                if (obj is Sprite sp)
                {
                    if (fallback == null) fallback = sp;
                    if (string.Equals(sp.name, exactName, StringComparison.OrdinalIgnoreCase))
                    {
                        return sp;
                    }
                }
            }
            return fallback;
        }

        private static InputActionReference FindInputActionReference(string actionNameOrPath)
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath);
            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj is InputActionReference actionRef && actionRef.action != null)
                {
                    string full = actionRef.action.actionMap != null
                        ? $"{actionRef.action.actionMap.name}/{actionRef.action.name}"
                        : actionRef.action.name;
                    if (string.Equals(full, actionNameOrPath, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(actionRef.name, actionNameOrPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return actionRef;
                    }
                }
            }
            return null;
        }

        private static void EnsureSpritePpu(string pngAssetPath, float ppu)
        {
            if (AssetImporter.GetAtPath(pngAssetPath) is TextureImporter importer)
            {
                if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
                {
                    importer.spritePixelsPerUnit = ppu;
                    importer.SaveAndReimport();
                }
            }
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string[] segments = assetFolderPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }
    }
}
