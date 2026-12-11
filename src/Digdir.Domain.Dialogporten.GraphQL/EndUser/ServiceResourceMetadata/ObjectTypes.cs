using Digdir.Domain.Dialogporten.Application.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.ServiceResources.Queries.Search;

namespace Digdir.Domain.Dialogporten.GraphQL.EndUser.ServiceResourceMetadata;

public sealed class ServiceResourceMetadataType : ObjectType<SearchAuthorizedServiceResourcesDto>
{
    protected override void Configure(IObjectTypeDescriptor<SearchAuthorizedServiceResourcesDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadata");
}

public sealed class ServiceResourceMetadataItemType : ObjectType<ServiceResourceMetadataItemDto>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceResourceMetadataItemDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataItem");
}

public sealed class ServiceResourceMetadataServiceResourceType : ObjectType<ServiceResourceMetadataServiceResourceDto>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceResourceMetadataServiceResourceDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataServiceResource");
}

public sealed class ServiceResourceMetadataRoleType : ObjectType<ServiceResourceMetadataRoleDto>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceResourceMetadataRoleDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataRole");
}

public sealed class ServiceResourceMetadataAccessPackageType : ObjectType<ServiceResourceMetadataAccessPackageDto>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceResourceMetadataAccessPackageDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataAccessPackage");
}

public sealed class ServiceResourceMetadataServiceOwnerType : ObjectType<ServiceResourceMetadataServiceOwnerDto>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceResourceMetadataServiceOwnerDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataServiceOwner");
}

public sealed class ServiceResourceMetadataLinksType : ObjectType<LinkDto>
{
    protected override void Configure(IObjectTypeDescriptor<LinkDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataLinks");
}

// "Localization" is already taken by EndUser.Common.Localization, so the application
// LocalizationDto gets its own name.
public sealed class CatalogueLocalizationType : ObjectType<LocalizationDto>
{
    protected override void Configure(IObjectTypeDescriptor<LocalizationDto> descriptor) =>
        descriptor.Name("ServiceResourceMetadataLocalization");
}
