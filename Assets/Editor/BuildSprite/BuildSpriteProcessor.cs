using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace BaseOn.Editor.BuildSprite
{
    public static class BuildSpriteProcessor
    {
        private static readonly string[] DirectionNames = { "up", "left", "down", "right" };

        public static List<AnimationScanEntry> ScanSourceFolder(string sourceAssetFolder, BuildSpriteSettings settings)
        {
            var results = new List<AnimationScanEntry>();
            if (string.IsNullOrEmpty(sourceAssetFolder))
            {
                return results;
            }

            string absoluteSource = ToAbsolutePath(sourceAssetFolder);
            if (!Directory.Exists(absoluteSource))
            {
                return results;
            }

            LayerOrderResolver resolver = LayerOrderResolver.LoadFromFolder(absoluteSource, settings.useCharacterJsonLayerOrder);

            string standardDir = Path.Combine(absoluteSource, "standard");
            string customDir = Path.Combine(absoluteSource, "custom");

            bool hasStructuredDirs = Directory.Exists(standardDir) || Directory.Exists(customDir);
            if (hasStructuredDirs)
            {
                if (Directory.Exists(standardDir))
                {
                    ScanCategoryDirectory(standardDir, "standard", resolver, settings, results);
                }
                if (Directory.Exists(customDir))
                {
                    ScanCategoryDirectory(customDir, "custom", resolver, settings, results);
                }
            }
            else
            {
                // Hỗ trợ trường hợp người dùng chọn trực tiếp thư mục chứa các animation con hoặc chứa thẳng PNG.
                string[] directPngs = Directory.GetFiles(absoluteSource, "*.png", SearchOption.TopDirectoryOnly);
                if (directPngs.Length > 0)
                {
                    string animName = Path.GetFileName(absoluteSource.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    results.Add(BuildAnimationEntry(absoluteSource, "direct", animName, resolver, settings));
                }
                else
                {
                    ScanCategoryDirectory(absoluteSource, "direct", resolver, settings, results);
                }
            }

            return results;
        }

        private static void ScanCategoryDirectory(
            string categoryDir,
            string categoryName,
            LayerOrderResolver resolver,
            BuildSpriteSettings settings,
            List<AnimationScanEntry> output)
        {
            string[] subDirs = Directory.GetDirectories(categoryDir);
            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);

            foreach (string subDir in subDirs)
            {
                string folderName = Path.GetFileName(subDir);
                if (string.Equals(folderName, "credits", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] pngs = Directory.GetFiles(subDir, "*.png", SearchOption.TopDirectoryOnly);
                if (pngs.Length == 0)
                {
                    continue;
                }

                output.Add(BuildAnimationEntry(subDir, categoryName, folderName, resolver, settings));
            }
        }

        private static AnimationScanEntry BuildAnimationEntry(
            string animDir,
            string category,
            string animationName,
            LayerOrderResolver resolver,
            BuildSpriteSettings settings)
        {
            var entry = new AnimationScanEntry
            {
                enabled = true,
                category = category,
                animationName = animationName,
                sourceDirectory = animDir
            };

            string[] pngFiles = Directory.GetFiles(animDir, "*.png", SearchOption.TopDirectoryOnly);
            foreach (string file in pngFiles)
            {
                entry.layers.Add(resolver.CreateLayerEntry(file));
            }

            LayerOrderResolver.SortLayers(entry.layers);

            if (entry.layers.Count == 0)
            {
                entry.hasError = true;
                entry.enabled = false;
                entry.statusMessage = "Không có file PNG.";
                return entry;
            }

            int expectedW = 0;
            int expectedH = 0;
            bool sizeMismatch = false;

            foreach (LayerEntry layer in entry.layers)
            {
                if (!TryReadPngDimensions(layer.fullPath, out int w, out int h))
                {
                    entry.hasError = true;
                    entry.enabled = false;
                    entry.statusMessage = $"Không đọc được kích thước PNG: {layer.fileName}";
                    return entry;
                }

                if (expectedW == 0)
                {
                    expectedW = w;
                    expectedH = h;
                }
                else if (w != expectedW || h != expectedH)
                {
                    sizeMismatch = true;
                    break;
                }
            }

            if (sizeMismatch)
            {
                entry.hasError = true;
                entry.enabled = false;
                entry.statusMessage = "Các layer trong animation có kích thước không đồng nhất.";
                return entry;
            }

            entry.imageWidth = expectedW;
            entry.imageHeight = expectedH;
            entry.cellSize = InferCellSize(category, animationName, expectedW, expectedH);

            if (entry.cellSize <= 0 || expectedW % entry.cellSize != 0 || expectedH % entry.cellSize != 0)
            {
                entry.hasError = true;
                entry.enabled = false;
                entry.statusMessage = $"Kích thước {expectedW}x{expectedH} không chia hết cho cell {entry.cellSize}.";
                return entry;
            }

            entry.rowCount = expectedH / entry.cellSize;
            entry.maxCols = expectedW / entry.cellSize;

            if (settings.trimEmptyTrailingFrames)
            {
                entry.effectiveFrameCount = DetectEffectiveFrameCount(entry);
            }
            else
            {
                entry.effectiveFrameCount = entry.maxCols;
            }

            entry.statusMessage = $"{entry.cellSize}px | {entry.rowCount} hàng | {entry.effectiveFrameCount}/{entry.maxCols} frame | {entry.layers.Count} layer";
            return entry;
        }

        public static BuildReport Build(List<AnimationScanEntry> entries, BuildSpriteSettings settings)
        {
            var report = new BuildReport();
            if (entries == null || entries.Count == 0)
            {
                report.errors.Add("Không có animation nào để xử lý.");
                return report;
            }

            string normalizedOutputAssetPath = NormalizeAssetFolderPath(settings.outputFolderPath);
            if (string.IsNullOrEmpty(normalizedOutputAssetPath))
            {
                report.errors.Add("Đường dẫn Output Folder phải nằm trong Assets/ (ví dụ: Assets/Sprites/K9).");
                return report;
            }

            EnsureAssetFolderExists("Assets/Editor");
            EnsureAssetFolderExists(normalizedOutputAssetPath);

            var pendingSheetImports = new List<PendingImportTask>();
            var pendingSingleImports = new List<PendingImportTask>();

            List<AnimationScanEntry> targets = entries.FindAll(e => e != null && e.enabled && !e.hasError);
            if (targets.Count == 0)
            {
                report.warnings.Add("Không có animation hợp lệ nào được chọn.");
                return report;
            }

            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    AnimationScanEntry anim = targets[i];
                    float progress = (float)i / targets.Count;
                    if (EditorUtility.DisplayCancelableProgressBar(
                        "Build Sprite",
                        $"Đang xử lý {anim.animationName} ({i + 1}/{targets.Count})...",
                        progress))
                    {
                        report.cancelled = true;
                        break;
                    }

                    ProcessAnimation(anim, settings, normalizedOutputAssetPath, pendingSheetImports, pendingSingleImports, report);
                }

                if (pendingSheetImports.Count > 0 || pendingSingleImports.Count > 0)
                {
                    EditorUtility.DisplayProgressBar("Build Sprite", "Đang refresh AssetDatabase...", 0.85f);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                    int totalImports = pendingSheetImports.Count + pendingSingleImports.Count;
                    int done = 0;

                    foreach (PendingImportTask task in pendingSheetImports)
                    {
                        done++;
                        EditorUtility.DisplayProgressBar("Build Sprite", $"Đang slice {Path.GetFileName(task.assetPath)}...", 0.85f + 0.15f * done / totalImports);
                        ConfigureAndSliceSpriteSheet(task, settings, report);
                    }

                    foreach (PendingImportTask task in pendingSingleImports)
                    {
                        done++;
                        EditorUtility.DisplayProgressBar("Build Sprite", $"Đang import {Path.GetFileName(task.assetPath)}...", 0.85f + 0.15f * done / totalImports);
                        ConfigureSingleSprite(task, settings, report);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return report;
        }

        private static void ProcessAnimation(
            AnimationScanEntry anim,
            BuildSpriteSettings settings,
            string baseOutputAssetFolder,
            List<PendingImportTask> pendingSheets,
            List<PendingImportTask> pendingSingles,
            BuildReport report)
        {
            string categorySub = settings.preserveSubfolders && !string.Equals(anim.category, "direct", StringComparison.OrdinalIgnoreCase)
                ? anim.category
                : string.Empty;

            string targetAssetFolder = string.IsNullOrEmpty(categorySub)
                ? baseOutputAssetFolder
                : $"{baseOutputAssetFolder}/{categorySub}";

            EnsureAssetFolderExists(targetAssetFolder);

            List<Texture2D> loadedTextures = new List<Texture2D>(anim.layers.Count);
            List<Color32[]> allLayerPixels = new List<Color32[]>(anim.layers.Count);
            List<Color32[]> bodyLayerPixels = new List<Color32[]>(anim.layers.Count);
            List<Color32[]> headLayerPixels = new List<Color32[]>(anim.layers.Count);

            try
            {
                foreach (LayerEntry layer in anim.layers)
                {
                    Texture2D tex = LoadPngUncompressed(layer.fullPath);
                    if (tex == null)
                    {
                        report.warnings.Add($"[{anim.animationName}] Không thể load ảnh '{layer.fileName}', đã bỏ qua.");
                        continue;
                    }

                    if (tex.width != anim.imageWidth || tex.height != anim.imageHeight)
                    {
                        report.warnings.Add($"[{anim.animationName}] Ảnh '{layer.fileName}' ({tex.width}x{tex.height}) khác kích thước chuẩn ({anim.imageWidth}x{anim.imageHeight}), đã bỏ qua.");
                        UnityEngine.Object.DestroyImmediate(tex);
                        continue;
                    }

                    loadedTextures.Add(tex);
                    Color32[] pixels = tex.GetPixels32();
                    allLayerPixels.Add(pixels);

                    if (layer.isHeadLayer)
                    {
                        headLayerPixels.Add(pixels);
                    }
                    else
                    {
                        bodyLayerPixels.Add(pixels);
                    }
                }

                if (allLayerPixels.Count == 0)
                {
                    report.errors.Add($"[{anim.animationName}] Không load được layer hợp lệ nào.");
                    return;
                }

                // Luôn tính số frame trên toàn bộ layer để Body và Head đồng bộ số frame tuyệt đối.
                int frameCount = settings.trimEmptyTrailingFrames
                    ? CountNonEmptyFramesFromPixels(allLayerPixels, anim.imageWidth, anim.imageHeight, anim.cellSize, anim.rowCount, anim.maxCols)
                    : anim.maxCols;

                if (frameCount <= 0)
                {
                    frameCount = 1;
                }

                if (settings.layerSplitMode == LayerSplitMode.SplitBodyAndHead)
                {
                    bool anyExported = false;
                    if (bodyLayerPixels.Count > 0)
                    {
                        anyExported |= ExportLayerGroup(anim, bodyLayerPixels, $"{targetAssetFolder}/Body", frameCount, settings, pendingSheets, pendingSingles, report);
                    }
                    if (headLayerPixels.Count > 0)
                    {
                        anyExported |= ExportLayerGroup(anim, headLayerPixels, $"{targetAssetFolder}/Head", frameCount, settings, pendingSheets, pendingSingles, report);
                    }

                    if (anyExported)
                    {
                        report.processedAnimations++;
                    }
                    else
                    {
                        report.skippedAnimations++;
                    }
                }
                else
                {
                    if (ExportLayerGroup(anim, allLayerPixels, targetAssetFolder, frameCount, settings, pendingSheets, pendingSingles, report))
                    {
                        report.processedAnimations++;
                    }
                    else
                    {
                        report.skippedAnimations++;
                    }
                }
            }
            catch (Exception ex)
            {
                report.errors.Add($"[{anim.animationName}] Lỗi khi xử lý: {ex.Message}");
            }
            finally
            {
                foreach (Texture2D tex in loadedTextures)
                {
                    if (tex != null)
                    {
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                }
            }
        }

        private static bool ExportLayerGroup(
            AnimationScanEntry anim,
            List<Color32[]> layerPixels,
            string targetAssetFolder,
            int frameCount,
            BuildSpriteSettings settings,
            List<PendingImportTask> pendingSheets,
            List<PendingImportTask> pendingSingles,
            BuildReport report)
        {
            EnsureAssetFolderExists(targetAssetFolder);

            int cellSize = anim.cellSize;
            int rows = anim.rowCount;

            if (settings.outputMode == OutputMode.SpriteSheetPerAnimation)
            {
                string outAssetPath = $"{targetAssetFolder}/{anim.animationName}.png";
                string outAbsPath = ToAbsolutePath(outAssetPath);

                if (!settings.overwriteExisting && File.Exists(outAbsPath))
                {
                    report.warnings.Add($"[{anim.animationName}] Đã tồn tại '{outAssetPath}' (Overwrite tắt), bỏ qua.");
                    return false;
                }

                int sheetW = frameCount * cellSize;
                int sheetH = rows * cellSize;
                Color32[] sheetPixels = new Color32[sheetW * sheetH];
                var sliceDefs = new List<SpriteSliceDef>(rows * frameCount);

                for (int pngRow = 0; pngRow < rows; pngRow++)
                {
                    int srcUnityY = anim.imageHeight - (pngRow + 1) * cellSize;
                    int dstUnityY = sheetH - (pngRow + 1) * cellSize;

                    for (int col = 0; col < frameCount; col++)
                    {
                        int srcX = col * cellSize;
                        int dstX = col * cellSize;

                        CompositeCell(
                            layerPixels,
                            anim.imageWidth,
                            srcX,
                            srcUnityY,
                            sheetPixels,
                            sheetW,
                            dstX,
                            dstUnityY,
                            cellSize);

                        string spriteName = FormatSpriteName(settings.spriteNameFormat, anim.animationName, pngRow, rows, col);
                        sliceDefs.Add(new SpriteSliceDef
                        {
                            name = spriteName,
                            rect = new Rect(dstX, dstUnityY, cellSize, cellSize)
                        });
                    }
                }

                WritePngFromPixels(outAbsPath, sheetW, sheetH, sheetPixels);
                report.createdFiles++;

                pendingSheets.Add(new PendingImportTask
                {
                    assetPath = outAssetPath,
                    slices = sliceDefs
                });
                return true;
            }
            else
            {
                string animOutAssetFolder = $"{targetAssetFolder}/{anim.animationName}";
                EnsureAssetFolderExists(animOutAssetFolder);

                bool wroteAny = false;
                Color32[] cellBuffer = new Color32[cellSize * cellSize];

                for (int pngRow = 0; pngRow < rows; pngRow++)
                {
                    int srcUnityY = anim.imageHeight - (pngRow + 1) * cellSize;

                    for (int col = 0; col < frameCount; col++)
                    {
                        int srcX = col * cellSize;
                        Array.Clear(cellBuffer, 0, cellBuffer.Length);

                        CompositeCell(
                            layerPixels,
                            anim.imageWidth,
                            srcX,
                            srcUnityY,
                            cellBuffer,
                            cellSize,
                            0,
                            0,
                            cellSize);

                        string spriteName = FormatSpriteName(settings.spriteNameFormat, anim.animationName, pngRow, rows, col);
                        string outAssetPath = $"{animOutAssetFolder}/{spriteName}.png";
                        string outAbsPath = ToAbsolutePath(outAssetPath);

                        if (!settings.overwriteExisting && File.Exists(outAbsPath))
                        {
                            continue;
                        }

                        WritePngFromPixels(outAbsPath, cellSize, cellSize, cellBuffer);
                        report.createdFiles++;
                        wroteAny = true;

                        pendingSingles.Add(new PendingImportTask
                        {
                            assetPath = outAssetPath
                        });
                    }
                }

                return wroteAny;
            }
        }

        private static void CompositeCell(
            List<Color32[]> layers,
            int srcWidth,
            int srcX,
            int srcY,
            Color32[] dstPixels,
            int dstWidth,
            int dstX,
            int dstY,
            int cellSize)
        {
            for (int layerIdx = 0; layerIdx < layers.Count; layerIdx++)
            {
                Color32[] srcPixels = layers[layerIdx];
                for (int py = 0; py < cellSize; py++)
                {
                    int srcRowOffset = (srcY + py) * srcWidth + srcX;
                    int dstRowOffset = (dstY + py) * dstWidth + dstX;

                    for (int px = 0; px < cellSize; px++)
                    {
                        Color32 src = srcPixels[srcRowOffset + px];
                        if (src.a == 0)
                        {
                            continue;
                        }

                        if (src.a == 255)
                        {
                            dstPixels[dstRowOffset + px] = src;
                            continue;
                        }

                        Color32 dst = dstPixels[dstRowOffset + px];
                        if (dst.a == 0)
                        {
                            dstPixels[dstRowOffset + px] = src;
                            continue;
                        }

                        dstPixels[dstRowOffset + px] = BlendOver(src, dst);
                    }
                }
            }
        }

        private static Color32 BlendOver(Color32 src, Color32 dst)
        {
            float sa = src.a / 255f;
            float da = dst.a / 255f;
            float oneMinusSa = 1f - sa;
            float outA = sa + da * oneMinusSa;

            if (outA <= 0f)
            {
                return new Color32(0, 0, 0, 0);
            }

            float invOutA = 1f / outA;
            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((src.r * sa + dst.r * da * oneMinusSa) * invOutA), 0, 255);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((src.g * sa + dst.g * da * oneMinusSa) * invOutA), 0, 255);
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((src.b * sa + dst.b * da * oneMinusSa) * invOutA), 0, 255);
            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255);
            return new Color32(r, g, b, a);
        }

        private static void ConfigureAndSliceSpriteSheet(PendingImportTask task, BuildSpriteSettings settings, BuildReport report)
        {
            TextureImporter importer = AssetImporter.GetAtPath(task.assetPath) as TextureImporter;
            if (importer == null)
            {
                report.errors.Add($"Không tìm thấy TextureImporter cho '{task.assetPath}'.");
                return;
            }

            Vector2 pivot = settings.GetPivot(out SpriteAlignment alignment);

            ApplyBaseTextureImporterSettings(importer, settings, SpriteImportMode.Multiple, alignment, pivot);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                report.errors.Add($"Không khởi tạo được ISpriteEditorDataProvider cho '{task.assetPath}'.");
                return;
            }

            dataProvider.InitSpriteEditorDataProvider();

            var existingIdMap = new Dictionary<string, GUID>(StringComparer.Ordinal);
            SpriteRect[] existingRects = dataProvider.GetSpriteRects();
            if (existingRects != null)
            {
                foreach (SpriteRect existing in existingRects)
                {
                    if (!string.IsNullOrEmpty(existing.name) && !existingIdMap.ContainsKey(existing.name))
                    {
                        existingIdMap.Add(existing.name, existing.spriteID);
                    }
                }
            }

            var newRects = new SpriteRect[task.slices.Count];
            var nameFileIdPairs = new List<SpriteNameFileIdPair>(task.slices.Count);

            for (int i = 0; i < task.slices.Count; i++)
            {
                SpriteSliceDef def = task.slices[i];
                GUID spriteId = existingIdMap.TryGetValue(def.name, out GUID prevId) && !prevId.Empty()
                    ? prevId
                    : GUID.Generate();

                newRects[i] = new SpriteRect
                {
                    name = def.name,
                    rect = def.rect,
                    alignment = alignment,
                    pivot = pivot,
                    border = Vector4.zero,
                    spriteID = spriteId
                };

                nameFileIdPairs.Add(new SpriteNameFileIdPair(def.name, spriteId));
            }

            dataProvider.SetSpriteRects(newRects);

            ISpriteNameFileIdDataProvider nameIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameIdProvider?.SetNameFileIdPairs(nameFileIdPairs);

            dataProvider.Apply();
            importer.SaveAndReimport();

            report.createdSprites += newRects.Length;
        }

        private static void ConfigureSingleSprite(PendingImportTask task, BuildSpriteSettings settings, BuildReport report)
        {
            TextureImporter importer = AssetImporter.GetAtPath(task.assetPath) as TextureImporter;
            if (importer == null)
            {
                report.errors.Add($"Không tìm thấy TextureImporter cho '{task.assetPath}'.");
                return;
            }

            Vector2 pivot = settings.GetPivot(out SpriteAlignment alignment);
            ApplyBaseTextureImporterSettings(importer, settings, SpriteImportMode.Single, alignment, pivot);
            importer.SaveAndReimport();

            report.createdSprites++;
        }

        private static void ApplyBaseTextureImporterSettings(
            TextureImporter importer,
            BuildSpriteSettings settings,
            SpriteImportMode spriteMode,
            SpriteAlignment alignment,
            Vector2 pivot)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = spriteMode;
            importer.filterMode = settings.filterMode;
            importer.textureCompression = settings.compression;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            var tis = new TextureImporterSettings();
            importer.ReadTextureSettings(tis);
            tis.spriteMode = (int)spriteMode;
            tis.spritePixelsPerUnit = Mathf.Max(1f, settings.pixelsPerUnit);
            tis.spriteAlignment = (int)alignment;
            tis.spritePivot = pivot;
            tis.spriteMeshType = SpriteMeshType.Tight;
            tis.spriteExtrude = 1;
            tis.spriteGenerateFallbackPhysicsShape = true;
            tis.mipmapEnabled = false;
            tis.alphaIsTransparency = true;
            tis.npotScale = TextureImporterNPOTScale.None;
            tis.filterMode = settings.filterMode;
            importer.SetTextureSettings(tis);
        }

        private static int DetectEffectiveFrameCount(AnimationScanEntry entry)
        {
            var textures = new List<Texture2D>(entry.layers.Count);
            var pixelArrays = new List<Color32[]>(entry.layers.Count);

            try
            {
                foreach (LayerEntry layer in entry.layers)
                {
                    Texture2D tex = LoadPngUncompressed(layer.fullPath);
                    if (tex == null || tex.width != entry.imageWidth || tex.height != entry.imageHeight)
                    {
                        if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                        continue;
                    }
                    textures.Add(tex);
                    pixelArrays.Add(tex.GetPixels32());
                }

                if (pixelArrays.Count == 0)
                {
                    return entry.maxCols;
                }

                int count = CountNonEmptyFramesFromPixels(
                    pixelArrays,
                    entry.imageWidth,
                    entry.imageHeight,
                    entry.cellSize,
                    entry.rowCount,
                    entry.maxCols);

                return Mathf.Max(1, count);
            }
            finally
            {
                foreach (Texture2D tex in textures)
                {
                    if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                }
            }
        }

        private static int CountNonEmptyFramesFromPixels(
            List<Color32[]> layerPixels,
            int imageWidth,
            int imageHeight,
            int cellSize,
            int rowCount,
            int maxCols)
        {
            for (int col = maxCols - 1; col >= 0; col--)
            {
                if (!IsColumnEmptyAcrossAllLayers(layerPixels, imageWidth, imageHeight, cellSize, rowCount, col))
                {
                    return col + 1;
                }
            }
            return 1;
        }

        private static bool IsColumnEmptyAcrossAllLayers(
            List<Color32[]> layerPixels,
            int imageWidth,
            int imageHeight,
            int cellSize,
            int rowCount,
            int col)
        {
            int startX = col * cellSize;

            for (int layerIdx = 0; layerIdx < layerPixels.Count; layerIdx++)
            {
                Color32[] pixels = layerPixels[layerIdx];
                for (int pngRow = 0; pngRow < rowCount; pngRow++)
                {
                    int startY = imageHeight - (pngRow + 1) * cellSize;
                    for (int py = 0; py < cellSize; py++)
                    {
                        int rowOffset = (startY + py) * imageWidth + startX;
                        for (int px = 0; px < cellSize; px++)
                        {
                            if (pixels[rowOffset + px].a != 0)
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            return true;
        }

        private static int InferCellSize(string category, string animationName, int width, int height)
        {
            if (string.Equals(category, "custom", StringComparison.OrdinalIgnoreCase)
                || animationName.EndsWith("_128", StringComparison.OrdinalIgnoreCase))
            {
                if (width % 128 == 0 && height % 128 == 0)
                {
                    return 128;
                }
            }

            if (width % 64 == 0 && height % 64 == 0)
            {
                return 64;
            }

            if (height % 4 == 0 && width % (height / 4) == 0)
            {
                return height / 4;
            }

            return height;
        }

        private static string FormatSpriteName(string format, string animName, int pngRow, int rowCount, int frameIndex)
        {
            string dirName = rowCount == 4 && pngRow >= 0 && pngRow < DirectionNames.Length
                ? DirectionNames[pngRow]
                : "default";

            string result = string.IsNullOrWhiteSpace(format) ? "{anim}_{dir}_{frame}" : format.Trim();
            result = result.Replace("{anim}", animName);

            if (rowCount == 1)
            {
                result = result
                    .Replace("_{dir}", string.Empty)
                    .Replace("{dir}_", string.Empty)
                    .Replace("{dir}", dirName);
            }
            else
            {
                result = result.Replace("{dir}", dirName);
            }

            result = result.Replace("{frame}", frameIndex.ToString());
            return result;
        }

        private static Texture2D LoadPngUncompressed(string fullFilePath)
        {
            byte[] bytes = File.ReadAllBytes(fullFilePath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
            return tex;
        }

        private static void WritePngFromPixels(string fullFilePath, int width, int height, Color32[] pixels)
        {
            string dir = Path.GetDirectoryName(fullFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var outTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                outTex.SetPixels32(pixels);
                outTex.Apply(false, false);
                byte[] pngBytes = ImageConversion.EncodeToPNG(outTex);
                File.WriteAllBytes(fullFilePath, pngBytes);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static bool TryReadPngDimensions(string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (fs.Length < 24)
                {
                    return false;
                }

                byte[] header = new byte[24];
                int read = fs.Read(header, 0, 24);
                if (read < 24)
                {
                    return false;
                }

                // Kiểm tra chữ ký PNG: 89 50 4E 47
                if (header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
                {
                    return false;
                }

                width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                return width > 0 && height > 0;
            }
        }

        public static string NormalizeAssetFolderPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Trim().Replace('\\', '/').TrimEnd('/');
            if (string.Equals(p, "Assets", StringComparison.Ordinal) || p.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return p;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
            if (p.StartsWith(projectRoot + "/Assets", StringComparison.OrdinalIgnoreCase))
            {
                return p.Substring(projectRoot.Length + 1);
            }

            return string.Empty;
        }

        public static string ToAbsolutePath(string assetRelativePath)
        {
            string normalized = assetRelativePath.Replace('\\', '/');
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetFullPath(Path.Combine(projectRoot, normalized));
        }

        public static void EnsureAssetFolderExists(string assetFolderPath)
        {
            string normalized = NormalizeAssetFolderPath(assetFolderPath);
            if (string.IsNullOrEmpty(normalized)) return;

            string[] parts = normalized.Split('/');
            string current = parts[0]; // "Assets"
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

        private struct SpriteSliceDef
        {
            public string name;
            public Rect rect;
        }

        private class PendingImportTask
        {
            public string assetPath;
            public List<SpriteSliceDef> slices;
        }
    }
}
