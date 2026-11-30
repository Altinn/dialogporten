using System.Reflection;
using Digdir.Domain.Dialogporten.Application;
using Digdir.Domain.Dialogporten.Application.Common.Extensions.OptionExtensions;
using Digdir.Domain.Dialogporten.Infrastructure.ServiceResourceMetadata;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Digdir.Domain.Dialogporten.Infrastructure.InfrastructureExtensions;

namespace Digdir.Domain.Dialogporten.Infrastructure;

public interface IPubSubInfrastructureChoice
{
    ISubscriptionInfrastructureOptions WithPubSubCapabilities<TConsumerAssembly>() => WithPubSubCapabilities(typeof(TConsumerAssembly).Assembly);
    ISubscriptionInfrastructureOptions WithPubSubCapabilities(params Assembly[] consumerAssemblies);
    IInfrastructureBuilder WithoutPubSubCapabilities();
    IInfrastructureBuilder WithPubCapabilities();
}

public interface ISubscriptionInfrastructureOptions : IInfrastructureBuilder
{
    IInfrastructureBuilder AndBusConfiguration(Action<IBusRegistrationConfigurator> configure);
}

public interface IInfrastructureBuilder
{
    IInfrastructureBuilder WithServiceResourceMetadataCatalogueHostedService();
    IServiceCollection Build();
}

internal sealed class InfrastructureBuilder :
    IPubSubInfrastructureChoice,
    ISubscriptionInfrastructureOptions
{
    private readonly IServiceCollection _services;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly List<Action<InfrastructureBuilderContext>> _actions = [];
    private readonly List<Action<IBusRegistrationConfigurator>> _busConfigurations = [];

    public InfrastructureBuilder(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        _services = services;
        _configuration = configuration;
        _environment = environment;
    }

    public IServiceCollection Build()
    {
        var infrastructureSettings = RegisterAndValidateInfrastructureSettings();
        var developmentSettings = _configuration.GetLocalDevelopmentSettings();
        var builderContext = new InfrastructureBuilderContext(
            _services,
            _configuration,
            _environment,
            infrastructureSettings,
            developmentSettings);
        AddInfrastructure_Internal(builderContext);
        foreach (var action in _actions)
        {
            action(builderContext);
        }
        return _services;
    }

    public IInfrastructureBuilder AndBusConfiguration(Action<IBusRegistrationConfigurator> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _busConfigurations.Add(configure);
        return this;
    }

    public ISubscriptionInfrastructureOptions WithPubSubCapabilities(params Assembly[] consumerAssemblies)
    {
        _busConfigurations.Add(x => x
            .AddConsumers(consumerAssemblies
            .DefaultIfEmpty(Assembly.GetEntryAssembly() ?? throw new InvalidOperationException("Could not determine the entry assembly."))
            .ToArray()));
        return AddAction(context => AddPubSubCapabilities(context, _busConfigurations));
    }

    public IInfrastructureBuilder WithServiceResourceMetadataCatalogueHostedService()
    {
        return AddAction(context => context.Services.AddHostedService<ServiceResourceMetadataCatalogueBackgroundService>());
    }

    public IInfrastructureBuilder WithPubCapabilities() => AddAction(AddPubCapabilities);
    public IInfrastructureBuilder WithoutPubSubCapabilities() => this;

    private InfrastructureBuilder AddAction(Action<InfrastructureBuilderContext> action)
    {
        _actions.Add(action);
        return this;
    }

    private InfrastructureSettings RegisterAndValidateInfrastructureSettings()
    {
        var infrastructureConfigurationSection = _configuration
            .GetSection(InfrastructureSettings.ConfigurationSectionName);
        _services.AddOptions<InfrastructureSettings>()
            .Bind(infrastructureConfigurationSection)
            .ValidateFluently();

        var settings = infrastructureConfigurationSection.Get<InfrastructureSettings>()
                       ?? throw new InvalidOperationException("Infrastructure settings are not configured.");
        var validator = new FluentValidationOptions<InfrastructureSettings>(InfrastructureAssemblyMarker.Assembly);
        var validatorResult = validator.Validate(null, settings);
        return validatorResult.Failed
            ? throw new InvalidOperationException($"Infrastructure settings are not valid.{Environment.NewLine}{validatorResult.FailureMessage}")
            : settings;
    }
}

internal sealed record InfrastructureBuilderContext(
    IServiceCollection Services,
    IConfiguration Configuration,
    IHostEnvironment Environment,
    InfrastructureSettings InfraSettings,
    LocalDevelopmentSettings DevSettings);
