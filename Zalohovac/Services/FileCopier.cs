using System.Diagnostics;

namespace Zalohovac.Services;

/// <summary>
/// Bufferovane kopirovani souboru se sdilenym ctenim (soubory otevrene jinym procesem jdou zkopirovat,
/// pokud je proces nezamkl exkluzivne) a prubeznym hlasenim prenesenych bajtu.
/// </summary>
internal sealed class FileCopier
{
    private const int BufferSize = 1024 * 1024;
    private readonly byte[] _buffer = new byte[BufferSize];

    public void Copy(string source, string destination, CancellationToken ct, Action<long> onBytes)
    {
        var info = new FileInfo(source);
        var partial = destination + ".lvpart";
        try
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete, BufferSize, FileOptions.SequentialScan))
            using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
            {
                if (info.Length > 0)
                    output.SetLength(info.Length);
                long written = 0;
                int read;
                while ((read = input.Read(_buffer, 0, _buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    output.Write(_buffer, 0, read);
                    written += read;
                    onBytes(read);
                }

                if (output.Length != written)
                    output.SetLength(written);
            }

            File.Move(partial, destination, overwrite: true);
            TryCopyTimestamps(info, destination);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }
    }

    private static void TryCopyTimestamps(FileInfo source, string destination)
    {
        try
        {
            File.SetCreationTimeUtc(destination, source.CreationTimeUtc);
            File.SetLastWriteTimeUtc(destination, source.LastWriteTimeUtc);
        }
        catch (Exception)
        {
            // casove znacky nejsou kriticke
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception)
        {
        }
    }
}

/// <summary>Klouzave mereni rychlosti prenosu.</summary>
internal sealed class SpeedMeter
{
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private long _lastBytes;
    private double _lastTime;
    private double _speed;

    public double Update(long totalBytes)
    {
        var now = _sw.Elapsed.TotalSeconds;
        var dt = now - _lastTime;
        if (dt >= 0.5)
        {
            var instant = (totalBytes - _lastBytes) / dt;
            _speed = _speed <= 0 ? instant : _speed * 0.6 + instant * 0.4;
            _lastBytes = totalBytes;
            _lastTime = now;
        }

        return _speed;
    }

    public TimeSpan Elapsed => _sw.Elapsed;
}
