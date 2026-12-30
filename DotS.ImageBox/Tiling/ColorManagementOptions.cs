using System;

namespace DotS
{
  /// <summary>
  /// Specifies the ICC rendering intent used when transforming image colors to the display space.
  /// </summary>
  public enum ColorRenderingIntent
  {
    /// <summary>
    /// Use the rendering intent embedded in the source ICC profile header.
    /// </summary>
    ProfileDefault = 0,

    /// <summary>
    /// Perceptual rendering intent (ICC value 0).
    /// </summary>
    Perceptual = 1,

    /// <summary>
    /// Relative colorimetric rendering intent (ICC value 1).
    /// </summary>
    RelativeColorimetric = 2,

    /// <summary>
    /// Saturation rendering intent (ICC value 2).
    /// </summary>
    Saturation = 3,

    /// <summary>
    /// Absolute colorimetric rendering intent (ICC value 3).
    /// </summary>
    AbsoluteColorimetric = 4
  }

  /// <summary>
  /// Configures ICC color management behavior for <see cref="WicTiledImageDecoder" /> and <see cref="TiledImageController" />.
  /// </summary>
  public sealed class ColorManagementOptions
  {
    internal const int MaxIccProfileBytes = 16 * 1024 * 1024;

    private bool _enabled = true;

    private ColorRenderingIntent _renderingIntent = ColorRenderingIntent.RelativeColorimetric;

    private bool _useBlackPointCompensation = true;

    private byte[] _destinationProfileBytes;

    private byte[] _defaultCmykProfileBytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ColorManagementOptions" /> class with default settings.
    /// </summary>
    public ColorManagementOptions()
    {
    }

    /// <summary>
    /// Gets or sets a value indicating whether ICC color management is enabled.
    /// </summary>
    public bool Enabled
    {
      get { return _enabled; }
      set { _enabled = value; }
    }

    /// <summary>
    /// Gets or sets the ICC rendering intent used for color transforms.
    /// </summary>
    public ColorRenderingIntent RenderingIntent
    {
      get { return _renderingIntent; }
      set { _renderingIntent = value; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether black point compensation (BPC) is enabled.
    /// </summary>
    public bool UseBlackPointCompensation
    {
      get { return _useBlackPointCompensation; }
      set { _useBlackPointCompensation = value; }
    }

    /// <summary>
    /// Gets a defensive copy of the custom destination display ICC profile bytes,
    /// or <see langword="null" /> to use the built-in sRGB profile.
    /// </summary>
    /// <returns>A copy of the destination ICC profile bytes, or <see langword="null" />.</returns>
    public byte[] GetDestinationProfileBytes()
    {
      return CloneBytes(_destinationProfileBytes);
    }

    /// <summary>
    /// Sets the custom destination display ICC profile bytes used by the Little CMS 2 color engine.
    /// Passing <see langword="null" /> or an empty array resets to the built-in sRGB profile.
    /// </summary>
    /// <param name="profileBytes">The ICC profile bytes, or <see langword="null" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="profileBytes" /> exceeds the maximum supported ICC profile size (16 MiB).
    /// </exception>
    public void SetDestinationProfileBytes(byte[] profileBytes)
    {
      _destinationProfileBytes = NormalizeAndCloneBytes(profileBytes, "profileBytes");
    }

    /// <summary>
    /// Gets a defensive copy of the fallback CMYK ICC profile bytes used for CMYK/CMYKA images
    /// that do not contain an embedded ICC profile, or <see langword="null" /> if none is configured.
    /// </summary>
    /// <returns>A copy of the default CMYK ICC profile bytes, or <see langword="null" />.</returns>
    public byte[] GetDefaultCmykProfileBytes()
    {
      return CloneBytes(_defaultCmykProfileBytes);
    }

    /// <summary>
    /// Sets the fallback CMYK ICC profile bytes used by the Little CMS 2 color engine when a CMYK/CMYKA image
    /// has no embedded ICC profile. Passing <see langword="null" /> or an empty array disables the fallback profile.
    /// </summary>
    /// <param name="profileBytes">The CMYK ICC profile bytes, or <see langword="null" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="profileBytes" /> exceeds the maximum supported ICC profile size (16 MiB).
    /// </exception>
    public void SetDefaultCmykProfileBytes(byte[] profileBytes)
    {
      _defaultCmykProfileBytes = NormalizeAndCloneBytes(profileBytes, "profileBytes");
    }

    /// <summary>
    /// Creates a deep snapshot copy of this options instance.
    /// </summary>
    /// <returns>A new <see cref="ColorManagementOptions" /> containing the same values.</returns>
    public ColorManagementOptions Clone()
    {
      ColorManagementOptions copy = new ColorManagementOptions();
      copy._enabled = _enabled;
      copy._renderingIntent = _renderingIntent;
      copy._useBlackPointCompensation = _useBlackPointCompensation;
      copy._destinationProfileBytes = CloneBytes(_destinationProfileBytes);
      copy._defaultCmykProfileBytes = CloneBytes(_defaultCmykProfileBytes);
      return copy;
    }

    internal bool IsDefault()
    {
      return _enabled
        && _renderingIntent == ColorRenderingIntent.RelativeColorimetric
        && _useBlackPointCompensation
        && _destinationProfileBytes == null
        && _defaultCmykProfileBytes == null;
    }

    internal byte[] GetDestinationProfileBytesInternal()
    {
      return _destinationProfileBytes;
    }

    internal byte[] GetDefaultCmykProfileBytesInternal()
    {
      return _defaultCmykProfileBytes;
    }

    private static byte[] NormalizeAndCloneBytes(byte[] source, string paramName)
    {
      if (source == null || source.Length == 0)
      {
        return null;
      }

      if (source.Length > MaxIccProfileBytes)
      {
        throw new ArgumentOutOfRangeException(paramName, source.Length, "ICC profile exceeds maximum supported size of 16 MiB.");
      }

      return CloneBytes(source);
    }

    private static byte[] CloneBytes(byte[] source)
    {
      if (source == null)
      {
        return null;
      }

      byte[] copy = new byte[source.Length];
      Buffer.BlockCopy(source, 0, copy, 0, source.Length);
      return copy;
    }
  }
}
