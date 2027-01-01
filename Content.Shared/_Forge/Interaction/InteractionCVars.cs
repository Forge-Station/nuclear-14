using Robust.Shared.Configuration;

namespace Content.Shared._Forge.Interaction;

[CVarDefs]
public sealed class InteractionCVars
{
    public static readonly CVarDef<bool> Enabled =
        CVarDef.Create("particles.interaction_enabled", true, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<bool> ShowEffects =
        CVarDef.Create("particles.show_interactions", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> PickupScale =
        CVarDef.Create("particles.inhand_interaction_scale", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
