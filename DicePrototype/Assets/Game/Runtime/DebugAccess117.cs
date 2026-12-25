namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 (S2, F6): the one switch of the debug entrance (the password row on the settings page, the keys that show it, and
    /// the unlocking itself). It is off unless the build asks for it: the editor and Development builds have it, and so do the
    /// local look-at builds, which define DICE_DEBUG_ACCESS (V072DevBuild). The packages for players are neither, so there the
    /// row and the keys do nothing.
    /// </summary>
    public static class DebugAccess117
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DICE_DEBUG_ACCESS
        public static readonly bool BuiltIn = true;
#else
        public static readonly bool BuiltIn = false;
#endif
        /// <summary>Tests only: behave as a package for players in a build that has the entrance. It can only take away.</summary>
        public static bool AsPlayerPackage;
        public static bool Available => BuiltIn && !AsPlayerPackage;
    }
}
