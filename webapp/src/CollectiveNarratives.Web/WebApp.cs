using CollectiveNarratives.Web.Hubs;
using CollectiveNarratives.Web.Sessions;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QRCoder;

namespace CollectiveNarratives.Web;

public static class WebApp
{
    // Een beeld van 1280×720 in JPEG is ongeveer 80–150 KB.
    public const int MaxFrameBytes = 300 * 1024;
    public const int MaxAudioBytes = 64 * 1024; // ruim 1 s mono 16-bit op 24 kHz

    // configure: voor de tests (bv. een nep-klok of andere instellingen).
    public static WebApplication Create(WebApplicationOptions options, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(options);
        configure?.Invoke(builder);

        var services = builder.Services;
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ISessionEvents, HubSessionEvents>();
        services.AddSingleton<SessionStore>();
        services.AddSingleton<JoinGuard>();
        services.AddSingleton<PublicUrl>();
        services.AddSingleton<GameKey>();
        services.AddHostedService<SessionCleanupService>();
        services.AddSignalR(o =>
        {
            o.AddFilter<SessionExceptionFilter>();
            // Een gecrashte game (of telefoon) snel opmerken: iedereen pingt elke 5 s, na 15 s stilte is de verbinding weg.
            // Achter Cloudflare komt een afgebroken verbinding anders pas na de standaard 30 s door.
            o.KeepAliveInterval = TimeSpan.FromSeconds(5);
            o.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
        });

        // Achter de Cloudflare Tunnel: https en het echte IP van de bezoeker (voor JoinGuard) komen uit de X-Forwarded-headers.
        // Alle proxies vertrouwen mag, want de container is alleen via de tunnel bereikbaar (geen poort open naar buiten).
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });

        var app = builder.Build();
        app.Services.GetRequiredService<GameKey>(); // meteen stoppen als GAME_KEY ontbreekt

        app.UseForwardedHeaders();
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            // Altijd even checken of er een nieuwe versie is (ETag), zodat een deploy meteen zichtbaar is.
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
        });

        MapPages(app);
        MapApi(app);
        app.MapHub<SessionHub>("/hubs/session");
        return app;
    }

    static void MapPages(WebApplication app)
    {
        IResult Page(string file) =>
            Results.File(Path.Combine(app.Environment.WebRootPath, file), "text/html; charset=utf-8");

        app.MapGet("/poll/{code}", (string code) => Page("poll.html"));
        app.MapGet("/screen", () => Page("screen.html"));
        app.MapGet("/screen/{code}", (string code) => Page("screen.html"));
        app.MapGet("/host", () => Page("host.html"));
    }

    static void MapApi(WebApplication app)
    {
        app.MapGet("/healthz", () => Results.Text("OK"));

        // Bestaat deze code? Voor de code-invulpagina's (/ en /screen).
        app.MapGet("/api/sessions/{code}", (string code, HttpContext http, SessionStore store, JoinGuard guard) =>
        {
            string ip = http.Connection.RemoteIpAddress?.ToString() ?? "?";
            if (guard.IsBlocked(ip)) return Results.Json(new { status = JoinErrors.RateLimited }, statusCode: 429);
            if (!JoinGuard.IsValidCode(code))
            {
                guard.RecordFailure(ip);
                return Results.Json(new { status = JoinErrors.Invalid }, statusCode: 400);
            }
            switch (store.Status(code))
            {
                case CodeStatus.Active:
                    return Results.Json(new { status = "active" });
                case CodeStatus.Ended:
                    return Results.Json(new { status = JoinErrors.Ended }, statusCode: 410);
                default:
                    guard.RecordFailure(ip);
                    return Results.Json(new { status = JoinErrors.Unknown }, statusCode: 404);
            }
        });

        // Startte dezelfde game na deze sessie een nieuwe? Alleen met bewijs dat je erbij hoorde:
        // ?screenKey= (geheim dat het grote scherm bij het koppelen kreeg) of ?clientId= (telefoon die meedeed).
        // Raden heeft geen zin (sleutel van 24 willekeurige bytes, clientId moet in de oude sessie gezeten hebben), dus geen
        // JoinGuard: veel telefoons achter hetzelfde wifi-IP mogen elkaar niet blokkeren terwijl ze wachten.
        app.MapGet("/api/sessions/{code}/next", (string code, string? screenKey, string? clientId, HttpContext http, SessionStore store) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            string? next = !string.IsNullOrEmpty(screenKey) ? store.NextCodeForScreen(code, screenKey)
                : !string.IsNullOrEmpty(clientId) ? store.NextCodeForPhone(code, clientId)
                : null;
            return next is not null ? Results.Json(new { next }) : Results.NoContent(); // 204: (nog) niets, later opnieuw proberen
        });

        // QR naar de telefoonpagina van deze sessie.
        app.MapGet("/api/qr/{code}.png", (string code, HttpContext http, PublicUrl publicUrl) =>
        {
            if (!JoinGuard.IsValidCode(code)) return Results.BadRequest();
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode($"{publicUrl.For(http)}/poll/{code}", QRCodeGenerator.ECCLevel.M);
            return Results.File(new PngByteQRCode(data).GetGraphic(20), "image/png");
        });

        // Zicht van de speler (fase 5a): de game POST een JPEG met zijn gameToken, de server duwt het via de hub naar de schermen.
        app.MapPost("/api/sessions/{code}/frame", async (string code, HttpRequest request, SessionStore store) =>
        {
            if (!store.TryGet(code, out var session)) return Results.NotFound();
            if (!session.IsGameToken(request.Headers["X-Game-Token"].ToString())) return Results.Unauthorized();
            if (request.ContentLength is not { } length || length <= 0) return Results.StatusCode(411);
            if (length > MaxFrameBytes) return Results.StatusCode(413);

            var jpeg = new byte[length];
            await request.Body.ReadExactlyAsync(jpeg);
            if (jpeg.Length < 3 || jpeg[0] != 0xFF || jpeg[1] != 0xD8 || jpeg[2] != 0xFF) return Results.BadRequest(); // geen JPEG
            long? seq = long.TryParse(request.Headers["X-Frame-Seq"].ToString(), out var n) ? n : null; // optioneel (oude builds, /host)
            return await session.SetFrame(jpeg, seq) ? Results.NoContent() : Results.StatusCode(429);
        });

        // Geluid van de speler: de game POST een paar keer per seconde een blokje PCM (16-bit mono, little-endian) met
        // zijn gameToken; de server duwt het via de hub door naar de grote schermen, die het meteen afspelen.
        app.MapPost("/api/sessions/{code}/audio", async (string code, HttpRequest request, SessionStore store) =>
        {
            if (!store.TryGet(code, out var session)) return Results.NotFound();
            if (!session.IsGameToken(request.Headers["X-Game-Token"].ToString())) return Results.Unauthorized();
            if (request.ContentLength is not { } length || length <= 0) return Results.StatusCode(411);
            if (length > MaxAudioBytes) return Results.StatusCode(413);
            if (length % 2 != 0) return Results.BadRequest(); // 16-bit samples
            if (!int.TryParse(request.Headers["X-Audio-Rate"].ToString(), out var rate) || rate < 8000 || rate > 48000)
                return Results.BadRequest();

            var pcm = new byte[length];
            await request.Body.ReadExactlyAsync(pcm);
            return await session.SetAudio(pcm, rate) ? Results.NoContent() : Results.StatusCode(429);
        });

        // Ingebouwde keuzes, voor de hostpagina (nep-game).
        app.MapGet("/api/choices", () => Choices.All.Select(c => new { id = c.Key, question = c.Value.Question, options = c.Value.Options }));
    }
}
