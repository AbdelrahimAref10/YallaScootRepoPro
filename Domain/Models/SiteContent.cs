using Domain.Common;

namespace Domain.Models
{
    /// <summary>
    /// What the admin edits on the public landing page (a single row): the app store links of the
    /// customer and rider apps, and the "Our story" biography section in the landing languages.
    /// </summary>
    public class SiteContent : IAuditable
    {
        public const int MaxBiographyImages = 6;

        public int SiteContentId { get; private set; }

        public string? CustomerAppStoreUrl { get; private set; }
        public string? CustomerPlayStoreUrl { get; private set; }
        public string? RiderAppStoreUrl { get; private set; }
        public string? RiderPlayStoreUrl { get; private set; }

        /// <summary>English is the fallback for German and Russian.</summary>
        public string? BiographyTitleEn { get; private set; }
        public string? BiographyTitleDe { get; private set; }
        public string? BiographyTitleRu { get; private set; }
        public string? BiographyBodyEn { get; private set; }
        public string? BiographyBodyDe { get; private set; }
        public string? BiographyBodyRu { get; private set; }

        /// <summary>Image paths in display order (the first one is the large one).</summary>
        public List<string> BiographyImageUrls { get; private set; } = new();

        public string? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? LastModifiedBy { get; set; }
        public DateTime LastModifiedDate { get; set; }

        private SiteContent() { }

        public static SiteContent Create(string? createdBy = null) => new()
        {
            CreatedBy = createdBy,
            CreatedDate = DateTime.UtcNow,
            LastModifiedDate = DateTime.UtcNow
        };

        public void SetAppLinks(
            string? customerAppStoreUrl,
            string? customerPlayStoreUrl,
            string? riderAppStoreUrl,
            string? riderPlayStoreUrl,
            string? modifiedBy = null)
        {
            CustomerAppStoreUrl = Normalize(customerAppStoreUrl);
            CustomerPlayStoreUrl = Normalize(customerPlayStoreUrl);
            RiderAppStoreUrl = Normalize(riderAppStoreUrl);
            RiderPlayStoreUrl = Normalize(riderPlayStoreUrl);
            Touch(modifiedBy);
        }

        public void SetBiography(
            string? titleEn, string? titleDe, string? titleRu,
            string? bodyEn, string? bodyDe, string? bodyRu,
            IEnumerable<string> imageUrls,
            string? modifiedBy = null)
        {
            var images = imageUrls.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).ToList();
            if (images.Count > MaxBiographyImages)
                throw new ArgumentException($"At most {MaxBiographyImages} biography images", nameof(imageUrls));

            BiographyTitleEn = Normalize(titleEn);
            BiographyTitleDe = Normalize(titleDe);
            BiographyTitleRu = Normalize(titleRu);
            BiographyBodyEn = Normalize(bodyEn);
            BiographyBodyDe = Normalize(bodyDe);
            BiographyBodyRu = Normalize(bodyRu);
            BiographyImageUrls = images;
            Touch(modifiedBy);
        }

        private void Touch(string? modifiedBy)
        {
            LastModifiedBy = modifiedBy;
            LastModifiedDate = DateTime.UtcNow;
        }

        private static string? Normalize(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
