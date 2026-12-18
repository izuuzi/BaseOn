using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace BaseOn.Editor.SlimeBoss
{
    /// <summary>
    /// Tool thiết lập toàn bộ Sprite slicing (32 PPU), AnimationClip, AnimatorController
    /// và các Prefab cho Slime Boss (Slime_Boss, BossSlimeProjectile, BossSlimePuddle, BossAcidBeam).
    /// </summary>
    [InitializeOnLoad]
    public static class SlimeBossSetupEditor
    {
        private const string SpritesRoot = "Assets/Sprites/Enemies/slime_boss";
        private const string AnimRoot = "Assets/Animations/Enemies/slime_boss";
        private const string EnemyPrefabsRoot = "Assets/Prefabs/Enemies";
        private const string ProjPrefabsRoot = "Assets/Prefabs/Projectiles";
        private const string BossPrefabPath = EnemyPrefabsRoot + "/Slime_Boss.prefab";

        static SlimeBossSetupEditor()
        {
            if (!File.Exists(BossPrefabPath))
            {
                EditorApplication.delayCall += RunAutoBuildOnce;
            }
        }

        private static void RunAutoBuildOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(BossPrefabPath))
            {
                return;
            }
            BuildAll();
        }

        private static readonly string[] Directions = { "up", "left", "down", "right" };
        private static readonly Vector2[] DirectionVectors =
        {
            Vector2.up,
            Vector2.left,
            Vector2.down,
            Vector2.right
        };

        [MenuItem("Tools/Enemies/Setup Slime Boss Prefabs & Animations", false, 140)]
        public static void BuildAll()
        {
            EnsureFolder(AnimRoot);
            EnsureFolder($"{AnimRoot}/Clips");
            EnsureFolder(EnemyPrefabsRoot);
            EnsureFolder(ProjPrefabsRoot);

            // 1. Cắt chuẩn từng Sprite Sheet ở 32 PPU
            Sprite[] idleSprites = SliceGrid($"{SpritesRoot}/idle.png", "idle", 96, 96, 4, 4, new Vector2(0.5f, 0.5f));
            Sprite[] attackASprites = SliceGrid($"{SpritesRoot}/attack_A.png", "attack_A", 96, 96, 24, 1, new Vector2(0.5f, 0.5f));
            Sprite[] attackBSprites = SliceGrid($"{SpritesRoot}/attack_B.png", "attack_B", 96, 96, 24, 1, new Vector2(0.5f, 0.5f));
            Sprite[] roarSprites = SliceGrid($"{SpritesRoot}/roar.png", "roar", 96, 96, 32, 1, new Vector2(0.5f, 0.5f));
            Sprite[] dieSprites = SliceGrid($"{SpritesRoot}/die.png", "die", 96, 96, 8, 2, new Vector2(0.5f, 0.5f));
            Sprite[] reviveSprites = SliceGrid($"{SpritesRoot}/revive.png", "revive", 96, 96, 12, 1, new Vector2(0.5f, 0.5f));
            Sprite[] projSprites = SliceGrid($"{SpritesRoot}/projectile.png", "projectile", 64, 64, 6, 1, new Vector2(0.5f, 0.5f));
            Sprite[] puddleSprites = SliceGrid($"{SpritesRoot}/puddle.png", "puddle", 96, 96, 6, 4, new Vector2(0.5f, 0.5f));
            Sprite[] beamSprites = SliceGrid($"{SpritesRoot}/acid_beam.png", "acid_beam", 192, 64, 1, 12, new Vector2(0.05f, 0.5f));

            // 2. Tạo AnimationClips
            AnimationClip[] idleClips = CreateDirectionalClips("boss_idle", idleSprites, 4, 6f, true);
            AnimationClip[] attackAClips = CreateDirectionalClips("boss_attack_A", attackASprites, 6, 10f, false);
            AnimationClip[] attackBClips = CreateDirectionalClips("boss_attack_B", attackBSprites, 6, 10f, false);
            AnimationClip[] roarClips = CreateDirectionalClips("boss_roar", roarSprites, 8, 10f, false);

            AnimationClip dieClip = CreateClipRange("boss_die", dieSprites, 0, 16, 10f, false);
            AnimationClip reviveClip = CreateClipRange("boss_revive", reviveSprites, 0, 12, 10f, false);

            AnimationClip projClip = CreateClipRange("boss_projectile_fly", projSprites, 0, 6, 12f, true);

            AnimationClip puddleExplodeClip = CreateClipRange("boss_puddle_explode", puddleSprites, 0, 4, 8f, false);
            AnimationClip puddleLoopClip = CreateClipRange("boss_puddle_loop", puddleSprites, 4, 16, 8f, true);
            AnimationClip puddleFadeClip = CreateClipRange("boss_puddle_fade", puddleSprites, 20, 4, 8f, false);

            AnimationClip beamStartClip = CreateClipRange("boss_beam_start", beamSprites, 0, 2, 12f, false);
            AnimationClip beamLoopClip = CreateClipRange("boss_beam_loop", beamSprites, 2, 8, 12f, true);
            AnimationClip beamEndClip = CreateClipRange("boss_beam_end", beamSprites, 10, 2, 12f, false);

            // 3. Tạo AnimatorControllers
            AnimatorController bossController = BuildBossController(idleClips, attackAClips, attackBClips, roarClips, dieClip, reviveClip);
            AnimatorController projController = BuildProjectileController(projClip);
            AnimatorController puddleController = BuildPuddleController(puddleExplodeClip, puddleLoopClip, puddleFadeClip);
            AnimatorController beamController = BuildBeamController(beamStartClip, beamLoopClip, beamEndClip);

            // 4. Tạo Prefabs kỹ năng & Boss
            SlimeBossPuddle puddlePrefab = BuildPuddlePrefab(puddleSprites[4], puddleController);
            SlimeBossProjectile projectilePrefab = BuildProjectilePrefab(projSprites[0], projController, puddlePrefab);
            SlimeBossAcidBeam beamPrefab = BuildAcidBeamPrefab(beamSprites[2], beamController);
            GameObject bossPrefab = BuildBossPrefab(idleSprites[8], bossController, projectilePrefab, puddlePrefab, beamPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[SlimeBossSetup] Hoàn tất tạo Slime Boss & các prefab kỹ năng: {(bossPrefab != null ? AssetDatabase.GetAssetPath(bossPrefab) : "null")}");
        }

        // ── Sprite Slicing ───────────────────────────────────────────

        private static Sprite[] SliceGrid(
            string assetPath,
            string prefix,
            int cellW,
            int cellH,
            int cols,
            int rows,
            Vector2 pivot)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"Không tìm thấy TextureImporter tại {assetPath}");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;

            var tis = new TextureImporterSettings();
            importer.ReadTextureSettings(tis);
            tis.spriteMode = (int)SpriteImportMode.Multiple;
            tis.spritePixelsPerUnit = 32f;
            tis.spriteAlignment = (int)alignment;
            tis.spritePivot = pivot;
            tis.spriteMeshType = SpriteMeshType.Tight;
            tis.spriteExtrude = 1;
            tis.spriteGenerateFallbackPhysicsShape = true;
            tis.mipmapEnabled = false;
            tis.alphaIsTransparency = true;
            tis.npotScale = TextureImporterNPOTScale.None;
            tis.filterMode = FilterMode.Point;
            importer.SetTextureSettings(tis);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var existingIds = new Dictionary<string, GUID>(StringComparer.Ordinal);
            SpriteRect[] prev = dataProvider.GetSpriteRects();
            if (prev != null)
            {
                foreach (SpriteRect r in prev)
                {
                    if (!string.IsNullOrEmpty(r.name) && !existingIds.ContainsKey(r.name))
                    {
                        existingIds[r.name] = r.spriteID;
                    }
                }
            }

            int total = cols * rows;
            int imgH = rows * cellH;
            var rects = new SpriteRect[total];
            var pairs = new List<SpriteNameFileIdPair>(total);

            int idx = 0;
            for (int r = 0; r < rows; r++)
            {
                int unityY = imgH - (r + 1) * cellH;
                for (int c = 0; c < cols; c++)
                {
                    string sliceName = $"{prefix}_{idx}";
                    GUID id = existingIds.TryGetValue(sliceName, out GUID oldId) && !oldId.Empty()
                        ? oldId
                        : GUID.Generate();

                    rects[idx] = new SpriteRect
                    {
                        name = sliceName,
                        rect = new Rect(c * cellW, unityY, cellW, cellH),
                        alignment = alignment,
                        pivot = pivot,
                        border = Vector4.zero,
                        spriteID = id
                    };
                    pairs.Add(new SpriteNameFileIdPair(sliceName, id));
                    idx++;
                }
            }

            dataProvider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider nameProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameProvider?.SetNameFileIdPairs(pairs);
            dataProvider.Apply();
            importer.SaveAndReimport();

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath);
            var byName = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj is Sprite spr)
                {
                    byName[spr.name] = spr;
                }
            }

            var ordered = new Sprite[total];
            for (int i = 0; i < total; i++)
            {
                string key = $"{prefix}_{i}";
                if (!byName.TryGetValue(key, out ordered[i]))
                {
                    throw new InvalidOperationException($"Thiếu sprite '{key}' sau khi cắt {assetPath}");
                }
            }
            return ordered;
        }

        // ── AnimationClip Creation ───────────────────────────────────

        private static AnimationClip[] CreateDirectionalClips(
            string baseName,
            Sprite[] sprites,
            int framesPerDir,
            float fps,
            bool loop)
        {
            var clips = new AnimationClip[4];
            for (int d = 0; d < 4; d++)
            {
                clips[d] = CreateClipRange($"{baseName}_{Directions[d]}", sprites, d * framesPerDir, framesPerDir, fps, loop);
            }
            return clips;
        }

        private static AnimationClip CreateClipRange(
            string clipName,
            Sprite[] sprites,
            int startIndex,
            int count,
            float fps,
            bool loop)
        {
            string clipPath = $"{AnimRoot}/Clips/{clipName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null)
            {
                AssetDatabase.DeleteAsset(clipPath);
            }

            var clip = new AnimationClip
            {
                frameRate = fps
            };

            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var keyframes = new ObjectReferenceKeyframe[count];
            float step = 1f / fps;
            for (int i = 0; i < count; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i * step,
                    value = sprites[startIndex + i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = count * step;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, clipPath);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // ── Animator Controllers ─────────────────────────────────────

        private static AnimatorController BuildBossController(
            AnimationClip[] idleClips,
            AnimationClip[] attackAClips,
            AnimationClip[] attackBClips,
            AnimationClip[] roarClips,
            AnimationClip dieClip,
            AnimationClip reviveClip)
        {
            string ctrlPath = $"{AnimRoot}/SlimeBoss_Animator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("AttackA", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("AttackB", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Roar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Revive", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            AnimatorState idleState = Add4DirBlendState(ctrl, sm, "Idle", idleClips);
            sm.defaultState = idleState;

            AnimatorState attackAState = Add4DirBlendState(ctrl, sm, "attack_A", attackAClips);
            AnimatorState attackBState = Add4DirBlendState(ctrl, sm, "attack_B", attackBClips);
            AnimatorState roarState = Add4DirBlendState(ctrl, sm, "roar", roarClips);

            AnimatorState dieState = sm.AddState("die");
            dieState.motion = dieClip;

            AnimatorState reviveState = sm.AddState("revive");
            reviveState.motion = reviveClip;

            // AnyState transitions
            AddTriggerTransition(sm, attackAState, "AttackA");
            AddTriggerTransition(sm, attackBState, "AttackB");
            AddTriggerTransition(sm, roarState, "Roar");
            AddTriggerTransition(sm, dieState, "Die");
            AddTriggerTransition(sm, reviveState, "Revive");

            // Return to Idle after action finishes
            AddExitToState(attackAState, idleState);
            AddExitToState(attackBState, idleState);
            AddExitToState(roarState, idleState);
            AddExitToState(reviveState, idleState);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorState Add4DirBlendState(
            AnimatorController ctrl,
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip[] clips)
        {
            BlendTree tree = new BlendTree
            {
                name = $"{stateName}_Tree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };

            for (int i = 0; i < 4; i++)
            {
                tree.AddChild(clips[i], DirectionVectors[i]);
            }

            AssetDatabase.AddObjectToAsset(tree, ctrl);

            AnimatorState state = sm.AddState(stateName);
            state.motion = tree;
            return state;
        }

        private static void AddTriggerTransition(AnimatorStateMachine sm, AnimatorState dst, string trigger)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(dst);
            t.hasExitTime = false;
            t.duration = 0f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void AddExitToState(AnimatorState src, AnimatorState dst)
        {
            AnimatorStateTransition t = src.AddTransition(dst);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = 0f;
        }

        private static AnimatorController BuildProjectileController(AnimationClip flyClip)
        {
            string ctrlPath = $"{AnimRoot}/BossProjectile_Animator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            AnimatorState fly = ctrl.layers[0].stateMachine.AddState("Fly");
            fly.motion = flyClip;
            ctrl.layers[0].stateMachine.defaultState = fly;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorController BuildPuddleController(
            AnimationClip explodeClip,
            AnimationClip loopClip,
            AnimationClip fadeClip)
        {
            string ctrlPath = $"{AnimRoot}/BossPuddle_Animator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("FadeOut", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState explodeState = sm.AddState("explode");
            explodeState.motion = explodeClip;
            sm.defaultState = explodeState;

            AnimatorState loopState = sm.AddState("puddle_loop");
            loopState.motion = loopClip;

            AnimatorState fadeState = sm.AddState("fade_out");
            fadeState.motion = fadeClip;

            AddExitToState(explodeState, loopState);
            AddTriggerTransition(sm, fadeState, "FadeOut");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorController BuildBeamController(
            AnimationClip startClip,
            AnimationClip loopClip,
            AnimationClip endClip)
        {
            string ctrlPath = $"{AnimRoot}/BossAcidBeam_Animator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("End", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState startState = sm.AddState("beam_start");
            startState.motion = startClip;
            sm.defaultState = startState;

            AnimatorState loopState = sm.AddState("acid_beam");
            loopState.motion = loopClip;

            AnimatorState endState = sm.AddState("beam_end");
            endState.motion = endClip;

            AddExitToState(startState, loopState);
            AddTriggerTransition(sm, endState, "End");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // ── Prefabs ──────────────────────────────────────────────────

        private static SlimeBossPuddle BuildPuddlePrefab(Sprite defaultSprite, AnimatorController ctrl)
        {
            string prefabPath = $"{ProjPrefabsRoot}/BossSlimePuddle.prefab";
            var go = new GameObject("BossSlimePuddle");
            try
            {
                int projLayer = LayerMask.NameToLayer("EnemyProjectile");
                if (projLayer >= 0) go.layer = projLayer;

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = defaultSprite;
                sr.sortingLayerName = "Ground";
                sr.sortingOrder = 1;

                Animator anim = go.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;

                SlimeBossPuddle puddle = go.AddComponent<SlimeBossPuddle>();
                var so = new SerializedObject(puddle);
                so.FindProperty("totalDuration").floatValue = 5f;
                so.FindProperty("fadeOutLeadTime").floatValue = 0.5f;
                so.FindProperty("damagePerTick").floatValue = 15f;
                so.FindProperty("tickInterval").floatValue = 0.25f;
                so.FindProperty("slowSpeedMultiplier").floatValue = 0.6f;
                so.FindProperty("puddleHalfExtents").vector2Value = new Vector2(1.18f, 0.72f);
                so.FindProperty("puddleCenterOffset").vector2Value = new Vector2(0f, -0.08f);
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) so.FindProperty("targetLayers").intValue = 1 << playerLayer;
                so.FindProperty("animator").objectReferenceValue = anim;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return saved != null ? saved.GetComponent<SlimeBossPuddle>() : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static SlimeBossProjectile BuildProjectilePrefab(
            Sprite defaultSprite,
            AnimatorController ctrl,
            SlimeBossPuddle puddlePrefab)
        {
            string prefabPath = $"{ProjPrefabsRoot}/BossSlimeProjectile.prefab";
            var go = new GameObject("BossSlimeProjectile");
            try
            {
                int projLayer = LayerMask.NameToLayer("EnemyProjectile");
                if (projLayer >= 0) go.layer = projLayer;

                var vis = new GameObject("Visual");
                vis.transform.SetParent(go.transform, false);
                if (projLayer >= 0) vis.layer = projLayer;

                SpriteRenderer sr = vis.AddComponent<SpriteRenderer>();
                sr.sprite = defaultSprite;
                sr.sortingLayerName = "Entities";
                sr.sortingOrder = 4;

                Animator anim = vis.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;

                SlimeBossProjectile proj = go.AddComponent<SlimeBossProjectile>();
                var so = new SerializedObject(proj);
                so.FindProperty("groundSpeed").floatValue = 6.2f;
                so.FindProperty("maxRange").floatValue = 9f;
                so.FindProperty("baseArcHeight").floatValue = 2.1f;
                so.FindProperty("impactDamage").floatValue = 30f;
                so.FindProperty("hitRadius").floatValue = 0.55f;
                so.FindProperty("puddlePrefab").objectReferenceValue = puddlePrefab;
                so.FindProperty("puddleDuration").floatValue = 5f;
                so.FindProperty("puddleTickDamage").floatValue = 15f;
                so.FindProperty("puddleTickInterval").floatValue = 0.25f;
                so.FindProperty("puddleSlowMultiplier").floatValue = 0.6f;
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) so.FindProperty("targetLayers").intValue = 1 << playerLayer;
                so.FindProperty("visualTransform").objectReferenceValue = vis.transform;
                so.FindProperty("visualRenderer").objectReferenceValue = sr;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return saved != null ? saved.GetComponent<SlimeBossProjectile>() : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static SlimeBossAcidBeam BuildAcidBeamPrefab(Sprite defaultSprite, AnimatorController ctrl)
        {
            string prefabPath = $"{ProjPrefabsRoot}/BossAcidBeam.prefab";
            var go = new GameObject("BossAcidBeam");
            try
            {
                int projLayer = LayerMask.NameToLayer("EnemyProjectile");
                if (projLayer >= 0) go.layer = projLayer;

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = defaultSprite;
                sr.sortingLayerName = "Entities";
                sr.sortingOrder = 5;

                Animator anim = go.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;

                SlimeBossAcidBeam beam = go.AddComponent<SlimeBossAcidBeam>();
                var so = new SerializedObject(beam);
                so.FindProperty("totalDuration").floatValue = 1.45f;
                so.FindProperty("fadeOutLeadTime").floatValue = 0.18f;
                so.FindProperty("damagePerHit").floatValue = 20f;
                so.FindProperty("hitInterval").floatValue = 0.35f;
                so.FindProperty("maxHits").intValue = 4;
                so.FindProperty("beamLength").floatValue = 10f;
                so.FindProperty("beamWidth").floatValue = 1.05f;
                so.FindProperty("beamStartOffset").floatValue = 0.2f;
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) so.FindProperty("targetLayers").intValue = 1 << playerLayer;
                so.FindProperty("animator").objectReferenceValue = anim;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return saved != null ? saved.GetComponent<SlimeBossAcidBeam>() : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static GameObject BuildBossPrefab(
            Sprite defaultIdleSprite,
            AnimatorController ctrl,
            SlimeBossProjectile projPrefab,
            SlimeBossPuddle puddlePrefab,
            SlimeBossAcidBeam beamPrefab)
        {
            string prefabPath = $"{EnemyPrefabsRoot}/Slime_Boss.prefab";
            var root = new GameObject("Slime_Boss");
            try
            {
                int enemyLayer = LayerMask.NameToLayer("Enemy");
                if (enemyLayer >= 0) root.layer = enemyLayer;

                Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                CircleCollider2D col = root.AddComponent<CircleCollider2D>();
                col.offset = new Vector2(0f, -0.55f);
                col.radius = 0.95f;

                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                agent.updateRotation = false;
                agent.updateUpAxis = false;
                agent.radius = 0.65f;
                agent.height = 1f;
                agent.speed = 1.4f;
                agent.acceleration = 12f;
                agent.stoppingDistance = 1.4f;

                // SortPivot ở chân khối 3x3 (y = -1.05) + Visual bù lại (y = +1.05)
                var sortPivot = new GameObject("SortPivot");
                sortPivot.transform.SetParent(root.transform, false);
                sortPivot.transform.localPosition = new Vector3(0f, -1.05f, 0f);
                if (enemyLayer >= 0) sortPivot.layer = enemyLayer;

                SortingGroup sg = sortPivot.AddComponent<SortingGroup>();
                sg.sortingLayerName = "Entities";
                sg.sortingOrder = 0;

                var visual = new GameObject("Visual");
                visual.transform.SetParent(sortPivot.transform, false);
                visual.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                if (enemyLayer >= 0) visual.layer = enemyLayer;

                SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
                sr.sprite = defaultIdleSprite;
                sr.sortingLayerName = "Entities";
                sr.sortingOrder = 0;

                Material waterClipMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SpriteWaterClip.mat");
                if (waterClipMat != null)
                {
                    sr.sharedMaterial = waterClipMat;
                }

                Animator anim = visual.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;

                // WaterWader cho vùng nước Map 1 (miễn nhiễm làm chậm)
                WaterWader wader = root.AddComponent<WaterWader>();
                var waderSo = new SerializedObject(wader);
                waderSo.FindProperty("footPivot").objectReferenceValue = sortPivot.transform;
                waderSo.FindProperty("submergeDepth").floatValue = 0.25f;
                waderSo.FindProperty("footCheckRadius").floatValue = 0.25f;
                waderSo.FindProperty("applySpeedPenalty").boolValue = false;
                waderSo.FindProperty("waterShadowScale").floatValue = 2.1f;
                waderSo.FindProperty("rippleStartScale").floatValue = 1.1f;
                waderSo.FindProperty("rippleEndScale").floatValue = 2.0f;
                Sprite shadowSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Effects/water_shadow.png");
                if (shadowSpr != null) waderSo.FindProperty("waterShadowSprite").objectReferenceValue = shadowSpr;
                Sprite rippleSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Effects/water_ripple.png");
                if (rippleSpr != null) waderSo.FindProperty("rippleSprite").objectReferenceValue = rippleSpr;
                waderSo.ApplyModifiedPropertiesWithoutUndo();

                // SlimeBossEnemy AI & Combat
                SlimeBossEnemy boss = root.AddComponent<SlimeBossEnemy>();
                var bossSo = new SerializedObject(boss);
                bossSo.FindProperty("maxHp").floatValue = 4500f;
                bossSo.FindProperty("patrolHalfSize").floatValue = 4f;
                bossSo.FindProperty("aggroRadius").floatValue = 10f;
                bossSo.FindProperty("patrolMoveSpeed").floatValue = 0.7f;
                bossSo.FindProperty("chaseMoveSpeed").floatValue = 1.4f;
                bossSo.FindProperty("chaseStopDistance").floatValue = 1.4f;
                bossSo.FindProperty("globalCastLockoutRange").vector2Value = new Vector2(2f, 2.5f);

                bossSo.FindProperty("meleeTriggerRadius").floatValue = 2.25f;
                bossSo.FindProperty("meleeCooldown").floatValue = 2f;
                bossSo.FindProperty("meleeDamage").floatValue = 40f;
                bossSo.FindProperty("meleeBoxSize").vector2Value = new Vector2(2f, 2f);
                bossSo.FindProperty("meleeBoxOffset").floatValue = 1.35f;

                bossSo.FindProperty("projectileRange").floatValue = 9f;
                bossSo.FindProperty("projectileCooldown").floatValue = 6f;
                bossSo.FindProperty("projectileDamage").floatValue = 30f;
                bossSo.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
                bossSo.FindProperty("puddlePrefab").objectReferenceValue = puddlePrefab;

                bossSo.FindProperty("beamTriggerRadius").floatValue = 8f;
                bossSo.FindProperty("beamLength").floatValue = 10f;
                bossSo.FindProperty("beamCooldown").floatValue = 10f;
                bossSo.FindProperty("attackBWindupDuration").floatValue = 0.6f;
                bossSo.FindProperty("beamRecoveryDuration").floatValue = 0.25f;
                bossSo.FindProperty("beamActiveDuration").floatValue = 1.45f;
                bossSo.FindProperty("beamDamagePerHit").floatValue = 20f;
                bossSo.FindProperty("beamHitInterval").floatValue = 0.35f;
                bossSo.FindProperty("beamMaxHits").intValue = 4;
                bossSo.FindProperty("acidBeamPrefab").objectReferenceValue = beamPrefab;

                bossSo.FindProperty("roarHpThresholdRatio").floatValue = 0.7f;
                bossSo.FindProperty("roarCooldown").floatValue = 25f;
                bossSo.FindProperty("roarAnimDuration").floatValue = 0.8f;
                bossSo.FindProperty("summonCountRange").vector2IntValue = new Vector2Int(3, 5);
                bossSo.FindProperty("summonBoxHalfSize").floatValue = 1.5f;
                bossSo.FindProperty("maxActiveMinions").intValue = 12;
                GameObject hydroGo = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyPrefabsRoot}/Slime_Hydro.prefab");
                if (hydroGo != null)
                {
                    bossSo.FindProperty("hydroMinionPrefab").objectReferenceValue = hydroGo.GetComponent<SlimeEnemy>();
                }

                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) bossSo.FindProperty("playerTargetLayers").intValue = 1 << playerLayer;
                bossSo.FindProperty("animator").objectReferenceValue = anim;
                bossSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
                bossSo.FindProperty("waterWader").objectReferenceValue = wader;
                bossSo.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
