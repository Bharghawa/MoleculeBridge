using System.Text.Json.Serialization;
using System.Net;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Web.Api;
using MoleculeBridge.Web.Components;
using MoleculeBridge.Web.Middleware;
using MoleculeBridge.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddValidation();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ImportApiExceptionHandler>();
builder.Services.AddScoped<IWorkspaceQueryService, WorkspaceQueryService>();
builder.Services.AddScoped<ISyntheticComparisonViewService, SyntheticComparisonViewService>();
// Scoped = one instance per interactive circuit, so selections survive navigation between pages.
builder.Services.AddScoped<WorkspaceSelectionState>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = builder.Configuration.GetValue<long>("Imports:MaximumFileSizeBytes", 25 * 1024 * 1024) + 1024 * 1024);

var connectionString = builder.Configuration.GetConnectionString("MoleculeBridge")
    ?? throw new InvalidOperationException("Connection string 'MoleculeBridge' is not configured.");
builder.Services.AddMoleculeBridgePersistence(connectionString, builder.Environment.ContentRootPath);
builder.Services.Configure<MoleculeBridge.Infrastructure.Ingestion.ScientificImportOptions>(builder.Configuration.GetSection("Imports"));

var app = builder.Build();

app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    var isImportApi = context.Request.Path.StartsWithSegments("/api/imports");
    var isValidationApi = context.Request.Path.StartsWithSegments("/api/validation");
    var isReconciliationApi = context.Request.Path.StartsWithSegments("/api/reconciliation");
    var isEvaluationApi = context.Request.Path.StartsWithSegments("/api/evaluations");
    var isMolecularPropertyApi = context.Request.Path.StartsWithSegments("/api/molecular-properties");
    if (isImportApi || isValidationApi || isReconciliationApi || isEvaluationApi || isMolecularPropertyApi)
    {
        var remote = context.Connection.RemoteIpAddress;
        if (remote is null || !(IPAddress.IsLoopback(remote)
                                || remote.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(remote.MapToIPv4())))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Local access only",
                Detail = isImportApi
                    ? "Import API endpoints accept requests only from loopback clients."
                    : isValidationApi
                        ? "Scientific validation API endpoints accept requests only from loopback clients."
                        : isReconciliationApi
                            ? "Scientific reconciliation API endpoints accept requests only from loopback clients."
                            : isEvaluationApi
                                ? "Scientific evaluation API endpoints accept requests only from loopback clients."
                                : "Molecular-property workflow endpoints accept requests only from loopback clients.",
                Instance = context.Request.Path,
            });
            return;
        }
    }

    await next();
});

if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await app.Services.GetRequiredService<MoleculeBridgeDatabaseInitializer>()
        .InitializeAsync(
            app.Configuration.GetValue<bool>("Database:SeedSyntheticDemo"),
            app.Configuration.GetValue<bool>("Database:SeedSyntheticPropertyDemo"));
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapImportEndpoints();
app.MapValidationEndpoints();
app.MapReconciliationEndpoints();
app.MapEvaluationEndpoints();
app.MapMolecularPropertyEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
