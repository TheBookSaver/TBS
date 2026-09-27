using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetVips;

namespace TBS.Services.Images;

/// <summary>
/// Ensures a placeholder image exists for every variant size on the storage volume.
///
/// nginx falls back to {root}/placeholder/{variant}.jpg when a product has no stored cover,
/// which is what lets TBS.Web.Api emit a cover URL for every product without knowing whether
/// one was acquired. If those files are missing the fallback 404s, so the service that owns
/// the volume creates them rather than relying on someone remembering to.
///
/// A flat neutral fill, not artwork: the UI plan calls for "a neutral surface" so covers pop,
/// and a placeholder that resembles a real jacket would be worse than an obviously empty one.
/// Each is generated at its exact variant dimensions so a coverless card occupies the same
/// space as a real one and cannot shift layout.
///
/// EXISTING FILES ARE NEVER OVERWRITTEN. Dropping designed artwork into that directory is the
/// expected way to replace these, and a service restart must not undo it.
/// </summary>
public sealed class CoverPlaceholderGenerator(
    IOptions<ImagesOptions> options,
    ILogger<CoverPlaceholderGenerator> logger)
{
    /// <summary>Neutral light grey, matching the UI's neutral surface.</summary>
    private static readonly double[] Fill = [0xE5, 0xE7, 0xEB];

    public Task EnsureAsync(CancellationToken ct = default)
    {
        var directory = Path.Combine(options.Value.StorageRoot, "placeholder");
        Directory.CreateDirectory(directory);

        foreach (var variant in CoverVariant.All)
        {
            ct.ThrowIfCancellationRequested();

            var path = Path.Combine(directory, $"{variant.Name}.jpg");
            if (File.Exists(path)) continue;

            // NewFromImage fills a canvas of the same size with the given band values, which
            // is the idiomatic way to make a solid colour in libvips.
            using var canvas = Image.Black(variant.Width, variant.Height);
            using var image = canvas.NewFromImage(Fill)
                .Cast(Enums.BandFormat.Uchar)
                .Copy(interpretation: Enums.Interpretation.Srgb);

            File.WriteAllBytes(path, image.JpegsaveBuffer(q: 80, keep: Enums.ForeignKeep.None));

            logger.LogInformation(
                "Created placeholder {Variant} ({Width}x{Height}) at {Path}",
                variant.Name, variant.Width, variant.Height, path);
        }

        return Task.CompletedTask;
    }
}
