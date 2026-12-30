using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace PocOne;

/// <summary>
/// Playground observability wiring: structured logs to Seq (via Serilog)
/// and distributed traces to Jaeger (via OpenTelemetry OTLP).
/// Every POC should call <see cref="AddObservability"/> once at startup.
/// </summary>
internal static class ObservabilityExtensions
{
    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        // One name for this service everywhere: the "Application" property in Seq
        // and the service name in Jaeger. Defaults to the project name ("PocOne").
        var serviceName = builder.Environment.ApplicationName;

        var seqUrl = builder.Configuration["Seq:ServerUrl"] ?? "http://localhost:5341";
        var otlpEndpoint = builder.Configuration["Otlp:Endpoint"] ?? "http://localhost:4317";

        // Logs: Serilog replaces the default Microsoft logging providers.
        // Minimum levels come from the "Serilog" section of appsettings.json.
        // Serilog stamps each event with the current trace/span id, so in Seq
        // every log line can be traced back to its request in Jaeger.
        builder.Services.AddSerilog((services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", serviceName)
            .WriteTo.Console()
            .WriteTo.Seq(seqUrl));

        // Traces: one span per incoming HTTP request, exported over OTLP/gRPC to Jaeger.
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddOtlpExporter(options => options.Endpoint = new Uri(otlpEndpoint)));

        return builder;
    }
}
