using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ledgefall.UnityHost
{
    /// <summary>
    /// Optional artwork. Create one in Assets/Resources named "ArtPack" and list sprites by body-part key, such as
    /// "kestra/torso" or "bram/head". Listed parts replace the built-in shapes; everything else stays as it is.
    /// Draw sprites facing right, filling their rectangle.
    /// </summary>
    [CreateAssetMenu(menuName = "Ledgefall/Art Pack")]
    public sealed class ArtPack : ScriptableObject
    {
        [Serializable]
        public struct Part
        {
            public string key;
            public Sprite sprite;
            [Tooltip("1 = exactly covers the shape it replaces.")] public float scale;
        }

        public List<Part> parts = new List<Part>();

        public Dictionary<string, Part> Index()
        {
            var map = new Dictionary<string, Part>();
            foreach (var p in parts) if (!string.IsNullOrEmpty(p.key) && p.sprite != null) map[p.key] = p;
            return map;
        }
    }
}
