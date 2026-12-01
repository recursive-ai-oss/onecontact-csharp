namespace OneContact.Eval.Extract;

/// <summary>Registers the Tier 1 + Tier 2 model (ONECONTACT_MODELS_MODEL) and the accurate-tier model (ONECONTACT_ACCURATE_MODEL), as a project referencing both packages would have them.</summary>
internal static class ModelLoader
{
    internal static void RegisterFromEnvironment()
    {
        using FileStream fast = File.OpenRead(Environment.GetEnvironmentVariable("ONECONTACT_MODELS_MODEL") ?? throw new InvalidOperationException("Set ONECONTACT_MODELS_MODEL."));
        var superset = RecursiveAI.OneContact.Models.Superset.SupersetModel.Load(fast);
        RecursiveAI.OneContact.Models.ContactModels.Register(RecursiveAI.OneContact.Models.Superset.SupersetModel.PackageId, 2, superset, superset, superset);
        using FileStream acc = File.OpenRead(Environment.GetEnvironmentVariable("ONECONTACT_ACCURATE_MODEL") ?? throw new InvalidOperationException("Set ONECONTACT_ACCURATE_MODEL."));
        var accurate = RecursiveAI.OneContact.Models.Accurate.AccurateModel.Load(acc);
        RecursiveAI.OneContact.Models.ContactModels.Register(RecursiveAI.OneContact.Models.Accurate.AccurateModel.PackageId, 3, accurate, accurate, accurate, normalizationRank: 0);
    }
}
