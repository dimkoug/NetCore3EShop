using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ShopProject.Api;

/// <summary>
/// For every request of the API: a list that is set to null is a mistake to report. Only lists, as strings say what is
/// required themselves.
/// </summary>
public sealed class RequiredLists : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var type = context.Key.ModelType;
        if (context.Key.MetadataKind != ModelMetadataKind.Property || !type.IsGenericType
            || type.GetGenericTypeDefinition() != typeof(List<>)) return;

        context.ValidationMetadata.IsRequired = true;
        context.ValidationMetadata.ValidatorMetadata.Add(new RequiredAttribute());
    }
}
