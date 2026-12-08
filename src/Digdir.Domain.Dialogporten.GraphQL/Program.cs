using System.Globalization;
using Digdir.Domain.Dialogporten.Application;
using Digdir.Domain.Dialogporten.Application.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Common.Extensions.OptionExtensions;
using Digdir.Domain.Dialogporten.Application.Externals.Presentation;
using Digdir.Domain.Dialogporten.GraphQL;
using Digdir.Domain.Dialogporten.GraphQL.Common;
using Digdir.Domain.Dialogporten.GraphQL.Common.Authentication;
using Digdir.Domain.Dialogporten.GraphQL.Common.Authorization;
using Digdir.Domain.Dialogporten.Infrastructure;
using Digdir.Library.Utils.AspNet;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;

// Using two-stage initialization to catch startup errors.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Warning()
    .Enrich.WithEnvironmentName()
    .Enrich.FromLogContext()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .TryWriteToOpenTelemetry()
    .CreateBootstrapLogger();

try
{
    BuildAndRun(args);
}
catch (Exception ex) when (ex is not OperationCanceledException)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static void BuildAndRun(string[] args)
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Configuration
        .AddAzureConfiguration(builder.Environment.EnvironmentName)
        .AddLocalConfiguration(builder.Environment);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .MinimumLevel.Warning()
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.WithEnvironmentName()
        .Enrich.FromLogContext()
        .Filter.WithHandledPostgresExceptionFilter()
        .WriteTo.OpenTelemetryOrConsole(context));

    builder.Services
        .AddOptions<GraphQlSettings>()
        .Bind(builder.Configuration.GetSection(GraphQlSettings.SectionName))
        .ValidateFluently()
        .ValidateOnStart();

    if (!builder.Environment.IsDevelopment())
    {
        builder.Services.AddSingleton<IHostLifetime>(sp => new DelayedShutdownHostLifetime(
            sp.GetRequiredService<IHostApplicationLifetime>(),
            TimeSpan.FromSeconds(10)
        ));
    }

    // Bound at registration time because both CORS and the health check probes need these values
    // before the container exists. IOptions<GraphQlSettings> stays the runtime source of truth.
    var graphQlSettings = builder.Configuration
        .GetSection(GraphQlSettings.SectionName)
        .Get<GraphQlSettings>();

    // CORS allowed origins by environment in order for GraphQL streams to work from Arbeidsflate directly through APIM
    var allowedOrigins = graphQlSettings?.Cors?.AllowedOrigins?.ToArray() ?? [];

    builder.Services
        // Options setup
        .AddAspNetCommon(builder.Configuration.GetSection(GraphQlSettings.SectionName)
            .GetSection(WebHostCommonSettings.SectionName))
        .ConfigureOptions<AuthorizationOptionsSetup>()

        // Clean architecture projects
        .AddApplication(builder.Configuration, builder.Environment)
        .AddInfrastructure(builder.Configuration, builder.Environment)
            .WithPubCapabilities()
            .WithServiceResourceMetadataCatalogueHostedService()
            .Build()
        .AddHttpContextAccessor()
        .AddScoped<IUser, ApplicationUser>()
        .AddValidatorsFromAssembly(GraphQLAssemblyMarker.Assembly,
            ServiceLifetime.Transient, includeInternalTypes: true)
        .AddAzureAppConfiguration()

        // CORS
        .AddCors(options =>
        {
            options.AddPolicy(GraphQlCorsOptions.PolicyName, policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyMethod()
                    .AllowAnyHeader();
            });
        })

        // Graph QL
        .AddDialogportenGraphQl()

        // Add controllers
        .AddControllers()
            .Services

        // Telemetry
        .AddDialogportenTelemetry(builder.Configuration, builder.Environment,
            additionalMetrics: x => x
                .AddAspNetCoreInstrumentation()
                .AddNpgsqlInstrumentation(),
            additionalTracing: x => x
                .AddSource("Dialogporten.GraphQL")
                .AddFusionCacheInstrumentation()
                .AddHotChocolateInstrumentation()
                .AddAspNetCoreInstrumentationExcludingHealthPaths(o =>
                {
                    o.EnrichWithHttpResponse = (activity, _) =>
                    {
                        RenameRootActivityListener.EnrichRootActivity(activity);
                    };
                }),
            httpUrlTemplates: DependencyTelemetryUrlTemplates.Defaults)

        // Health checks: the Altinn endpoint convention plus config-driven outbound probes. The JWT
        // bearer metadata endpoints are appended as soft (Degraded) dependencies.
        .AddDialogportenHealthChecks(
            builder.Configuration,
            $"{GraphQlSettings.SectionName}:{DialogportenHealthCheckExtensions.ProbeSectionName}",
            // Null-tolerant all the way down: this runs before ValidateOnStart, so a missing
            // GraphQl:Authentication must surface as that validation failure, not as an NRE here.
            additionalProbes: graphQlSettings?.Authentication?.JwtBearerTokenSchemas?
                .Select(schema => new HealthProbe(schema.Name, schema.WellKnown)))

        // Auth
        .AddDialogportenAuthentication(builder.Configuration)
        .AddAuthorization();

    if (builder.Environment.IsDevelopment())
    {
        var localDevelopmentSettings = builder.Configuration.GetLocalDevelopmentSettings();
        builder.Services
            .ReplaceSingleton<IUser, LocalDevelopmentUser>(predicate: localDevelopmentSettings.UseLocalDevelopmentUser)
            .ReplaceSingleton<IAuthorizationHandler, AllowAnonymousHandler>(
                predicate: localDevelopmentSettings.DisableAuth);
    }

    var app = builder.Build();

    app.UseCors();
    app.MapDialogportenHealthChecks();
    // Under /graphql, the only prefix the edge forwards to this app. The literal route takes precedence over the
    // catch-all route of the GraphQL endpoint, which requires authorization.
    app.MapVersionEndpoint("/graphql/version");

    app.UseAzureConfiguration()
        .UseMaintenanceMode()
        .UseJwtSchemeSelector()
        .UseAuthentication()
        .UseAuthorization();

    app.MapGraphQL()
        .RequireCors(GraphQlCorsOptions.PolicyName)
        .RequireAuthorization()
        .WithOptions(options =>
        {
            options.EnableSchemaRequests = true;
            options.Tool.Enable = true;
        });

    app.Run();
}
