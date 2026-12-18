namespace DotS
{
  /// <summary>
  /// Identifies the ruler region hit-tested inside an <see cref="ImageBox" /> control.
  /// </summary>
  public enum RulerRegion
  {
    /// <summary>
    /// Not over any visible ruler or corner control.
    /// </summary>
    None,

    /// <summary>
    /// Over the visible horizontal ruler.
    /// </summary>
    Horizontal,

    /// <summary>
    /// Over the visible vertical ruler.
    /// </summary>
    Vertical,

    /// <summary>
    /// Over the visible top-left intersection corner square.
    /// </summary>
    Corner
  }
}
