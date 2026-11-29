using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BaseOn.Editor.BuildAnimation
{
    public static class BuildAnimationProcessor
    {
        private static readonly string[] Directions = { "up", "left", "down", "right" };
        private static readonly Regex FrameIndexRegex = new Regex(@"_(\d+)$", RegexOptions.Compiled);

        public static List<AnimationBuildEntry> ScanSpritesFolder(BuildAnimationSettings settings)
        {
            var results = new List<AnimationBuildEntry>();
            string rootAssetPath = NormalizeAssetFolderPath(settings.spritesFolderPath);
            if (string.IsNullOrEmpty(rootAssetPath) || !AssetDatabase.IsValidFolder(rootAssetPath))
            {
                return results;
            }

            if (settings.layerMode == AnimationLayerMode.SplitBodyAndHead)
            {
                ScanSplitBodyAndHead(rootAssetPath, results);
            }
            else
            {
                ScanMerged(rootAssetPath, results);
            }

            return results;
        }

        private static void ScanMerged(string rootAssetPath, List<AnimationBuildEntry> results)
        {
            string absRoot = ToAbsolutePath(rootAssetPath);
            if (!Directory.Exists(absRoot)) return;

            string[] pngFiles = Directory.GetFiles(absRoot, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(pngFiles, StringComparer.OrdinalIgnoreCase);

            foreach (string fullPath in pngFiles)
            {
                string fileName = Path.GetFileNameWithoutExtension(fullPath);
                string assetPath = $"{rootAssetPath}/{Path.GetFileName(fullPath)}";
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (tex == null) continue;

                AnimationBuildEntry entry = CreatePresetEntry(fileName, AnimationInputType.SpriteSheetTexture);
                entry.mergedTexture = tex;
                ValidateEntry(entry, AnimationLayerMode.Merged);
                results.Add(entry);
            }
        }

        private static void ScanSplitBodyAndHead(string rootAssetPath, List<AnimationBuildEntry> results)
        {
            string bodyFolder = $"{rootAssetPath}/Body";
            string headFolder = $"{rootAssetPath}/Head";

            var bodyMap = CollectTextureMap(bodyFolder);
            var headMap = CollectTextureMap(headFolder);

            var allNames = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in bodyMap.Keys) allNames.Add(key);
            foreach (string key in headMap.Keys) allNames.Add(key);

            foreach (string animKey in allNames)
            {
                AnimationBuildEntry entry = CreatePresetEntry(animKey, AnimationInputType.SpriteSheetTexture);
                bodyMap.TryGetValue(animKey, out entry.bodyTexture);
                headMap.TryGetValue(animKey, out entry.headTexture);

                ValidateEntry(entry, AnimationLayerMode.SplitBodyAndHead);
                results.Add(entry);
            }
        }

        private static Dictionary<string, Texture2D> CollectTextureMap(string folderAssetPath)
        {
            var map = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            if (!AssetDatabase.IsValidFolder(folderAssetPath))
            {
                return map;
            }

            string absDir = ToAbsolutePath(folderAssetPath);
            if (!Directory.Exists(absDir)) return map;

            string[] pngFiles = Directory.GetFiles(absDir, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(pngFiles, StringComparer.OrdinalIgnoreCase);

            foreach (string fullPath in pngFiles)
            {
                string key = Path.GetFileNameWithoutExtension(fullPath);
                string assetPath = $"{folderAssetPath}/{Path.GetFileName(fullPath)}";
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (tex != null)
                {
                    map[key] = tex;
                }
            }

            return map;
        }

        public static AnimationBuildEntry CreatePresetEntry(string rawName, AnimationInputType inputType)
        {
            string lower = (rawName ?? string.Empty).ToLowerInvariant();

            float defaultFps = 10f;
            bool defaultLoop = true;

            if (lower.Contains("idle") || lower.Contains("combat"))
            {
                defaultFps = 4f;
                defaultLoop = true;
            }
            else if (lower.Contains("walk"))
            {
                defaultFps = 10f;
                defaultLoop = true;
            }
            else if (lower.Contains("run"))
            {
                defaultFps = 12f;
                defaultLoop = true;
            }
            else if (lower.Contains("slash") || lower.Contains("thrust") || lower.Contains("spellcast")
                     || lower.Contains("shoot") || lower.Contains("hurt") || lower.Contains("jump"))
            {
                defaultFps = 12f;
                defaultLoop = false;
            }

            return new AnimationBuildEntry
            {
                enabled = true,
                inputType = inputType,
                sourceName = rawName,
                outputAnimName = SuggestOutputAnimName(rawName),
                fps = defaultFps,
                loopTime = defaultLoop,
                startFrame = 0,
                endFrame = -1
            };
        }

        public static string SuggestOutputAnimName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "Anim";
            }

            string cleaned = rawName.Trim();
            if (cleaned.EndsWith("_128", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 4);
            }

            string[] parts = cleaned.Split(new[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                parts[i] = char.ToUpperInvariant(p[0]) + (p.Length > 1 ? p.Substring(1) : string.Empty);
            }

            return parts.Length > 0 ? string.Join(string.Empty, parts) : "Anim";
        }

        public static void ValidateEntry(AnimationBuildEntry entry, AnimationLayerMode mode)
        {
            if (entry == null) return;

            entry.hasError = false;
            entry.statusMessage = string.Empty;

            if (entry.inputType == AnimationInputType.ManualSpriteSegment)
            {
                if (mode == AnimationLayerMode.SplitBodyAndHead)
                {
                    int bodyCount = CountNonNull(entry.manualBodySprites);
                    int headCount = CountNonNull(entry.manualHeadSprites);
                    if (bodyCount == 0 && headCount == 0)
                    {
                        entry.hasError = true;
                        entry.statusMessage = "Chưa có Sprite Body/Head.";
                    }
                    else
                    {
                        entry.statusMessage = $"Manual | Body: {bodyCount}f, Head: {headCount}f";
                    }
                }
                else
                {
                    int count = CountNonNull(entry.manualMergedSprites);
                    if (count == 0)
                    {
                        entry.hasError = true;
                        entry.statusMessage = "Chưa có Sprite nào.";
                    }
                    else
                    {
                        entry.statusMessage = $"Manual | {count} frames";
                    }
                }
                return;
            }

            // SpriteSheetTexture
            if (mode == AnimationLayerMode.SplitBodyAndHead)
            {
                if (entry.bodyTexture == null && entry.headTexture == null)
                {
                    entry.hasError = true;
                    entry.statusMessage = "Thiếu cả Body và Head texture.";
                    return;
                }

                int bodySprites = entry.bodyTexture != null ? LoadSpritesFromTexture(entry.bodyTexture).Count : 0;
                int headSprites = entry.headTexture != null ? LoadSpritesFromTexture(entry.headTexture).Count : 0;

                if (bodySprites == 0 && headSprites == 0)
                {
                    entry.hasError = true;
                    entry.statusMessage = "Texture chưa được slice thành Sprite.";
                    return;
                }

                string missingNote = entry.bodyTexture == null ? " (thiếu Body)" : (entry.headTexture == null ? " (thiếu Head)" : string.Empty);
                entry.statusMessage = $"Body: {bodySprites} | Head: {headSprites}{missingNote}";
            }
            else
            {
                if (entry.mergedTexture == null)
                {
                    entry.hasError = true;
                    entry.statusMessage = "Chưa gắn Sprite Sheet.";
                    return;
                }

                int count = LoadSpritesFromTexture(entry.mergedTexture).Count;
                if (count == 0)
                {
                    entry.hasError = true;
                    entry.statusMessage = "Texture chưa được slice thành Sprite.";
                    return;
                }

                entry.statusMessage = $"{count} sprites";
            }
        }

        public static AnimationBuildReport Build(List<AnimationBuildEntry> entries, BuildAnimationSettings settings)
        {
            var report = new AnimationBuildReport();

            if (entries == null || entries.Count == 0)
            {
                report.errors.Add("Không có animation nào trong danh sách.");
                return report;
            }

            string outputRoot = NormalizeAssetFolderPath(settings.outputFolderPath);
            if (string.IsNullOrEmpty(outputRoot))
            {
                report.errors.Add("Output Folder phải nằm trong Assets/ (ví dụ: Assets/Animations/K9).");
                return report;
            }

            EnsureAssetFolderExists(outputRoot);

            string charName = string.IsNullOrWhiteSpace(settings.characterName)
                ? Path.GetFileName(outputRoot.TrimEnd('/'))
                : settings.characterName.Trim();

            List<AnimationBuildEntry> targets = entries.FindAll(e => e != null && e.enabled);
            if (targets.Count == 0)
            {
                report.warnings.Add("Không có animation nào được tick chọn.");
                return report;
            }

            foreach (AnimationBuildEntry entry in targets)
            {
                ValidateEntry(entry, settings.layerMode);
                if (entry.hasError)
                {
                    report.warnings.Add($"Bỏ qua '{entry.outputAnimName}': {entry.statusMessage}");
                    continue;
                }

                report.processedEntries++;

                if (settings.layerMode == AnimationLayerMode.SplitBodyAndHead)
                {
                    string bodyFolder = $"{outputRoot}/Body";
                    string headFolder = $"{outputRoot}/Head";
                    EnsureAssetFolderExists(bodyFolder);
                    EnsureAssetFolderExists(headFolder);

                    if (entry.inputType == AnimationInputType.SpriteSheetTexture)
                    {
                        if (entry.bodyTexture != null)
                        {
                            ProcessTextureToClips(entry, entry.bodyTexture, "Body", bodyFolder, charName, settings, report);
                        }
                        if (entry.headTexture != null)
                        {
                            ProcessTextureToClips(entry, entry.headTexture, "Head", headFolder, charName, settings, report);
                        }
                    }
                    else
                    {
                        ProcessManualSegment(entry, entry.manualBodySprites, "Body", bodyFolder, charName, settings, report);
                        ProcessManualSegment(entry, entry.manualHeadSprites, "Head", headFolder, charName, settings, report);
                    }
                }
                else
                {
                    if (entry.inputType == AnimationInputType.SpriteSheetTexture)
                    {
                        ProcessTextureToClips(entry, entry.mergedTexture, string.Empty, outputRoot, charName, settings, report);
                    }
                    else
                    {
                        ProcessManualSegment(entry, entry.manualMergedSprites, string.Empty, outputRoot, charName, settings, report);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return report;
        }

        private static void ProcessTextureToClips(
            AnimationBuildEntry entry,
            Texture2D texture,
            string partName,
            string outputFolder,
            string charName,
            BuildAnimationSettings settings,
            AnimationBuildReport report)
        {
            List<Sprite> allSprites = LoadSpritesFromTexture(texture);
            if (allSprites.Count == 0)
            {
                report.warnings.Add($"[{entry.outputAnimName}] '{texture.name}' không có sprite con nào.");
                return;
            }

            // Phân nhóm theo hướng (up/left/down/right) hoặc single
            Dictionary<string, List<Sprite>> grouped = GroupSpritesByDirection(allSprites);

            foreach (KeyValuePair<string, List<Sprite>> kv in grouped)
            {
                string dir = kv.Key;
                List<Sprite> slicedFrames = SliceFrameRange(kv.Value, entry.startFrame, entry.endFrame);
                if (slicedFrames.Count == 0) continue;

                string clipName = BuildClipFileName(charName, partName, entry.outputAnimName, dir, settings.useCharacterPrefix);
                string clipPath = $"{outputFolder}/{clipName}.anim";

                WriteClip(clipPath, slicedFrames, entry.fps, entry.loopTime, settings.overwriteExisting, report);
            }
        }

        private static void ProcessManualSegment(
            AnimationBuildEntry entry,
            List<Sprite> rawSprites,
            string partName,
            string outputFolder,
            string charName,
            BuildAnimationSettings settings,
            AnimationBuildReport report)
        {
            var valid = new List<Sprite>();
            if (rawSprites != null)
            {
                foreach (Sprite sp in rawSprites)
                {
                    if (sp != null) valid.Add(sp);
                }
            }

            if (valid.Count == 0) return;

            List<Sprite> slicedFrames = SliceFrameRange(valid, entry.startFrame, entry.endFrame);
            if (slicedFrames.Count == 0) return;

            string dir = string.IsNullOrWhiteSpace(entry.manualDirection) ? string.Empty : entry.manualDirection.Trim();
            string clipName = BuildClipFileName(charName, partName, entry.outputAnimName, dir, settings.useCharacterPrefix);
            string clipPath = $"{outputFolder}/{clipName}.anim";

            WriteClip(clipPath, slicedFrames, entry.fps, entry.loopTime, settings.overwriteExisting, report);
        }

        private static void WriteClip(
            string clipAssetPath,
            List<Sprite> frames,
            float fps,
            bool loopTime,
            bool overwriteExisting,
            AnimationBuildReport report)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipAssetPath);
            if (existing != null && !overwriteExisting)
            {
                report.skippedClips++;
                return;
            }

            fps = Mathf.Max(1f, fps);
            bool isNew = existing == null;
            AnimationClip clip = isNew ? new AnimationClip() : existing;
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

            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = loopTime;
            clipSettings.stopTime = frames.Count * frameDuration;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, clipAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }

            report.createdOrUpdatedClips++;
        }

        private static string BuildClipFileName(string charName, string partName, string animName, string direction, bool usePrefix)
        {
            var parts = new List<string>();
            if (usePrefix && !string.IsNullOrWhiteSpace(charName))
            {
                parts.Add(charName.Trim());
            }
            if (!string.IsNullOrWhiteSpace(partName))
            {
                parts.Add(partName.Trim());
            }
            if (!string.IsNullOrWhiteSpace(animName))
            {
                parts.Add(animName.Trim());
            }
            if (!string.IsNullOrWhiteSpace(direction) && !string.Equals(direction, "single", StringComparison.OrdinalIgnoreCase))
            {
                string d = direction.Trim();
                parts.Add(char.ToUpperInvariant(d[0]) + (d.Length > 1 ? d.Substring(1) : string.Empty));
            }

            return string.Join("_", parts);
        }

        private static Dictionary<string, List<Sprite>> GroupSpritesByDirection(List<Sprite> sprites)
        {
            var result = new Dictionary<string, List<Sprite>>(StringComparer.OrdinalIgnoreCase);

            foreach (Sprite sp in sprites)
            {
                string detectedDir = DetectDirectionFromSpriteName(sp.name);
                if (!result.TryGetValue(detectedDir, out List<Sprite> list))
                {
                    list = new List<Sprite>();
                    result[detectedDir] = list;
                }
                list.Add(sp);
            }

            foreach (List<Sprite> list in result.Values)
            {
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
            }

            return result;
        }

        private static string DetectDirectionFromSpriteName(string spriteName)
        {
            string lower = spriteName.ToLowerInvariant();
            foreach (string dir in Directions)
            {
                if (lower.Contains($"_{dir}_") || lower.EndsWith($"_{dir}", StringComparison.Ordinal))
                {
                    return dir;
                }
            }
            return "single";
        }

        private static int ExtractFrameIndex(string spriteName)
        {
            Match m = FrameIndexRegex.Match(spriteName);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int idx))
            {
                return idx;
            }
            return 0;
        }

        private static List<Sprite> SliceFrameRange(List<Sprite> frames, int startFrame, int endFrame)
        {
            if (frames == null || frames.Count == 0) return new List<Sprite>();

            int start = Mathf.Clamp(startFrame, 0, frames.Count - 1);
            int end = endFrame < 0 ? frames.Count - 1 : Mathf.Clamp(endFrame, start, frames.Count - 1);

            var slice = new List<Sprite>(end - start + 1);
            for (int i = start; i <= end; i++)
            {
                slice.Add(frames[i]);
            }
            return slice;
        }

        public static List<Sprite> LoadSpritesFromTexture(Texture2D texture)
        {
            var sprites = new List<Sprite>();
            if (texture == null) return sprites;

            string assetPath = AssetDatabase.GetAssetPath(texture);
            if (string.IsNullOrEmpty(assetPath)) return sprites;

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (UnityEngine.Object obj in assets)
            {
                if (obj is Sprite sp)
                {
                    sprites.Add(sp);
                }
            }

            sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return sprites;
        }

        private static int CountNonNull(List<Sprite> list)
        {
            if (list == null) return 0;
            int count = 0;
            foreach (Sprite s in list)
            {
                if (s != null) count++;
            }
            return count;
        }

        public static string NormalizeAssetFolderPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Replace('\\', '/').Trim().TrimEnd('/');

            string dataPath = Application.dataPath.Replace('\\', '/').TrimEnd('/');
            if (p.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
            {
                p = "Assets" + p.Substring(dataPath.Length);
            }

            return p.StartsWith("Assets", StringComparison.OrdinalIgnoreCase) ? p : string.Empty;
        }

        public static string ToAbsolutePath(string assetFolderPath)
        {
            string normalized = NormalizeAssetFolderPath(assetFolderPath);
            if (string.IsNullOrEmpty(normalized)) return string.Empty;

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
        }

        public static void EnsureAssetFolderExists(string assetFolderPath)
        {
            string normalized = NormalizeAssetFolderPath(assetFolderPath);
            if (string.IsNullOrEmpty(normalized) || AssetDatabase.IsValidFolder(normalized)) return;

            string[] segments = normalized.Split('/');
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
