using IsikPass.Api.Web;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Events;

// Event photos: JPG, PNG or WebP, at most 5 MB. SVG is refused, since it can carry scripts.
public sealed class EventImageStore(IOptions<AppOptions> options, IWebHostEnvironment env)
    : FileStore(Path.GetFullPath(options.Value.EventImageFolder, env.ContentRootPath), MaxBytes)
{
    public const long MaxBytes = 5 * 1024 * 1024;

    protected override IReadOnlyList<FileType> Types { get; } = [Jpg, Png, Webp];
}
