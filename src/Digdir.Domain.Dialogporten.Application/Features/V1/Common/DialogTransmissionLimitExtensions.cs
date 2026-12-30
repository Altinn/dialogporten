using Digdir.Domain.Dialogporten.Application.Externals;
using Microsoft.EntityFrameworkCore;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common;

internal static class DialogTransmissionLimitExtensions
{
    extension(IDialogDbContext db)
    {
        /// <summary>
        /// Whether the dialog has more transmissions than the given number, which is the number returned in a
        /// limited dialog aggregate. Stops reading after one transmission more than that.
        /// </summary>
        public async Task<bool> HasMoreTransmissionsThan(Guid dialogId, int loadedCount, CancellationToken cancellationToken) =>
            await db.DialogTransmissions
                .Where(x => x.DialogId == dialogId)
                .Select(x => x.Id)
                .Skip(loadedCount)
                .AnyAsync(cancellationToken);
    }
}
