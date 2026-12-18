namespace DotS
{
  /// <summary>
  /// Describes the adaptive tick spacing and subdivision parameters for a ruler axis.
  /// </summary>
  internal struct RulerTickLayout
  {
    public static readonly RulerTickLayout Invalid = new RulerTickLayout();

    private readonly bool _isValid;

    private readonly double _majorStep;

    private readonly int _mantissa;

    private readonly int _exponent;

    private readonly int _subdivisions;

    private readonly int _midTickIndex;

    public RulerTickLayout(double majorStep, int mantissa, int exponent, int subdivisions, int midTickIndex)
    {
      _isValid = true;
      _majorStep = majorStep;
      _mantissa = mantissa;
      _exponent = exponent;
      _subdivisions = subdivisions;
      _midTickIndex = midTickIndex;
    }

    public bool IsValid
    {
      get { return _isValid; }
    }

    public double MajorStep
    {
      get { return _majorStep; }
    }

    public int Mantissa
    {
      get { return _mantissa; }
    }

    public int Exponent
    {
      get { return _exponent; }
    }

    public int Subdivisions
    {
      get { return _subdivisions; }
    }

    public int MidTickIndex
    {
      get { return _midTickIndex; }
    }
  }

  /// <summary>
  /// Describes the linear coordinate mapping along a single ruler axis in inner client coordinates.
  /// </summary>
  internal struct RulerAxisMapping
  {
    public static readonly RulerAxisMapping Invalid = new RulerAxisMapping();

    private readonly double _originInClient;

    private readonly double _screenPixelsPerImagePixel;

    private readonly double _screenPixelsPerUnit;

    private readonly double _effectiveDpi;

    private readonly bool _isValid;

    public RulerAxisMapping(double originInClient, double screenPixelsPerImagePixel, double screenPixelsPerUnit, double effectiveDpi)
    {
      _originInClient = originInClient;
      _screenPixelsPerImagePixel = screenPixelsPerImagePixel;
      _screenPixelsPerUnit = screenPixelsPerUnit;
      _effectiveDpi = effectiveDpi;
      _isValid = true;
    }

    public double OriginInClient
    {
      get { return _originInClient; }
    }

    public double ScreenPixelsPerImagePixel
    {
      get { return _screenPixelsPerImagePixel; }
    }

    public double ScreenPixelsPerUnit
    {
      get { return _screenPixelsPerUnit; }
    }

    public double EffectiveDpi
    {
      get { return _effectiveDpi; }
    }

    public bool IsValid
    {
      get { return _isValid; }
    }
  }
}
