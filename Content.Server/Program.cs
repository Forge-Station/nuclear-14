using Robust.Server;

namespace Content.Server
{
    internal static class Program
    {
        public static void Main(string[] args)
        {
#if FORGE_SECRETS && !FULL_RELEASE
            // Forge-Secrets: dev builds mount the secret resources of FalloutSecrets/ (bin/Content.Server -> ../../).
            // FORGE_SECRETS is set by the project file when that folder exists at build time.
            var options = new ServerOptions();
            options.MountOptions.DirMounts.Add("../../FalloutSecrets/Resources/");
            ContentStart.StartLibrary(args, options);
#else
            ContentStart.Start(args);
#endif
        }
    }
}
