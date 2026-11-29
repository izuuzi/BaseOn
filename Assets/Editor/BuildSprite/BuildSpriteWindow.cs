using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BaseOn.Editor.BuildSprite
{
    public class BuildSpriteWindow : EditorWindow
    {
        [SerializeField] private BuildSpriteSettings _settings = new BuildSpriteSettings();
        [SerializeField] private List<AnimationScanEntry> _scanResults = new List<AnimationScanEntry>();

        private Vector2 _scrollPos;
        private bool _outputManuallyEdited;
        private string _lastBuildSummary = string.Empty;
        private MessageType _lastBuildMessageType = MessageType.Info;

        [MenuItem("Tools/LPC/Build Sprite", false, 100)]
        public static void ShowWindow()
        {
            var window = GetWindow<BuildSpriteWindow>("Build Sprite");
            window.minSize = new Vector2(560f, 520f);
            window.Show();
        }

        [MenuItem("Assets/Build Sprite From Folder", false, 1000)]
        private static void OpenFromProjectFolder()
        {
            string selectedPath = GetSelectedAssetFolderPath();
            var window = GetWindow<BuildSpriteWindow>("Build Sprite");
            window.minSize = new Vector2(560f, 520f);
            window.SetSourceFolder(selectedPath, autoScan: true);
            window.Show();
        }

        [MenuItem("Assets/Build Sprite From Folder", true)]
        private static bool ValidateOpenFromProjectFolder()
        {
            return !string.IsNullOrEmpty(GetSelectedAssetFolderPath());
        }

        private void OnEnable()
        {
            if (_scanResults.Count == 0 && AssetDatabase.IsValidFolder(_settings.sourceFolderPath))
            {
                ScanFolder();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            DrawHeader();
            EditorGUILayout.Space(4);

            DrawFolderSection();
            EditorGUILayout.Space(6);

            DrawBuildOptionsSection();
            EditorGUILayout.Space(6);

            DrawImportSettingsSection();
            EditorGUILayout.Space(6);

            DrawActionBar();
            EditorGUILayout.Space(4);

            if (!string.IsNullOrEmpty(_lastBuildSummary))
            {
                EditorGUILayout.HelpBox(_lastBuildSummary, _lastBuildMessageType);
                EditorGUILayout.Space(4);
            }

            DrawPreviewSection();
        }

        private static void DrawHeader()
        {
            EditorGUILayout.LabelField("LPC Build Sprite Tool (v1.0)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Đọc các layer PNG trong thư mục LPC, cắt frame, ghép lớp theo zPos và xuất sprite vào Assets/Sprites.",
                EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawFolderSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Thư mục Nguồn & Đích", EditorStyles.boldLabel);

                // Source Folder (kéo thả DefaultAsset hoặc nhập path / Browse)
                DefaultAsset sourceObj = AssetDatabase.IsValidFolder(_settings.sourceFolderPath)
                    ? AssetDatabase.LoadAssetAtPath<DefaultAsset>(_settings.sourceFolderPath)
                    : null;

                EditorGUI.BeginChangeCheck();
                DefaultAsset newSourceObj = (DefaultAsset)EditorGUILayout.ObjectField(
                    new GUIContent("Source Folder (Asset)", "Kéo thả thư mục nhân vật (ví dụ: Assets/LPC/K9)"),
                    sourceObj,
                    typeof(DefaultAsset),
                    false);
                if (EditorGUI.EndChangeCheck() && newSourceObj != null)
                {
                    string assetPath = AssetDatabase.GetAssetPath(newSourceObj);
                    if (AssetDatabase.IsValidFolder(assetPath))
                    {
                        SetSourceFolder(assetPath, autoScan: true);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    string typedSource = EditorGUILayout.TextField("Source Path", _settings.sourceFolderPath);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SetSourceFolder(typedSource, autoScan: false);
                    }

                    if (GUILayout.Button("Browse...", GUILayout.Width(80)))
                    {
                        string startDir = Directory.Exists(BuildSpriteProcessor.ToAbsolutePath(_settings.sourceFolderPath))
                            ? BuildSpriteProcessor.ToAbsolutePath(_settings.sourceFolderPath)
                            : Application.dataPath;
                        string chosen = EditorUtility.OpenFolderPanel("Chọn thư mục nguồn LPC", startDir, string.Empty);
                        if (!string.IsNullOrEmpty(chosen))
                        {
                            string normalized = BuildSpriteProcessor.NormalizeAssetFolderPath(chosen);
                            if (!string.IsNullOrEmpty(normalized))
                            {
                                SetSourceFolder(normalized, autoScan: true);
                            }
                            else
                            {
                                EditorUtility.DisplayDialog("Build Sprite", "Thư mục nguồn phải nằm trong thư mục Assets/ của project.", "OK");
                            }
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    string typedOutput = EditorGUILayout.TextField("Output Path", _settings.outputFolderPath);
                    if (EditorGUI.EndChangeCheck())
                    {
                        _settings.outputFolderPath = typedOutput;
                        _outputManuallyEdited = true;
                    }

                    if (GUILayout.Button(new GUIContent("Auto", "Tự đặt đường dẫn Assets/Sprites/<TênNhânVật>"), GUILayout.Width(80)))
                    {
                        _outputManuallyEdited = false;
                        UpdateDefaultOutputPath();
                    }
                }
            }
        }

        private void DrawBuildOptionsSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Tùy chọn Cắt & Ghép", EditorStyles.boldLabel);

                _settings.outputMode = (OutputMode)EditorGUILayout.EnumPopup(
                    new GUIContent("Output Mode", "SpriteSheetPerAnimation: ghép thành 1 sheet mỗi animation.\nIndividualFramePngs: xuất từng frame PNG riêng."),
                    _settings.outputMode);

                _settings.layerSplitMode = (LayerSplitMode)EditorGUILayout.EnumPopup(
                    new GUIContent("Layer Split Mode", "Merged: ghép toàn bộ layer thành 1 ảnh.\nSplitBodyAndHead: tách riêng nhóm Body và nhóm Head vào 2 thư mục con."),
                    _settings.layerSplitMode);

                _settings.preserveSubfolders = EditorGUILayout.Toggle(
                    new GUIContent("Keep standard/custom Subfolders", "Giữ phân cấp thư mục standard/ và custom/ trong Assets/Sprites/..."),
                    _settings.preserveSubfolders);

                EditorGUI.BeginChangeCheck();
                _settings.trimEmptyTrailingFrames = EditorGUILayout.Toggle(
                    new GUIContent("Trim Empty Trailing Frames", "Tự động bỏ qua các cột hoàn toàn trong suốt ở cuối hàng."),
                    _settings.trimEmptyTrailingFrames);

                _settings.useCharacterJsonLayerOrder = EditorGUILayout.Toggle(
                    new GUIContent("Use character.json Order", "Ưu tiên thứ tự zPos từ character.json (và đặt shadow ở lớp dưới cùng)."),
                    _settings.useCharacterJsonLayerOrder);
                if (EditorGUI.EndChangeCheck() && AssetDatabase.IsValidFolder(_settings.sourceFolderPath))
                {
                    ScanFolder();
                }

                _settings.overwriteExisting = EditorGUILayout.Toggle(
                    new GUIContent("Overwrite Existing", "Ghi đè file PNG đã có trong thư mục đích."),
                    _settings.overwriteExisting);
            }
        }

        private void DrawImportSettingsSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Cấu hình Sprite Import", EditorStyles.boldLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _settings.pixelsPerUnit = EditorGUILayout.FloatField("Pixels Per Unit", _settings.pixelsPerUnit);
                    if (_settings.pixelsPerUnit < 1f) _settings.pixelsPerUnit = 1f;

                    if (GUILayout.Button("16", GUILayout.Width(30))) _settings.pixelsPerUnit = 16f;
                    if (GUILayout.Button("32", GUILayout.Width(30))) _settings.pixelsPerUnit = 32f;
                    if (GUILayout.Button("64", GUILayout.Width(30))) _settings.pixelsPerUnit = 64f;
                    if (GUILayout.Button("100", GUILayout.Width(36))) _settings.pixelsPerUnit = 100f;
                }

                _settings.filterMode = (FilterMode)EditorGUILayout.EnumPopup("Filter Mode", _settings.filterMode);
                _settings.compression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Compression", _settings.compression);

                _settings.pivotPreset = (PivotPreset)EditorGUILayout.EnumPopup("Pivot Preset", _settings.pivotPreset);
                if (_settings.pivotPreset == PivotPreset.Custom)
                {
                    _settings.customPivot = EditorGUILayout.Vector2Field("Custom Pivot", _settings.customPivot);
                }

                _settings.spriteNameFormat = EditorGUILayout.TextField(
                    new GUIContent("Sprite Name Format", "Hỗ trợ {anim}, {dir} (up/left/down/right), {frame}."),
                    _settings.spriteNameFormat);
            }
        }

        private void DrawActionBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Folder", GUILayout.Height(30)))
                {
                    ScanFolder();
                }

                bool canBuild = _scanResults.Exists(e => e.enabled && !e.hasError);
                using (new EditorGUI.DisabledScope(!canBuild))
                {
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.35f, 0.8f, 0.45f);
                    if (GUILayout.Button("Build Sprites", GUILayout.Height(30)))
                    {
                        ExecuteBuild();
                    }
                    GUI.backgroundColor = prevBg;
                }

                if (GUILayout.Button(new GUIContent("Setup Body & Head", "Tạo Animator riêng cho Body và Head (Idle & Walk) và gắn lên Player"), GUILayout.Height(30), GUILayout.Width(145)))
                {
                    DualLayerCharacterSetup.SetupDualLayerCharacter(_settings.sourceFolderPath, _settings.outputFolderPath, string.Empty, _settings.pixelsPerUnit);
                }
            }
        }

        private void DrawPreviewSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    int selectedCount = 0;
                    foreach (AnimationScanEntry item in _scanResults)
                    {
                        if (item.enabled && !item.hasError) selectedCount++;
                    }

                    EditorGUILayout.LabelField($"Danh sách Animation ({selectedCount}/{_scanResults.Count} đã chọn)", EditorStyles.boldLabel);

                    if (GUILayout.Button("Select All", GUILayout.Width(80)))
                    {
                        foreach (AnimationScanEntry item in _scanResults)
                        {
                            if (!item.hasError) item.enabled = true;
                        }
                    }

                    if (GUILayout.Button("Select None", GUILayout.Width(85)))
                    {
                        foreach (AnimationScanEntry item in _scanResults)
                        {
                            item.enabled = false;
                        }
                    }
                }

                if (_scanResults.Count == 0)
                {
                    EditorGUILayout.HelpBox("Chưa tìm thấy animation nào. Hãy chọn đúng thư mục nhân vật LPC (ví dụ Assets/LPC/K9) rồi bấm Scan Folder.", MessageType.Info);
                    return;
                }

                _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
                foreach (AnimationScanEntry entry in _scanResults)
                {
                    DrawAnimationRow(entry);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private static void DrawAnimationRow(AnimationScanEntry entry)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(entry.hasError))
                    {
                        entry.enabled = EditorGUILayout.Toggle(entry.enabled, GUILayout.Width(18));
                    }

                    string title = string.Equals(entry.category, "direct", System.StringComparison.OrdinalIgnoreCase)
                        ? entry.animationName
                        : $"{entry.category}/{entry.animationName}";

                    entry.expanded = EditorGUILayout.Foldout(entry.expanded, title, true, EditorStyles.foldoutHeader);

                    GUILayout.FlexibleSpace();
                    GUIStyle statusStyle = new GUIStyle(EditorStyles.miniLabel);
                    if (entry.hasError)
                    {
                        statusStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);
                    }
                    EditorGUILayout.LabelField(entry.statusMessage, statusStyle, GUILayout.Width(250));
                }

                if (entry.expanded)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.LabelField($"Kích thước gốc: {entry.imageWidth} x {entry.imageHeight}", EditorStyles.miniLabel);
                    EditorGUILayout.LabelField("Thứ tự layer (dưới -> trên):", EditorStyles.miniBoldLabel);
                    foreach (LayerEntry layer in entry.layers)
                    {
                        EditorGUILayout.LabelField($"[{layer.sortingOrder:000}] {layer.fileName}  ({layer.sourceNote})", EditorStyles.miniLabel);
                    }
                    EditorGUI.indentLevel--;
                }
            }
        }

        private void SetSourceFolder(string assetPath, bool autoScan)
        {
            _settings.sourceFolderPath = assetPath;
            if (!_outputManuallyEdited)
            {
                UpdateDefaultOutputPath();
            }

            if (autoScan)
            {
                ScanFolder();
            }
        }

        private void UpdateDefaultOutputPath()
        {
            string normalized = BuildSpriteProcessor.NormalizeAssetFolderPath(_settings.sourceFolderPath);
            if (!string.IsNullOrEmpty(normalized))
            {
                string folderName = Path.GetFileName(normalized.TrimEnd('/'));
                if (!string.IsNullOrEmpty(folderName) && !string.Equals(folderName, "Assets", System.StringComparison.Ordinal))
                {
                    _settings.outputFolderPath = $"Assets/Sprites/Characters/{folderName}";
                    return;
                }
            }

            _settings.outputFolderPath = "Assets/Sprites/Characters";
        }

        private void ScanFolder()
        {
            _lastBuildSummary = string.Empty;
            _scanResults = BuildSpriteProcessor.ScanSourceFolder(_settings.sourceFolderPath, _settings);
            Repaint();
        }

        private void ExecuteBuild()
        {
            BuildReport report = BuildSpriteProcessor.Build(_scanResults, _settings);

            var sb = new StringBuilder();
            if (report.cancelled)
            {
                sb.Append($"Đã hủy giữa chừng. Đã xử lý {report.processedAnimations} animation, tạo {report.createdFiles} file ({report.createdSprites} sprite).");
                _lastBuildMessageType = MessageType.Warning;
            }
            else if (report.errors.Count > 0)
            {
                sb.Append($"Hoàn tất với {report.errors.Count} lỗi. Đã xử lý {report.processedAnimations} animation, tạo {report.createdFiles} file ({report.createdSprites} sprite).");
                _lastBuildMessageType = MessageType.Error;
            }
            else if (report.warnings.Count > 0)
            {
                sb.Append($"Hoàn tất ({report.warnings.Count} cảnh báo): {report.processedAnimations} animation, {report.createdFiles} file PNG, {report.createdSprites} sprite.");
                _lastBuildMessageType = MessageType.Warning;
            }
            else
            {
                sb.Append($"Thành công: đã build {report.processedAnimations} animation -> {report.createdFiles} file PNG ({report.createdSprites} sprite) tại '{_settings.outputFolderPath}'.");
                _lastBuildMessageType = MessageType.Info;
            }

            _lastBuildSummary = sb.ToString();
            Debug.Log($"[BuildSprite] {_lastBuildSummary}");

            foreach (string warn in report.warnings)
            {
                Debug.LogWarning($"[BuildSprite] {warn}");
            }
            foreach (string err in report.errors)
            {
                Debug.LogError($"[BuildSprite] {err}");
            }

            // Highlight thư mục output trong Project window để tiện kiểm tra ngay.
            string normalizedOutput = BuildSpriteProcessor.NormalizeAssetFolderPath(_settings.outputFolderPath);
            if (!string.IsNullOrEmpty(normalizedOutput) && AssetDatabase.IsValidFolder(normalizedOutput))
            {
                Object outObj = AssetDatabase.LoadAssetAtPath<Object>(normalizedOutput);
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
