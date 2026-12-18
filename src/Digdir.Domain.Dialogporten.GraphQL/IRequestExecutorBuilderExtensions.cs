using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.Common;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.DialogById;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.DialogLookup;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.LabelAssignmentLog;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.MutationTypes;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.SearchDialogs;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.ServiceResourceMetadata;
using HotChocolate.Execution.Configuration;

namespace Digdir.Domain.Dialogporten.GraphQL;

internal static class IRequestExecutorBuilderExtensions
{
    internal static IRequestExecutorBuilder AddErrorTypes(this IRequestExecutorBuilder builder)
    {
        var errorInterfaces = new[]
        {
            typeof(IBulkSetSystemLabelError),
            typeof(ISetSystemLabelError),
            typeof(ISearchDialogError),
            typeof(IDialogByIdError),
            typeof(IDialogLookupError),
            typeof(ILabelAssignmentLogError)
        };

        var errorTypes = typeof(ServiceCollectionExtensions).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && errorInterfaces
                .Any(i => i.IsAssignableFrom(t)) && t.IsClass)
            .ToList();

        return errorTypes.Aggregate(builder, (current, type) => current.AddType(type));
    }

    /// <summary>
    /// Register custom global GraphQl types
    /// - LocalizationType: Registers <see cref="LocalizationDto"/> under the name "Localization".
    ///   This allows for re-using the same localization dto in GraphQl and WebApi, but under a different name.
    /// </summary>
    internal static IRequestExecutorBuilder AddGlobalTypes(this IRequestExecutorBuilder builder) =>
        builder
            .AddType<LocalizationType>();

    internal static IRequestExecutorBuilder AddServiceResourceMetadataTypes(this IRequestExecutorBuilder builder) =>
        builder
            .AddType<ServiceResourceMetadataType>()
            .AddType<ServiceResourceMetadataItemType>()
            .AddType<ServiceResourceMetadataServiceResourceType>()
            .AddType<ServiceResourceMetadataRoleType>()
            .AddType<ServiceResourceMetadataAccessPackageType>()
            .AddType<ServiceResourceMetadataServiceOwnerType>()
            .AddType<ServiceResourceMetadataLinksType>();
}
