using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace AssemblyPlatform.Data;

/// <summary>
/// Stores every <see cref="Guid"/> key as given. EF Core would replace an all-zero one, and then a
/// repeated request would not find its earlier record.
/// </summary>
internal sealed class KeepGivenIds : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        var ids = modelBuilder.Metadata.GetEntityTypes()
            .SelectMany(entity => entity.FindPrimaryKey()?.Properties ?? [])
            .Where(property => property.ClrType == typeof(Guid));
        foreach (var id in ids)
        {
            id.SetValueGenerated(ValueGenerated.Never);
        }
    }
}
