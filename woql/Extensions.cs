using System.Diagnostics;

namespace woql;

public static class Extensions
{
    /// Reads the values of the array from the destination, without any padding, in order from
    /// the first value to the last.
    public static void ReadArray(this Span<byte> source, Span<ushort> values)
    {
        var offset = 0;
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = BitConverter.ToUInt16(source.Slice(offset));
            offset += sizeof(ushort);
        }
    }
    
    public static void ReadArray(this byte[] source, Span<ushort> values) =>
        ReadArray(source.AsSpan(), values);

    /// Writes the values of the array into the destination, without any padding, in order from
    /// the first value to the last. Returns the slice of the input span that was written.
    public static Span<byte> WriteArray(this Span<byte> destination, Span<ushort> values)
    {
        var offset = 0;
        foreach (var v in values)
        {
            BitConverter.TryWriteBytes(destination.Slice(offset), v);
            offset += sizeof(ushort);
        }

        return destination.Slice(0, offset);
    }

    public static Span<byte> WriteArray(this byte[] destination, Span<ushort> values) =>
        WriteArray(destination.AsSpan(), values);

    public static IEnumerable<T> Reversed<T>(this List<T> list)
    {
        for (var i = list.Count - 1; i >= 0; i--)
            yield return list[i];
    }

    public static long LapMilliseconds(this Stopwatch stopwatch)
    {
        var ms = stopwatch.ElapsedMilliseconds;
        stopwatch.Restart();
        return ms;
    }
}