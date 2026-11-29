using System;
using System.Collections.Generic;
using UnityEngine;

namespace BaseOn.Editor.BuildAnimation
{
    public enum AnimationLayerMode
    {
        Merged = 0,
        SplitBodyAndHead = 1
    }

    public enum AnimationInputType
    {
        SpriteSheetTexture = 0,
        ManualSpriteSegment = 1
    }

    [Serializable]
    public class BuildAnimationSettings
    {
        public AnimationLayerMode layerMode = AnimationLayerMode.SplitBodyAndHead;
        public string spritesFolderPath = "Assets/Sprites/Characters/K9";
        public string outputFolderPath = "Assets/Animations/K9";
        public string characterName = "K9";
        public bool overwriteExisting = true;
        public bool useCharacterPrefix = true;
    }

    [Serializable]
    public class AnimationBuildEntry
    {
        public bool enabled = true;
        public bool expanded = false;
        public AnimationInputType inputType = AnimationInputType.SpriteSheetTexture;

        public string sourceName = string.Empty;
        public string outputAnimName = string.Empty;
        public float fps = 10f;
        public bool loopTime = true;

        // Dùng cho SpriteSheetTexture
        public Texture2D mergedTexture;
        public Texture2D bodyTexture;
        public Texture2D headTexture;

        // Cắt đoạn frame trên sheet (-1 = lấy đến hết)
        public int startFrame = 0;
        public int endFrame = -1;

        // Dùng cho ManualSpriteSegment (nhập trực tiếp danh sách sprites rời)
        public string manualDirection = "down";
        public List<Sprite> manualMergedSprites = new List<Sprite>();
        public List<Sprite> manualBodySprites = new List<Sprite>();
        public List<Sprite> manualHeadSprites = new List<Sprite>();

        public string statusMessage = string.Empty;
        public bool hasError = false;
    }

    public class AnimationBuildReport
    {
        public int processedEntries;
        public int createdOrUpdatedClips;
        public int skippedClips;
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> errors = new List<string>();
    }
}
