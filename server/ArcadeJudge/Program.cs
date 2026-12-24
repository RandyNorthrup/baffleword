// <copyright file="Program.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.ArcadeJudge;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;

/// <summary>Private Arcade verification host. Its only client is the authenticated public game service.</summary>
internal static class Program
{
    /// <summary>Starts the shared-rules judge.</summary>
    /// <param name="args">Hosting arguments.</param>
    public static void Main(string[] args)
    {
        string secret = Environment.GetEnvironmentVariable("BAFFLEWORD_JUDGE_KEY") ?? string.Empty;
        if (secret.Length < 32)
        {
            throw new InvalidOperationException("Configure the private Arcade verifier key.");
        }

        byte[] expected = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 20 * 1024 * 1024);
        using WebApplication app = builder.Build();
        var dictionary = new TrieDictionaryProvider();
        using (var stream = File.OpenRead(Path.Join(AppContext.BaseDirectory, "english.txt")))
        {
            dictionary.LoadWords(new WordListLoader(app.Services.GetRequiredService<ILogger<WordListLoader>>()).LoadFromStream(stream));
        }

        using var capacity = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));
        app.MapPost("/replay", async (HttpContext context) =>
        {
            byte[] supplied = SHA256.HashData(Encoding.UTF8.GetBytes(context.Request.Headers.Authorization.ToString()));
            if (!CryptographicOperations.FixedTimeEquals(expected, supplied))
            {
                return Results.Unauthorized();
            }

            await capacity.WaitAsync(context.RequestAborted).ConfigureAwait(false);
            try
            {
                using JsonDocument message = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
                JsonElement body = message.RootElement;
                DateOnly? week = body.TryGetProperty("week", out JsonElement date) && date.ValueKind == JsonValueKind.String
                    ? DateOnly.ParseExact(date.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : null;
                if (body.GetProperty("action").GetString() == "course" && week is { } day)
                {
                    ArcadeChallenge course = ArcadeChallenge.Weekly(ArcadeCatalog.Default, day);
                    return Results.Ok(new { seed = course.Seed.Value.ToString("x16", CultureInfo.InvariantCulture), rules = ArcadeRecording.Version });
                }

                if (body.GetProperty("rules").GetString() != ArcadeRecording.Version)
                {
                    return Results.BadRequest();
                }

                var seed = new BoardSeed(ulong.Parse(body.GetProperty("seed").GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                using var recording = new MemoryStream();
                foreach (JsonElement chunk in body.GetProperty("chunks").EnumerateArray())
                {
                    byte[] bytes = chunk.GetBytesFromBase64();
                    await recording.WriteAsync(bytes, context.RequestAborted).ConfigureAwait(false);
                }

                var solver = new BoardSolver(dictionary, app.Services.GetRequiredService<ILogger<BoardSolver>>());
                var result = ArcadeRecording.Verify(recording.ToArray(), seed, week, dictionary, solver, TimeSpan.FromMilliseconds(body.GetProperty("wallMs").GetInt64()), context.RequestAborted);
                return Results.Ok(new { points = result.Score, words = result.Words, elapsedMs = result.Milliseconds, clears = result.Clears });
            }
            catch (Exception error) when (error is InvalidDataException or JsonException or FormatException or InvalidOperationException or ArgumentException or OverflowException or KeyNotFoundException)
            {
                return Results.UnprocessableEntity();
            }
            finally
            {
                capacity.Release();
            }
        });
        app.Run();
    }
}
