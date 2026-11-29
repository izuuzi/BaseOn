using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BaseOn.Editor.BuildAnimation
{
    public class BuildAnimationWindow : EditorWindow
    {
        [SerializeField] private BuildAnimationSettings _settings = new BuildAnimationSettings();
        [SerializeField] private List<AnimationBuildEntry> _entries = new List<AnimationBuildEntry>();

        private Vector2 _scrollPos;
        private bool _outputManuallyEdited;
        private string _lastSummary = string.Empty;
        private MessageType _lastMessageType = MessageType.Info;

        [MenuItem("Tools/LPC/Build Animation", false, 110)]
        public static void ShowWindow()
        {
            var window = GetWindow<BuildAnimationWindow>("Build Animation");
            window.minSize = new Vector2(600f, 540f);
            window.Show();
        }

        [MenuItem("Assets/Build Animation From Folder", false, 1010)]
        private static void OpenFromProjectFolder()
        {
            string selectedPath = GetSelectedAssetFolderPath();
            var window = GetWindow<BuildAnimationWindow>("Build Animation");
            window.minSize = new Vector2(600f, 540f);
            window.SetSpritesFolder(selectedPath, autoScan: true);
            window.Show();
        }

        [MenuItem("Assets/Build Animation From Folder", true)]
        private static bool ValidateOpenFromProjectFolder()
        {
            return !string.IsNullOrEmpty(GetSelectedAssetFolderPath());
        }

        private void OnEnable()
        {
            if (_entries.Count == 0 && AssetDatabase.IsValidFolder(_settings.spritesFolderPath))
            {
                ScanFolder(preserveSelection: false);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            DrawHeader();
            EditorGUILayout.Space(4);

            DrawPathsAndModeSection();
            EditorGUILayout.Space(6);

            DrawActionBar();
            EditorGUILayout.Space(4);

            if (!string.IsNullOrEmpty(_lastSummary))
            {
                EditorGUILayout.HelpBox(_lastSummary, _lastMessageType);
                EditorGUILayout.Space(4);
            }

            DrawEntriesSection();
        }

        private static void DrawHeader()
        {
            EditorGUILayout.LabelField("LPC Build Animation Tool (v1.0)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Nhập các sprite sheet hoặc đoạn sprite rời và xuất thành AnimationClip (.anim) theo từng hướng vào thư mục chỉ định.",
                EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawPathsAndModeSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Cấu hình Nguồn, Đích & Chế độ", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                _settings.layerMode = (AnimationLayerMode)EditorGUILayout.EnumPopup(
                    new GUIContent("Layer Mode", "Merged: xuất thẳng vào Output Folder.\nSplitBodyAndHead: tách 2 thư mục con Body/ và Head/ giống cấu trúc Animations/K9."),
                    _settings.layerMode);
                if (EditorGUI.EndChangeCheck())
                {
                    if (AssetDatabase.IsValidFolder(_settings.spritesFolderPath))
                    {
                        ScanFolder(preserveSelection: false);
                    }
                }

                // Sprites Folder
                DefaultAsset spritesFolderObj = AssetDatabase.IsValidFolder(_settings.spritesFolderPath)
                    ? AssetDatabase.LoadAssetAtPath<DefaultAsset>(_settings.spritesFolderPath)
                    : null;

                EditorGUI.BeginChangeCheck();
                DefaultAsset newSpritesObj = (DefaultAsset)EditorGUILayout.ObjectField(
                    new GUIContent("Sprites Folder (Asset)", "Kéo thả thư mục sprites (ví dụ: Assets/Sprites/K9)"),
                    spritesFolderObj,
                    typeof(DefaultAsset),
                    false);
                if (EditorGUI.EndChangeCheck() && newSpritesObj != null)
                {
                    string assetPath = AssetDatabase.GetAssetPath(newSpritesObj);
                    if (AssetDatabase.IsValidFolder(assetPath))
                    {
                        SetSpritesFolder(assetPath, autoScan: true);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    string typedSprites = EditorGUILayout.TextField("Sprites Path", _settings.spritesFolderPath);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SetSpritesFolder(typedSprites, autoScan: false);
                    }

                    if (GUILayout.Button("Browse...", GUILayout.Width(80)))
                    {
                        string startDir = Directory.Exists(BuildAnimationProcessor.ToAbsolutePath(_settings.spritesFolderPath))
                            ? BuildAnimationProcessor.ToAbsolutePath(_settings.spritesFolderPath)
                            : Application.dataPath;
                        string chosen = EditorUtility.OpenFolderPanel("Chọn thư mục Sprites", startDir, string.Empty);
                        if (!string.IsNullOrEmpty(chosen))
                        {
                            string normalized = BuildAnimationProcessor.NormalizeAssetFolderPath(chosen);
                            if (!string.IsNullOrEmpty(normalized))
                            {
                                SetSpritesFolder(normalized, autoScan: true);
                            }
                            else
                            {
                                EditorUtility.DisplayDialog("Build Animation", "Thư mục phải nằm trong Assets/ của project.", "OK");
                            }
                        }
                    }
                }

                // Output Folder
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    string typedOut = EditorGUILayout.TextField("Output Folder", _settings.outputFolderPath);
                    if (EditorGUI.EndChangeCheck())
                    {
                        _settings.outputFolderPath = typedOut;
                        _outputManuallyEdited = true;
                    }

                    if (GUILayout.Button(new GUIContent("Auto", "Tự đặt Assets/Animations/<TênNhânVật>"), GUILayout.Width(80)))
                    {
                        _outputManuallyEdited = false;
                        UpdateDefaultOutputAndName();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _settings.characterName = EditorGUILayout.TextField("Character Name", _settings.characterName);
                    _settings.useCharacterPrefix = EditorGUILayout.ToggleLeft("Prefix tên nhân vật", _settings.useCharacterPrefix, GUILayout.Width(140));
                }

                _settings.overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", _settings.overwriteExisting);
            }
        }

        private void DrawActionBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Sprites Folder", GUILayout.Height(30)))
                {
                    ScanFolder(preserveSelection: true);
                }

                if (GUILayout.Button("+ Add Sheet", GUILayout.Height(30), GUILayout.Width(100)))
                {
                    var entry = BuildAnimationProcessor.CreatePresetEntry("CustomAnim", AnimationInputType.SpriteSheetTexture);
                    BuildAnimationProcessor.ValidateEntry(entry, _settings.layerMode);
                    _entries.Add(entry);
                }

                if (GUILayout.Button("+ Add Segment", GUILayout.Height(30), GUILayout.Width(115)))
                {
                    var entry = BuildAnimationProcessor.CreatePresetEntry("Segment", AnimationInputType.ManualSpriteSegment);
                    entry.expanded = true;
                    BuildAnimationProcessor.ValidateEntry(entry, _settings.layerMode);
                    _entries.Add(entry);
                }

                bool canBuild = _entries.Exists(e => e != null && e.enabled && !e.hasError);
                using (new EditorGUI.DisabledScope(!canBuild))
                {
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.35f, 0.8f, 0.45f);
                    if (GUILayout.Button("Build Animations", GUILayout.Height(30)))
                    {
                        ExecuteBuild();
                    }
                    GUI.backgroundColor = prevBg;
                }
            }
        }

        private void DrawEntriesSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    int selectedCount = 0;
                    foreach (AnimationBuildEntry item in _entries)
                    {
                        if (item.enabled && !item.hasError) selectedCount++;
                    }

                    EditorGUILayout.LabelField($"Danh sách Animation ({selectedCount}/{_entries.Count} đã chọn)", EditorStyles.boldLabel);

                    if (GUILayout.Button("Select All", GUILayout.Width(80)))
                    {
                        foreach (AnimationBuildEntry item in _entries)
                        {
                            if (!item.hasError) item.enabled = true;
                        }
                    }

                    if (GUILayout.Button("Select None", GUILayout.Width(85)))
                    {
                        foreach (AnimationBuildEntry item in _entries)
                        {
                            item.enabled = false;
                        }
                    }
                }

                if (_entries.Count == 0)
                {
                    EditorGUILayout.HelpBox("Chưa có mục nào. Chọn thư mục Sprites rồi bấm 'Scan Sprites Folder' hoặc bấm '+ Add Sheet' / '+ Add Segment'.", MessageType.Info);
                    return;
                }

                _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (DrawEntryRow(_entries[i], i))
                    {
                        _entries.RemoveAt(i);
                        break;
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private bool DrawEntryRow(AnimationBuildEntry entry, int index)
        {
            bool removeRequested = false;

            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    entry.enabled = EditorGUILayout.Toggle(entry.enabled, GUILayout.Width(18));

                    string label = string.IsNullOrEmpty(entry.sourceName) ? $"Entry {index + 1}" : entry.sourceName;
                    entry.expanded = EditorGUILayout.Foldout(entry.expanded, label, true, EditorStyles.foldoutHeader);

                    GUILayout.Label("→", GUILayout.Width(16));
                    entry.outputAnimName = EditorGUILayout.TextField(entry.outputAnimName, GUILayout.Width(110));

                    GUILayout.Label("FPS:", GUILayout.Width(30));
                    entry.fps = EditorGUILayout.FloatField(entry.fps, GUILayout.Width(38));
                    if (entry.fps < 1f) entry.fps = 1f;

                    entry.loopTime = EditorGUILayout.ToggleLeft("Loop", entry.loopTime, GUILayout.Width(50));

                    GUILayout.FlexibleSpace();

                    GUIStyle statusStyle = new GUIStyle(EditorStyles.miniLabel);
                    if (entry.hasError)
                    {
                        statusStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);
                    }
                    EditorGUILayout.LabelField(entry.statusMessage, statusStyle, GUILayout.Width(160));

                    if (GUILayout.Button("X", GUILayout.Width(22)))
                    {
                        removeRequested = true;
                    }
                }

                if (entry.expanded)
                {
                    EditorGUI.indentLevel++;
                    EditorGUI.BeginChangeCheck();

                    entry.inputType = (AnimationInputType)EditorGUILayout.EnumPopup("Input Type", entry.inputType);

                    if (entry.inputType == AnimationInputType.SpriteSheetTexture)
                    {
                        if (_settings.layerMode == AnimationLayerMode.SplitBodyAndHead)
                        {
                            entry.bodyTexture = (Texture2D)EditorGUILayout.ObjectField("Body Sprite Sheet", entry.bodyTexture, typeof(Texture2D), false);
                            entry.headTexture = (Texture2D)EditorGUILayout.ObjectField("Head Sprite Sheet", entry.headTexture, typeof(Texture2D), false);
                        }
                        else
                        {
                            entry.mergedTexture = (Texture2D)EditorGUILayout.ObjectField("Sprite Sheet", entry.mergedTexture, typeof(Texture2D), false);
                        }
                    }
                    else
                    {
                        entry.manualDirection = EditorGUILayout.TextField(
                            new GUIContent("Direction Suffix", "Ví dụ: up, down, left, right (hoặc để trống nếu không phân hướng)"),
                            entry.manualDirection);

                        if (_settings.layerMode == AnimationLayerMode.SplitBodyAndHead)
                        {
                            DrawSpriteListField("Body Sprites", entry.manualBodySprites);
                            DrawSpriteListField("Head Sprites", entry.manualHeadSprites);
                        }
                        else
                        {
                            DrawSpriteListField("Sprites", entry.manualMergedSprites);
                        }
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        entry.startFrame = EditorGUILayout.IntField(new GUIContent("Start Frame", "Frame bắt đầu (0-based)"), entry.startFrame);
                        entry.endFrame = EditorGUILayout.IntField(new GUIContent("End Frame", "-1 = lấy đến frame cuối"), entry.endFrame);
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        BuildAnimationProcessor.ValidateEntry(entry, _settings.layerMode);
                    }

                    EditorGUI.indentLevel--;
                }
            }

            return removeRequested;
        }

        private static void DrawSpriteListField(string label, List<Sprite> list)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{label} ({list.Count})", EditorStyles.miniBoldLabel);
                if (GUILayout.Button("+", GUILayout.Width(24)))
                {
                    list.Add(null);
                }
                if (GUILayout.Button("-", GUILayout.Width(24)) && list.Count > 0)
                {
                    list.RemoveAt(list.Count - 1);
                }
            }

            for (int i = 0; i < list.Count; i++)
            {
                list[i] = (Sprite)EditorGUILayout.ObjectField($"Frame {i}", list[i], typeof(Sprite), false);
            }
            EditorGUILayout.EndVertical();
        }

        private void SetSpritesFolder(string assetPath, bool autoScan)
        {
            _settings.spritesFolderPath = assetPath;
            if (!_outputManuallyEdited)
            {
                UpdateDefaultOutputAndName();
            }

            if (autoScan)
            {
                ScanFolder(preserveSelection: false);
            }
        }

        private void UpdateDefaultOutputAndName()
        {
            string normalized = BuildAnimationProcessor.NormalizeAssetFolderPath(_settings.spritesFolderPath);
            if (!string.IsNullOrEmpty(normalized))
            {
                string folderName = Path.GetFileName(normalized.TrimEnd('/'));
                if (!string.IsNullOrEmpty(folderName) && !string.Equals(folderName, "Assets", System.StringComparison.OrdinalIgnoreCase))
                {
                    _settings.characterName = folderName;
                    _settings.outputFolderPath = $"Assets/Animations/{folderName}";
                    return;
                }
            }

            _settings.outputFolderPath = "Assets/Animations";
        }

        private void ScanFolder(bool preserveSelection)
        {
            var prevEnabled = new Dictionary<string, bool>(System.StringComparer.OrdinalIgnoreCase);
            if (preserveSelection)
            {
                foreach (AnimationBuildEntry oldEntry in _entries)
                {
                    if (!string.IsNullOrEmpty(oldEntry.sourceName))
                    {
                        prevEnabled[oldEntry.sourceName] = oldEntry.enabled;
                    }
                }
            }

            _lastSummary = string.Empty;
            _entries = BuildAnimationProcessor.ScanSpritesFolder(_settings);

            if (preserveSelection && prevEnabled.Count > 0)
            {
                foreach (AnimationBuildEntry entry in _entries)
                {
                    if (prevEnabled.TryGetValue(entry.sourceName, out bool wasEnabled))
                    {
                        entry.enabled = wasEnabled;
                    }
                }
            }

            Repaint();
        }

        private void ExecuteBuild()
        {
            AnimationBuildReport report = BuildAnimationProcessor.Build(_entries, _settings);

            var sb = new StringBuilder();
            if (report.errors.Count > 0)
            {
                sb.Append($"Lỗi: {string.Join(" | ", report.errors)}");
                _lastMessageType = MessageType.Error;
            }
            else if (report.warnings.Count > 0)
            {
                sb.Append($"Hoàn tất ({report.warnings.Count} cảnh báo): xử lý {report.processedEntries} mục, tạo/cập nhật {report.createdOrUpdatedClips} clip, bỏ qua {report.skippedClips} clip.");
                _lastMessageType = MessageType.Warning;
            }
            else
            {
                sb.Append($"Thành công: đã xử lý {report.processedEntries} mục -> tạo/cập nhật {report.createdOrUpdatedClips} AnimationClip tại '{_settings.outputFolderPath}' (bỏ qua {report.skippedClips}).");
                _lastMessageType = MessageType.Info;
            }

            _lastSummary = sb.ToString();
            Debug.Log($"[BuildAnimation] {_lastSummary}");

            foreach (string warn in report.warnings)
            {
                Debug.LogWarning($"[BuildAnimation] {warn}");
            }
            foreach (string err in report.errors)
            {
                Debug.LogError($"[BuildAnimation] {err}");
            }

            string normalizedOut = BuildAnimationProcessor.NormalizeAssetFolderPath(_settings.outputFolderPath);
            if (!string.IsNullOrEmpty(normalizedOut) && AssetDatabase.IsValidFolder(normalizedOut))
            {
                Object outObj = AssetDatabase.LoadAssetAtPath<Object>(normalizedOut);
                if (outObj != null)
                {
                    EditorGUIUtility.PingObject(outObj);
                }
            }
        }

        private static string GetSelectedAssetFolderPath()
        {
            Object active = Selection.activeObject;
            if (active == null) return string.Empty;

            string path = AssetDatabase.GetAssetPath(active);
            return AssetDatabase.IsValidFolder(path) ? path : string.Empty;
        }
    }
}
