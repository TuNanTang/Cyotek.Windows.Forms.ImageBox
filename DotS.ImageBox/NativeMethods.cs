namespace DotS
{
  /// <summary>
  /// Internal Win32 window style and message constants (no P/Invoke).
  /// </summary>
  internal static class NativeMethods
  {
    public const int WS_BORDER = 0x00800000;

    public const int WS_EX_CLIENTEDGE = 0x00000200;

    public const int WM_KEYDOWN = 0x0100;

    public const int WM_MOUSEHWHEEL = 0x020E;
  }
}
