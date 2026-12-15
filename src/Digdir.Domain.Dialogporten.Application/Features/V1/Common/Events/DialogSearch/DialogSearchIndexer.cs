using AsyncKeyedLock;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Events;
using Mediator;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.Events.DialogSearch;

internal sealed class DialogSearchIndexer : INotificationHandler<DialogCreatedDomainEvent>, INotificationHandler<DialogUpdatedDomainEvent>
{
    private static readonly AsyncKeyedLocker<Guid> Semaphore = new();
    private readonly IDialogSearchRepository _db;

    public DialogSearchIndexer(IDialogSearchRepository db)
    {
        ArgumentNullException.ThrowIfNull(db);

        _db = db;
    }

    public ValueTask Handle(DialogCreatedDomainEvent notification, CancellationToken cancellationToken) =>
        UpdateIndex(notification.DialogId, cancellationToken);

    public ValueTask Handle(DialogUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        UpdateIndex(notification.DialogId, cancellationToken);

    private async ValueTask UpdateIndex(Guid dialogId, CancellationToken cancellationToken)
    {
        using var _ = await Semaphore.LockAsync(dialogId, cancellationToken);
        await _db.UpsertFreeTextSearchIndex(dialogId, cancellationToken);
    }
}
