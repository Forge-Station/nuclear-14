using Robust.Shared.GameObjects;

namespace Content.Server.Entry
{
    /// <summary>
    /// Forge-Secrets: components from the secret assemblies (FalloutSecrets) that public prototypes name.
    /// When the secrets are not built, these are ignored instead of failing the prototype load.
    /// </summary>
    public static class SecretComponents
    {
        public static readonly string[] List =
        {
            // CrystallEdge z-levels
            "CEZPhysics",
            "CEZSupport",
            "CEZLevelGhostMover",
            "CEZLevelHighGround",
        };

        public static void IgnoreMissing(IComponentFactory factory)
        {
            foreach (var name in List)
            {
                if (factory.GetComponentAvailability(name) == ComponentAvailability.Unknown)
                    factory.RegisterIgnore(name);
            }
        }
    }
}
