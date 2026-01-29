using woql;

namespace woqltest;

public static class StreamUtil
{
    public static byte[] BitsToBytes(Action<OutputBitStream> writer)
    {
        using (var stream = new MemoryStream())
        {
            using (var bitStream = new OutputBitStream(stream))
            {
                writer(bitStream);
            }
            return stream.ToArray();
        }
    }

    public static byte[] WriteBytes(Action<MemoryStream> writer)
    {
        using (var stream = new MemoryStream())
        {
            writer(stream);
            stream.Flush();
            return stream.ToArray();
        }
    }
    
    public static byte[] WriteShorts(Action<UShortOutput> writer)
    {
        var output = new UShortOutput();
        writer(output);
        return output.ToArray();
    }
}

public class UShortOutput
{
    private MemoryStream _output = new MemoryStream();
    private byte[] _buffer = new byte[2];

    public void Write(params ushort[] values)
    {
        foreach (var value in values)
        {
            BitConverter.TryWriteBytes(_buffer, value);
            _output.Write(_buffer);
        }
    }

    public byte[] ToArray()
    {
        _output.Flush();
        return _output.ToArray();
    }
}