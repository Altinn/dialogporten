using Digdir.Domain.Dialogporten.Application.Common.Behaviours.DataLoader;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Common.HorizontalDataLoaders;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Microsoft.Extensions.Options;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get;

internal sealed class GetDialogDataLoader(
    FullDialogAggregateDataLoader fullDialogAggregateDataLoader,
    IOptionsSnapshot<ApplicationSettings> applicationSettings)
    : TypedDataLoader<GetDialogQuery, GetDialogResult, DialogEntity, GetDialogDataLoader>
{
    public override Task<DialogEntity?> Load(GetDialogQuery request, CancellationToken cancellationToken) =>
        fullDialogAggregateDataLoader.LoadDialogEntityWithLatestTransmissions(
            request.DialogId,
            applicationSettings.Value.Limits.DialogAggregate.MaxTransmissions,
            cancellationToken);
}
