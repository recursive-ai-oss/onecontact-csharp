using System.Runtime.CompilerServices;
using RecursiveAI.OneContact.Models;
using RecursiveAI.OneContact.Models.Accurate;
using RecursiveAI.OneContact.Models.Superset;

namespace OneContact.Eval.ModelsMixed;

/// <summary>Registers the Tier 1 + Tier 2 pipeline (ONECONTACT_MODELS_MODEL) and the accurate-tier pipeline (ONECONTACT_ACCURATE_MODEL), as the two packages' registration files would.</summary>
internal static class LoadModel
{
    [ModuleInitializer]
    internal static void Register()
    {
        using FileStream fast = File.OpenRead(Environment.GetEnvironmentVariable("ONECONTACT_MODELS_MODEL") ?? throw new InvalidOperationException("Set ONECONTACT_MODELS_MODEL."));
        SupersetModel superset = SupersetModel.Load(fast);
        ContactModels.Register(SupersetModel.PackageId, 2, superset, superset, superset);
        using FileStream acc = File.OpenRead(Environment.GetEnvironmentVariable("ONECONTACT_ACCURATE_MODEL") ?? throw new InvalidOperationException("Set ONECONTACT_ACCURATE_MODEL."));
        AccurateModel accurate = AccurateModel.Load(acc);
        ContactModels.Register(AccurateModel.PackageId, 3, accurate, accurate, accurate, normalizationRank: 0);
    }
}
