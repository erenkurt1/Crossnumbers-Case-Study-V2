using System;
using System.Collections.Generic;
using Crossnumbers.Data;
using UnityEngine;

namespace Crossnumbers.Core
{
    public sealed class LevelManager
    {
        private readonly List<PuzzleLevelDefinition> _levels = new();
        private int _currentIndex;

        public PuzzleLevelDefinition CurrentLevel => _levels.Count > 0 ? _levels[_currentIndex] : null;

        public void LoadAll(string resourcePath = "Levels/levels")
        {
            var textAsset = Resources.Load<TextAsset>(resourcePath);
            if (textAsset == null) throw new InvalidOperationException($"Cannot load level resource: {resourcePath}");

            var collection = JsonUtility.FromJson<PuzzleLevelCollection>(textAsset.text);
            if (collection?.levels == null || collection.levels.Length == 0) throw new InvalidOperationException("No levels found in level collection.");

            _levels.Clear();
            foreach (var level in collection.levels)
            {
                PuzzleIntegrityValidator.ValidateLevelDefinition(level);
                _levels.Add(level);
            }
            _currentIndex = 0;
        }

        public PuzzleLevelDefinition GetLevel(int index)
        {
            if (_levels.Count == 0) return null;
            _currentIndex = Mathf.Clamp(index, 0, _levels.Count - 1);
            return _levels[_currentIndex];
        }

        public PuzzleLevelDefinition Next() => GetLevel(_currentIndex + 1);
        public PuzzleLevelDefinition Previous() => GetLevel(_currentIndex - 1);
    }
}
