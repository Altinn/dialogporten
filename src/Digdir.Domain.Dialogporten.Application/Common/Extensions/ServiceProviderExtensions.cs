using System.Security.Claims;
using Digdir.Domain.Dialogporten.Application.Common.Context;
using Digdir.Domain.Dialogporten.Application.Externals.Presentation;
using Microsoft.Extensions.DependencyInjection;

namespace Digdir.Domain.Dialogporten.Application.Common.Extensions;

public static class ServiceProviderExtensions
{
    extension(IServiceProvider services)
    {

        public InheritableScopeStateSnapshot GetInheritableScopeStateSnapshot() => new(
            services.GetRequiredService<ITransactionTime>().Value,
            new Dictionary<string, string>(services.GetRequiredService<IApplicationContext>().Metadata),
            services.GetRequiredService<IUser>().GetPrincipal()
        );

        /// <summary>
        /// Creates a new scope that inherits from the current scope.
        /// Use it when work has to run on its own scoped services (for example its own DbContext and transaction)
        /// while still being timestamped and handled as part of the current request.
        /// Inherits:
        /// - CurrentTransactionTime
        /// - Application context Metadata
        /// - The current UserPrincipal
        /// </summary>
        public AsyncServiceScope CreateInheritingAsyncScope(InheritableScopeStateSnapshot stateSnapshot)
        {
            var scope = services.CreateAsyncScope();
            InheritTransactionTime(scope, stateSnapshot.TransactionTime);
            InheritMetadata(scope, stateSnapshot.Metadata);
            InheritUser(scope, stateSnapshot.Principal);

            return scope;
        }
    }

    private static void InheritTransactionTime(AsyncServiceScope scope, DateTimeOffset sourceTransactionTime)
    {
        var target = scope.ServiceProvider.GetRequiredService<ITransactionTime>();

        if (target is TransactionTime transactionTime)
        {
            transactionTime.Inherit(sourceTransactionTime);
            return;
        }

        if (target.Value != sourceTransactionTime)
        {
            throw new InvalidOperationException(
                $"Unable to inherit the transaction time into {target.GetType().Name}.");
        }
    }

    private static void InheritMetadata(AsyncServiceScope scope, IReadOnlyDictionary<string, string> sourceMetadata)
    {
        var scopedApplicationContext = scope.ServiceProvider.GetRequiredService<IApplicationContext>();
        foreach (var (key, value) in sourceMetadata)
        {
            scopedApplicationContext.AddMetadata(key, value);
        }
    }

    private static void InheritUser(AsyncServiceScope scope, ClaimsPrincipal sourceClaimsPrincipal)
    {
        var target = scope.ServiceProvider.GetRequiredService<IUser>();
        target.Inherit(sourceClaimsPrincipal);
    }
}
