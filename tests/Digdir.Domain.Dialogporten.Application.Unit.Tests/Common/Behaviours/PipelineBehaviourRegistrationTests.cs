using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Common.Behaviours;
using Digdir.Domain.Dialogporten.Application.Common.Behaviours.DataLoader;
using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureMetric;
using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureToggle;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Create;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get;
using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Digdir.Domain.Dialogporten.Application.Unit.Tests.Common.Behaviours;

// Mediator runs the behaviours registered for a request in registration order, the first one outermost,
// and only registers a behaviour for the requests that satisfy its generic constraints.
public class PipelineBehaviourRegistrationTests
{
    private static readonly IServiceCollection Services = new ServiceCollection()
        .AddApplication(Substitute.For<IConfiguration>(), Substitute.For<IHostEnvironment>());

    [Fact]
    public void Silent_updater_requests_get_every_behaviour_in_order() =>
        BehavioursFor<CreateDialogCommand, CreateDialogResult>().Should().Equal(
            typeof(ApplicationFeatureToggleBehavior<,>),
            typeof(FeatureMetricBehaviour<,>),
            typeof(DataLoaderBehaviour<,>),
            typeof(ValidationBehaviour<,>),
            typeof(DomainContextBehaviour<,>),
            typeof(SilentUpdateBehaviour<,>));

    [Fact]
    public void Other_requests_get_every_behaviour_but_silent_update_in_order() =>
        BehavioursFor<GetDialogQuery, GetDialogResult>().Should().Equal(
            typeof(ApplicationFeatureToggleBehavior<,>),
            typeof(FeatureMetricBehaviour<,>),
            typeof(DataLoaderBehaviour<,>),
            typeof(ValidationBehaviour<,>),
            typeof(DomainContextBehaviour<,>));

    private static List<Type> BehavioursFor<TRequest, TResponse>()
        where TRequest : IRequest<TResponse> =>
        Services
            .Where(x => x.ServiceType == typeof(IPipelineBehavior<TRequest, TResponse>))
            .Select(x => x.ImplementationType!.GetGenericTypeDefinition())
            .ToList();
}
