using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Services.FileUpload
{
    // Every uploaded image is stored as WebP: turned upright, resized to fit MaxDimension, without its metadata
    // (EXIF can hold the phone's location), and compressed until it is near TargetKb.
    public static class ImageOptimizer
    {
        private const int MinQuality = 50;
        private const int QualityStep = 10;

        // Larger pictures are refused before they are decoded (a small file can hold a huge picture).
        private const long MaxPixels = 50_000_000;

        public class Settings
        {
            public int MaxDimension { get; set; } = 1600;
            public int Quality { get; set; } = 80;
            public int TargetKb { get; set; } = 150;
        }

        // null when the bytes are not an image that can be read.
        public static byte[]? ToWebp(byte[] bytes, Settings settings)
        {
            try
            {
                var info = Image.Identify(bytes);
                if ((long)info.Width * info.Height > MaxPixels)
                    return null;

                using var image = Image.Load(bytes);

                image.Mutate(context =>
                {
                    context.AutoOrient();
                    if (image.Width > settings.MaxDimension || image.Height > settings.MaxDimension)
                    {
                        context.Resize(new ResizeOptions
                        {
                            Mode = ResizeMode.Max,
                            Size = new Size(settings.MaxDimension, settings.MaxDimension),
                        });
                    }
                });

                image.Metadata.ExifProfile = null;
                image.Metadata.XmpProfile = null;
                image.Metadata.IptcProfile = null;

                var targetBytes = settings.TargetKb * 1024L;
                var quality = Math.Clamp(settings.Quality, MinQuality, 100);
                byte[] result;

                while (true)
                {
                    using var output = new MemoryStream();
                    image.Save(output, new WebpEncoder { FileFormat = WebpFileFormatType.Lossy, Quality = quality });
                    result = output.ToArray();

                    if (result.Length <= targetBytes || quality <= MinQuality)
                        break;

                    quality = Math.Max(MinQuality, quality - QualityStep);
                }

                return result;
            }
            catch (UnknownImageFormatException)
            {
                return null;
            }
            catch (InvalidImageContentException)
            {
                return null;
            }
        }
    }
}
