using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Storage;

/// <summary>
/// An image transformation the service applies before it returns an image. Leaving every property at its default requests the original file.
/// </summary>
public class TransformOptions
{
    /// <summary>
    /// How an image is resized to the requested width and height.
    /// </summary>
    public enum ResizeType
    {
        /// <summary>Keeps the aspect ratio and fills the whole width and height, cropping what does not fit.</summary>
        [MapTo("cover"), EnumMember(Value = "cover")]
        Cover,
        /// <summary>Keeps the aspect ratio and fits the whole image within the width and height.</summary>
        [MapTo("contain"), EnumMember(Value = "contain")]
        Contain,
        /// <summary>Fills the whole width and height, stretching the image when its aspect ratio differs.</summary>
        [MapTo("fill"), EnumMember(Value = "fill")]
        Fill
    }

    /// <summary>
    /// The width of the image in pixels.
    /// </summary>
    [JsonPropertyName("width")]
    public int? Width { get; set; }

    /// <summary>
    /// The height of the image in pixels.
    /// </summary>
    [JsonPropertyName("height")]
    public int? Height { get; set; }

    /// <summary>
    /// How the image is resized to <see cref="Width"/> and <see cref="Height"/>. Defaults to <see cref="ResizeType.Cover"/>.
    /// </summary>
    [JsonPropertyName("resize")]
    public ResizeType Resize { get; set; } = ResizeType.Cover;

    /// <summary>
    /// The quality of the returned image, from 20 to 100. Defaults to 80.
    /// </summary>
    [JsonPropertyName("quality")]
    public int Quality { get; set; } = 80;

    /// <summary>
    /// The format of the returned image. Defaults to <c>origin</c>, which keeps the format of the original image instead of
    /// letting the service convert it, for example to WebP, for browsers that accept it.
    /// </summary>
    [JsonPropertyName("format")]
    public string Format { get; set; } = "origin";

    private static readonly TransformOptions Default = new();

    /// <summary>
    /// True when no transform has been requested — every field still holds its constructed default,
    /// so the caller wants the original object, not a render. Callers use this to keep an
    /// unconfigured instance off the image-render endpoint (issue #37).
    /// </summary>
    internal bool IsEmpty =>
        this.Width == Default.Width
        && this.Height == Default.Height
        && this.Resize == Default.Resize
        && this.Quality == Default.Quality
        && this.Format == Default.Format;
}
