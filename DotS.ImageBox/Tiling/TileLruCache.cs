using System;
using System.Collections.Generic;
using System.Drawing;

namespace DotS
{
  /// <summary>
  /// UI-thread-exclusive LRU cache for decoded tile <see cref="Bitmap" /> instances.
  /// Automatically disposes evicted bitmaps.
  /// </summary>
  internal sealed class TileLruCache : IDisposable
  {
    private readonly Dictionary<TileKey, LinkedListNode<CacheEntry>> _map;

    private readonly LinkedList<CacheEntry> _lru;

    private long _maxBytes;

    private long _currentBytes;

    private bool _disposed;

    public TileLruCache(long maxBytes)
    {
      if (maxBytes < 1L)
      {
        throw new ArgumentOutOfRangeException("maxBytes", maxBytes, "maxBytes must be positive.");
      }

      _maxBytes = maxBytes;
      _map = new Dictionary<TileKey, LinkedListNode<CacheEntry>>();
      _lru = new LinkedList<CacheEntry>();
    }

    public int Count
    {
      get { return _map.Count; }
    }

    public long CurrentBytes
    {
      get { return _currentBytes; }
    }

    public long MaxBytes
    {
      get { return _maxBytes; }
      set
      {
        if (value < 1L)
        {
          throw new ArgumentOutOfRangeException("value", value, "MaxBytes must be positive.");
        }

        _maxBytes = value;
        this.EvictExcess();
      }
    }

    public bool TryGet(TileKey key, bool promoteToMru, out Bitmap bitmap)
    {
      bitmap = null;
      if (_disposed)
      {
        return false;
      }

      LinkedListNode<CacheEntry> node;
      if (!_map.TryGetValue(key, out node))
      {
        return false;
      }

      if (promoteToMru && node != _lru.First)
      {
        _lru.Remove(node);
        _lru.AddFirst(node);
      }

      bitmap = node.Value.Bitmap;
      return true;
    }

    public void TouchIfPresent(TileKey key)
    {
      if (_disposed)
      {
        return;
      }

      LinkedListNode<CacheEntry> node;
      if (_map.TryGetValue(key, out node) && node != _lru.First)
      {
        _lru.Remove(node);
        _lru.AddFirst(node);
      }
    }

    public void Put(TileKey key, Bitmap bitmap, long byteSize)
    {
      if (bitmap == null)
      {
        throw new ArgumentNullException("bitmap");
      }

      if (_disposed)
      {
        bitmap.Dispose();
        return;
      }

      if (byteSize < 0L)
      {
        byteSize = 0L;
      }

      LinkedListNode<CacheEntry> existing;
      if (_map.TryGetValue(key, out existing))
      {
        _lru.Remove(existing);
        _map.Remove(key);
        _currentBytes -= existing.Value.ByteSize;
        existing.Value.Bitmap.Dispose();
      }

      CacheEntry entry = new CacheEntry(key, bitmap, byteSize);
      LinkedListNode<CacheEntry> node = _lru.AddFirst(entry);
      _map[key] = node;
      _currentBytes += byteSize;

      this.EvictExcess();
    }

    public void Clear()
    {
      LinkedListNode<CacheEntry> node = _lru.First;
      while (node != null)
      {
        node.Value.Bitmap.Dispose();
        node = node.Next;
      }

      _lru.Clear();
      _map.Clear();
      _currentBytes = 0L;
    }

    public void Dispose()
    {
      if (_disposed)
      {
        return;
      }

      _disposed = true;
      this.Clear();
    }

    private void EvictExcess()
    {
      while (_currentBytes > _maxBytes && _lru.Last != null)
      {
        LinkedListNode<CacheEntry> victim = _lru.Last;
        _lru.RemoveLast();
        _map.Remove(victim.Value.Key);
        _currentBytes -= victim.Value.ByteSize;
        victim.Value.Bitmap.Dispose();
      }
    }

    private struct CacheEntry
    {
      public readonly TileKey Key;

      public readonly Bitmap Bitmap;

      public readonly long ByteSize;

      public CacheEntry(TileKey key, Bitmap bitmap, long byteSize)
      {
        this.Key = key;
        this.Bitmap = bitmap;
        this.ByteSize = byteSize;
      }
    }
  }
}
