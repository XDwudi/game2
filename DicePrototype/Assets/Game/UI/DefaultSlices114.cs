using UnityEngine;

namespace DiceCraft
{
    // Original and compact sprites deliberately share a name. Match the serialized original.
    public sealed class DefaultSlices114 : ScriptableObject
    {
        [SerializeField] private Sprite bevelSource, bevelCompact, chipSource, chipCompact;
        private static DefaultSlices114 mapping;

        public static Sprite Resolve(string name, Sprite source)
        {
            if (name != "ui_button_bevel" && name != "ui_chip_formula") return source;
            if (mapping == null) mapping = Resources.Load<DefaultSlices114>("DefaultSlices114");
            if (mapping == null) return source;
            if (source == mapping.bevelSource && mapping.bevelCompact != null) return mapping.bevelCompact;
            if (source == mapping.chipSource && mapping.chipCompact != null) return mapping.chipCompact;
            return source;
        }
    }
}
