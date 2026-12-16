using CSharpFunctionalExtensions;
using Domain.Common;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.SiteContent
{
    /// <summary>Landing page content the admin edits: app store links and the biography section.</summary>
    public class SiteContentDto
    {
        public string? CustomerAppStoreUrl { get; set; }
        public string? CustomerPlayStoreUrl { get; set; }
        public string? RiderAppStoreUrl { get; set; }
        public string? RiderPlayStoreUrl { get; set; }

        public string? BiographyTitleEn { get; set; }
        public string? BiographyTitleDe { get; set; }
        public string? BiographyTitleRu { get; set; }
        public string? BiographyBodyEn { get; set; }
        public string? BiographyBodyDe { get; set; }
        public string? BiographyBodyRu { get; set; }

        /// <summary>Image paths (e.g. "/uploads/site/….jpg"), first one shown large.</summary>
        public List<string> BiographyImageUrls { get; set; } = new();

        public DateTime? LastModifiedDate { get; set; }

        internal static SiteContentDto From(Domain.Models.SiteContent? s) => s == null
            ? new SiteContentDto()
            : new SiteContentDto
            {
                CustomerAppStoreUrl = s.CustomerAppStoreUrl,
                CustomerPlayStoreUrl = s.CustomerPlayStoreUrl,
                RiderAppStoreUrl = s.RiderAppStoreUrl,
                RiderPlayStoreUrl = s.RiderPlayStoreUrl,
                BiographyTitleEn = s.BiographyTitleEn,
                BiographyTitleDe = s.BiographyTitleDe,
                BiographyTitleRu = s.BiographyTitleRu,
                BiographyBodyEn = s.BiographyBodyEn,
                BiographyBodyDe = s.BiographyBodyDe,
                BiographyBodyRu = s.BiographyBodyRu,
                BiographyImageUrls = s.BiographyImageUrls.ToList(),
                LastModifiedDate = s.LastModifiedDate
            };
    }

    /// <summary>Never fails: before the admin saves anything, every field is empty.</summary>
    public record GetSiteContentQuery : IRequest<Result<SiteContentDto>>;

    public class GetSiteContentQueryHandler : IRequestHandler<GetSiteContentQuery, Result<SiteContentDto>>
    {
        private readonly DatabaseContext _context;

        public GetSiteContentQueryHandler(DatabaseContext context) => _context = context;

        public async Task<Result<SiteContentDto>> Handle(GetSiteContentQuery request, CancellationToken cancellationToken)
        {
            var content = await _context.SiteContents
                .AsNoTracking()
                .OrderBy(s => s.SiteContentId)
                .FirstOrDefaultAsync(cancellationToken);
            return Result.Success(SiteContentDto.From(content));
        }
    }

    /// <summary>Saves the whole landing content (creates the row on first save).</summary>
    public record UpdateSiteContentCommand : IRequest<Result<SiteContentDto>>
    {
        public string? CustomerAppStoreUrl { get; set; }
        public string? CustomerPlayStoreUrl { get; set; }
        public string? RiderAppStoreUrl { get; set; }
        public string? RiderPlayStoreUrl { get; set; }

        public string? BiographyTitleEn { get; set; }
        public string? BiographyTitleDe { get; set; }
        public string? BiographyTitleRu { get; set; }
        public string? BiographyBodyEn { get; set; }
        public string? BiographyBodyDe { get; set; }
        public string? BiographyBodyRu { get; set; }

        /// <summary>
        /// The images to keep, in order. Each item is either a path returned earlier
        /// (kept as is) or a new image as a base64 data URL (saved under /uploads/site).
        /// </summary>
        public List<string> BiographyImages { get; set; } = new();
    }

    public class UpdateSiteContentCommandHandler : IRequestHandler<UpdateSiteContentCommand, Result<SiteContentDto>>
    {
        private const int MaxImageBytes = 5 * 1024 * 1024;

        private readonly DatabaseContext _context;
        private readonly IImageService _imageService;
        private readonly IUserSession _userSession;

        public UpdateSiteContentCommandHandler(DatabaseContext context, IImageService imageService, IUserSession userSession)
        {
            _context = context;
            _imageService = imageService;
            _userSession = userSession;
        }

        public async Task<Result<SiteContentDto>> Handle(UpdateSiteContentCommand request, CancellationToken cancellationToken)
        {
            foreach (var (url, name) in new[]
                     {
                         (request.CustomerAppStoreUrl, "Customer app (App Store)"),
                         (request.CustomerPlayStoreUrl, "Customer app (Google Play)"),
                         (request.RiderAppStoreUrl, "Rider app (App Store)"),
                         (request.RiderPlayStoreUrl, "Rider app (Google Play)")
                     })
            {
                if (!string.IsNullOrWhiteSpace(url) && !IsWebUrl(url))
                    return Result.Failure<SiteContentDto>($"{name} link must start with https://");
            }

            var images = request.BiographyImages?.Where(i => !string.IsNullOrWhiteSpace(i)).ToList() ?? new List<string>();
            if (images.Count > Domain.Models.SiteContent.MaxBiographyImages)
                return Result.Failure<SiteContentDto>($"Add at most {Domain.Models.SiteContent.MaxBiographyImages} images");

            var content = await _context.SiteContents
                .AsTracking()
                .OrderBy(s => s.SiteContentId)
                .FirstOrDefaultAsync(cancellationToken);

            var actor = _userSession.UserName ?? "System";
            var known = content?.BiographyImageUrls.ToHashSet() ?? new HashSet<string>();

            var paths = new List<string>();
            foreach (var image in images)
            {
                if (image.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                {
                    // base64 is 4/3 of the bytes.
                    if (image.Length * 3L / 4 > MaxImageBytes)
                        return Result.Failure<SiteContentDto>("Each image must be 5 MB or less");
                    paths.Add(_imageService.SaveBase64Image(image, "site"));
                }
                else if (known.Contains(image))
                {
                    paths.Add(image);
                }
                else
                {
                    return Result.Failure<SiteContentDto>("Unknown image. Upload it again.");
                }
            }

            if (content == null)
            {
                content = Domain.Models.SiteContent.Create(actor);
                _context.SiteContents.Add(content);
            }

            content.SetAppLinks(
                request.CustomerAppStoreUrl,
                request.CustomerPlayStoreUrl,
                request.RiderAppStoreUrl,
                request.RiderPlayStoreUrl,
                actor);
            content.SetBiography(
                request.BiographyTitleEn, request.BiographyTitleDe, request.BiographyTitleRu,
                request.BiographyBodyEn, request.BiographyBodyDe, request.BiographyBodyRu,
                paths,
                actor);

            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success(SiteContentDto.From(content));
        }

        private static bool IsWebUrl(string value) =>
            Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }
}
