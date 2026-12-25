using DuplicateFinder.Api;
using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;
using DuplicateFinder.Api.Scanning;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var scope = new Scope(builder.Configuration);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5080);
    options.Limits.MaxRequestBodySize = scope.UploadLimit + 65536;
});
builder.Services.AddSingleton(scope);
builder.Services.AddSingleton<LiveScans>();
builder.Services.AddScoped<S3Source>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = scope.UploadLimit + 65536);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new ByteCountConverter()));
var connection = builder.Configuration.GetConnectionString("ArchiveDb");
builder.Services.AddDbContext<ArchiveDb>(options =>
    options.UseSqlServer(string.IsNullOrWhiteSpace(connection) ? null : connection));

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    var request = context.Request;
    var origin = request.Headers.Origin.ToString();
    if (HttpMethods.IsPost(request.Method) && (request.Headers["X-Duplicate-Finder"] != "1" ||
        origin is not ("" or "http://localhost:4200" or "http://127.0.0.1:4200"
            or "http://localhost:5080" or "http://127.0.0.1:5080")))
    {
        await Errors.Problem(403, "forbidden", "Invalid request origin or header.").ExecuteAsync(context);
        return;
    }
    try { await next(context); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
    catch (Exception ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogWarning("Request failed with {Type}", ex.GetType().Name);
        var error = ex switch
        {
            BadHttpRequestException { StatusCode: 413 } or ContentTooLongException => Errors.TooLarge(),
            InvalidDataException or BadHttpRequestException => Errors.Problem(400, "invalid_request", "Invalid input."),
            _ => Errors.Unavailable()
        };
        await error.ExecuteAsync(context);
    }
});
// The Windows package serves the browser UI from the same loopback port.
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("/duplicates", "index.html");
app.MapFallbackToFile("/documents", "index.html");
app.MapGet("/api/documents", Documents.List);
app.MapPost("/api/documents", Documents.Add);
app.MapPost("/api/scans/reference", Scans.FingerprintFile);
var scans = app.Services.GetRequiredService<LiveScans>();
app.MapPost("/api/scans", scans.Run);
app.MapPost("/api/scans/progress", scans.Progress);
app.Run();
