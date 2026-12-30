using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DotS
{
  internal static class Lcms2Native
  {
    private const string DllName = "dots_lcms2.dll";

    private const uint LoadWithAlteredSearchPath = 0x00000008U;

    // Color space signatures (FourCC stored as cmsUInt32Number)
    internal const uint SigGrayData = 0x47524159U; // 'GRAY'

    internal const uint SigRgbData = 0x52474220U; // 'RGB '

    internal const uint SigCmykData = 0x434D594BU; // 'CMYK'

    // Pixel type constants (lcms2.h)
    private const uint PtGray = 3U;

    private const uint PtRgb = 4U;

    private const uint PtCmyk = 6U;

    internal static readonly uint TypeGray8 = Format(PtGray, 1U, 1U, 0U, false, false, false); // 0x00030009

    internal static readonly uint TypeGray16 = Format(PtGray, 1U, 2U, 0U, false, false, false); // 0x0003000A

    internal static readonly uint TypeRgb8 = Format(PtRgb, 3U, 1U, 0U, false, false, false); // 0x00040019

    internal static readonly uint TypeRgba8 = Format(PtRgb, 3U, 1U, 1U, false, false, false); // 0x00040099

    internal static readonly uint TypeBgr8 = Format(PtRgb, 3U, 1U, 0U, true, false, false); // 0x00040419

    internal static readonly uint TypeBgra8 = Format(PtRgb, 3U, 1U, 1U, true, true, false); // 0x00044499

    internal static readonly uint TypeCmyk8 = Format(PtCmyk, 4U, 1U, 0U, false, false, false); // 0x00060021

    internal static readonly uint TypeCmyk8Rev = Format(PtCmyk, 4U, 1U, 0U, false, false, true); // 0x00062021

    internal static readonly uint TypeCmyk16 = Format(PtCmyk, 4U, 2U, 0U, false, false, false); // 0x00060022

    internal static readonly uint TypeCmyka8 = Format(PtCmyk, 4U, 1U, 1U, false, false, false); // 0x000600A1

    internal static readonly uint TypeCmyka16 = Format(PtCmyk, 4U, 2U, 1U, false, false, false); // 0x000600A2

    // ICC rendering intents
    internal const uint IntentPerceptual = 0U;

    internal const uint IntentRelativeColorimetric = 1U;

    internal const uint IntentSaturation = 2U;

    internal const uint IntentAbsoluteColorimetric = 3U;

    // Transform flags
    internal const uint FlagsNoCache = 0x0040U;

    internal const uint FlagsHighResPrecalc = 0x0400U;

    internal const uint FlagsBlackPointCompensation = 0x2000U;

    private static readonly object LoadLock = new object();

    private static bool _loadAttempted;

    private static bool _isAvailable;

    private static string _lastLoadError;

    internal static string LastLoadError
    {
      get
      {
        lock (LoadLock)
        {
          return _lastLoadError;
        }
      }
    }

    internal static bool EnsureLoaded()
    {
      lock (LoadLock)
      {
        if (_loadAttempted)
        {
          return _isAvailable;
        }

        _loadAttempted = true;
        _isAvailable = false;
        _lastLoadError = null;

        string arch = IntPtr.Size == 8 ? "x64" : "x86";
        List<string> candidates = BuildCandidatePaths(arch);
        IntPtr loadedHandle = IntPtr.Zero;
        int lastWin32Error = 0;

        for (int i = 0; i < candidates.Count; i++)
        {
          string candidate = candidates[i];
          if (File.Exists(candidate))
          {
            loadedHandle = LoadLibraryExW(candidate, IntPtr.Zero, LoadWithAlteredSearchPath);
            if (loadedHandle != IntPtr.Zero)
            {
              break;
            }

            lastWin32Error = Marshal.GetLastWin32Error();
          }
        }

        if (loadedHandle == IntPtr.Zero)
        {
          _lastLoadError = lastWin32Error != 0
            ? "LoadLibraryExW failed with Win32 error " + lastWin32Error.ToString() + "."
            : DllName + " was not found in any expected probing directory.";
          return false;
        }

        try
        {
          IntPtr context = cmsCreateContext(IntPtr.Zero, IntPtr.Zero);
          if (context == IntPtr.Zero)
          {
            _lastLoadError = "cmsCreateContext returned IntPtr.Zero during ABI smoke test.";
            return false;
          }

          cmsDeleteContext(context);
          _isAvailable = true;
          return true;
        }
        catch (DllNotFoundException ex)
        {
          _lastLoadError = ex.Message;
          return false;
        }
        catch (BadImageFormatException ex)
        {
          _lastLoadError = ex.Message;
          return false;
        }
        catch (EntryPointNotFoundException ex)
        {
          _lastLoadError = ex.Message;
          return false;
        }
      }
    }

    private static List<string> BuildCandidatePaths(string arch)
    {
      List<string> directories = new List<string>();
      List<string> result = new List<string>();

      Assembly assembly = typeof(Lcms2Native).Assembly;
      string assemblyLocationDir = TryGetDirectoryName(assembly.Location);
      string codeBaseDir = TryGetCodeBaseDirectory(assembly);
      string baseDir = AppDomain.CurrentDomain.BaseDirectory;

      AddUniqueDirectory(directories, assemblyLocationDir);
      AddUniqueDirectory(directories, codeBaseDir);
      AddUniqueDirectory(directories, baseDir);

      string relativeSearchPath = AppDomain.CurrentDomain.RelativeSearchPath;
      if (!string.IsNullOrEmpty(relativeSearchPath))
      {
        string[] segments = relativeSearchPath.Split(';');
        for (int i = 0; i < segments.Length; i++)
        {
          string segment = segments[i] != null ? segments[i].Trim() : null;
          if (string.IsNullOrEmpty(segment))
          {
            continue;
          }

          string resolved = !string.IsNullOrEmpty(baseDir) ? Path.Combine(baseDir, segment) : segment;
          AddUniqueDirectory(directories, resolved);
        }
      }

      // 1. Prefer architecture-specific subdirectories first.
      for (int i = 0; i < directories.Count; i++)
      {
        AddUniquePath(result, Path.Combine(Path.Combine(directories[i], arch), DllName));
      }

      // 2. Fallback to flat deployment in assembly/base directories.
      AddUniqueFlatPath(result, assemblyLocationDir);
      AddUniqueFlatPath(result, codeBaseDir);
      AddUniqueFlatPath(result, baseDir);

      return result;
    }

    private static void AddUniqueFlatPath(List<string> paths, string directory)
    {
      if (string.IsNullOrEmpty(directory))
      {
        return;
      }

      AddUniquePath(paths, Path.Combine(directory, DllName));
    }

    private static void AddUniqueDirectory(List<string> directories, string directory)
    {
      if (string.IsNullOrEmpty(directory))
      {
        return;
      }

      string fullPath;
      try
      {
        fullPath = Path.GetFullPath(directory);
      }
      catch (ArgumentException)
      {
        return;
      }
      catch (NotSupportedException)
      {
        return;
      }
      catch (PathTooLongException)
      {
        return;
      }

      for (int i = 0; i < directories.Count; i++)
      {
        if (string.Equals(directories[i], fullPath, StringComparison.OrdinalIgnoreCase))
        {
          return;
        }
      }

      directories.Add(fullPath);
    }

    private static void AddUniquePath(List<string> paths, string filePath)
    {
      if (string.IsNullOrEmpty(filePath))
      {
        return;
      }

      string fullPath;
      try
      {
        fullPath = Path.GetFullPath(filePath);
      }
      catch (ArgumentException)
      {
        return;
      }
      catch (NotSupportedException)
      {
        return;
      }
      catch (PathTooLongException)
      {
        return;
      }

      for (int i = 0; i < paths.Count; i++)
      {
        if (string.Equals(paths[i], fullPath, StringComparison.OrdinalIgnoreCase))
        {
          return;
        }
      }

      paths.Add(fullPath);
    }

    private static string TryGetDirectoryName(string filePath)
    {
      if (string.IsNullOrEmpty(filePath))
      {
        return null;
      }

      try
      {
        return Path.GetDirectoryName(filePath);
      }
      catch (ArgumentException)
      {
        return null;
      }
      catch (PathTooLongException)
      {
        return null;
      }
    }

    private static string TryGetCodeBaseDirectory(Assembly assembly)
    {
      try
      {
        string codeBase = assembly.CodeBase;
        if (string.IsNullOrEmpty(codeBase))
        {
          return null;
        }

        Uri uri = new Uri(codeBase);
        if (!uri.IsFile)
        {
          return null;
        }

        return TryGetDirectoryName(uri.LocalPath);
      }
      catch (UriFormatException)
      {
        return null;
      }
      catch (NotSupportedException)
      {
        return null;
      }
    }

    private static uint Format(uint colorSpace, uint channels, uint bytes, uint extra, bool doSwap, bool swapFirst, bool flavor)
    {
      return (colorSpace << 16)
        | (swapFirst ? (1U << 14) : 0U)
        | (flavor ? (1U << 13) : 0U)
        | (doSwap ? (1U << 10) : 0U)
        | (extra << 7)
        | (channels << 3)
        | bytes;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryExW(string lpLibFileName, IntPtr hFile, uint dwFlags);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern IntPtr cmsCreateContext(IntPtr plugin, IntPtr userData);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern void cmsDeleteContext(IntPtr contextId);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern IntPtr cmsOpenProfileFromMemTHR(IntPtr contextId, IntPtr memPtr, uint dwSize);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern IntPtr cmsCreate_sRGBProfileTHR(IntPtr contextId);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern uint cmsGetColorSpace(IntPtr hProfile);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern uint cmsGetHeaderRenderingIntent(IntPtr hProfile);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool cmsCloseProfile(IntPtr hProfile);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern IntPtr cmsCreateTransformTHR(
      IntPtr contextId,
      IntPtr inputProfile,
      uint inputFormat,
      IntPtr outputProfile,
      uint outputFormat,
      uint intent,
      uint dwFlags);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern void cmsDeleteTransform(IntPtr hTransform);

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
    internal static extern void cmsDoTransform(IntPtr hTransform, byte[] inputBuffer, byte[] outputBuffer, uint size);
  }
}
