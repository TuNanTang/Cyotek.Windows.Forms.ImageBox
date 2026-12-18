using System;
using System.Drawing;
using System.Windows.Forms;

namespace DotS
{
  /// <summary>
  /// Provides data for the ruler drag lifecycle events of an <see cref="ImageBox" /> control.
  /// </summary>
  public class RulerDragEventArgs : EventArgs
  {
    private readonly Orientation _rulerOrientation;

    private readonly Point _rulerLocation;

    private readonly Point _innerClientLocation;

    private readonly bool _isInsideInnerClient;

    private readonly double _imageCoordinate;

    private readonly double _unitCoordinate;

    private readonly bool _cancelled;

    private bool _handled;

    /// <summary>
    /// Initializes a new instance of the <see cref="RulerDragEventArgs" /> class.
    /// </summary>
    /// <param name="rulerOrientation">The orientation of the ruler where the drag originated.</param>
    /// <param name="rulerLocation">The pointer location in the source ruler's client coordinates.</param>
    /// <param name="innerClientLocation">The pointer location in <see cref="ImageBox.InnerImageBox" /> client coordinates.</param>
    /// <param name="isInsideInnerClient"><c>true</c> if the pointer is within <see cref="ImageBox.InnerImageBox" /> client bounds; otherwise, <c>false</c>.</param>
    /// <param name="imageCoordinate">The image pixel coordinate along the axis perpendicular to the source ruler, or <see cref="double.NaN" /> if the mapping is invalid.</param>
    /// <param name="unitCoordinate">The coordinate in the current <see cref="RulerUnit" /> along the axis perpendicular to the source ruler, or <see cref="double.NaN" /> if the mapping is invalid.</param>
    /// <param name="cancelled"><c>true</c> if the drag was cancelled; otherwise, <c>false</c>.</param>
    public RulerDragEventArgs(
      Orientation rulerOrientation,
      Point rulerLocation,
      Point innerClientLocation,
      bool isInsideInnerClient,
      double imageCoordinate,
      double unitCoordinate,
      bool cancelled)
    {
      _rulerOrientation = rulerOrientation;
      _rulerLocation = rulerLocation;
      _innerClientLocation = innerClientLocation;
      _isInsideInnerClient = isInsideInnerClient;
      _imageCoordinate = imageCoordinate;
      _unitCoordinate = unitCoordinate;
      _cancelled = cancelled;
    }

    /// <summary>
    /// Gets the orientation of the ruler from which the drag originated.
    /// </summary>
    /// <value>One of the <see cref="Orientation" /> values.</value>
    public Orientation RulerOrientation
    {
      get { return _rulerOrientation; }
    }

    /// <summary>
    /// Gets the pointer location relative to the client area of the originating ruler.
    /// </summary>
    /// <value>A <see cref="Point" /> in ruler client coordinates.</value>
    public Point RulerLocation
    {
      get { return _rulerLocation; }
    }

    /// <summary>
    /// Gets the pointer location relative to the client area of <see cref="ImageBox.InnerImageBox" />.
    /// </summary>
    /// <value>A <see cref="Point" /> in inner image box client coordinates.</value>
    public Point InnerClientLocation
    {
      get { return _innerClientLocation; }
    }

    /// <summary>
    /// Gets a value indicating whether <see cref="InnerClientLocation" /> falls inside <see cref="ImageBox.InnerImageBox" /> client bounds.
    /// </summary>
    /// <value><c>true</c> if the pointer is inside the inner client rectangle; otherwise, <c>false</c>.</value>
    public bool IsInsideInnerClient
    {
      get { return _isInsideInnerClient; }
    }

    /// <summary>
    /// Gets the image pixel coordinate along the axis perpendicular to the originating ruler.
    /// </summary>
    /// <value>The image Y coordinate when dragging from the horizontal ruler, the image X coordinate when dragging from the vertical ruler, or <see cref="double.NaN" /> when unavailable.</value>
    public double ImageCoordinate
    {
      get { return _imageCoordinate; }
    }

    /// <summary>
    /// Gets the coordinate in the current <see cref="RulerUnit" /> along the axis perpendicular to the originating ruler.
    /// </summary>
    /// <value>The unit coordinate matching <see cref="ImageCoordinate" />, or <see cref="double.NaN" /> when unavailable.</value>
    public double UnitCoordinate
    {
      get { return _unitCoordinate; }
    }

    /// <summary>
    /// Gets a value indicating whether the drag operation was cancelled (for example via Escape or loss of mouse capture).
    /// </summary>
    /// <value><c>true</c> if cancelled; otherwise, <c>false</c>.</value>
    public bool Cancelled
    {
      get { return _cancelled; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a listener accepted ownership of the drag operation in <see cref="ImageBox.RulerDragStarting" />.
    /// </summary>
    /// <value><c>true</c> to continue receiving drag notifications; otherwise, <c>false</c>.</value>
    public bool Handled
    {
      get { return _handled; }
      set { _handled = value; }
    }
  }
}
