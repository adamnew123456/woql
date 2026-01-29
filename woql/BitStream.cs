using System.Diagnostics;

namespace woql;

public sealed class InputBitStream
{
    private Stream _stream;
    private int _cursor;
    private int _bitsInBuffer;
    private byte[] _byteBuffer;
    
    public InputBitStream(Stream stream)
    {
        _stream = stream;
        _byteBuffer = new byte[1];
    }
    
    /// Reads up to 8 bytes from the input stream, storing them in the bit buffer.
    private void FillBuffer()
    {
        Debug.Assert(ReadyBits == 0, "Non-empty buffer was passed to FillBuffer");
        _cursor = 0;
        _bitsInBuffer = 8 * _stream.Read(_byteBuffer, 0, 1);
    }

    /// The number of bits readable in the current buffer.
    private int ReadyBits => _bitsInBuffer - _cursor;

    /// Reads between 1-64 bites from the stream. Returns the value of the bits, as well as the
    /// number of bits consumed in case the read was short.
    public ulong ReadBits(int bits, out int consumed)
    {
        Debug.Assert(bits > 0 && bits <= 64, "Must read 1-64 bits in ReadBits");
        
        var value = 0ul;
        consumed = 0;
        if (ReadyBits == 0)
        {
            FillBuffer();
            if (ReadyBits == 0) return value;
        }
        
        // Align to bytes first. We want to read as many bytes as possible since they do not
        // require masking, we can just shift them into the output value.
        var currentByte = _cursor / 8;
        var partialByte = _cursor % 8;
        if (partialByte != 0)
        {
            // Example:
            //
            //  _byteBuffer = [abcdefgh, ...]
            //  _cursor = 2
            //  bits = 5 (should return "cdefg" and leave "h")
            //
            //  - bitsToMask = 8 - partialByte = 6 (in byte after cursor)
            //  - rawRead = _byteBuffer[currentByte] & 0b00111111 = cdefgh
            //  - bitsToRead = Min(5, bitsToMask) = 5
            //  - bitsLeftover = bitsToMask - bitsToRead = 1
            //  - value = rawRead >> bitsLeftover = rawRead >> 1 = cdefg
            var bitsToMask = 8 - partialByte;
            var bitsToRead = Math.Min(bits, bitsToMask);
            var bitsLeftover = bitsToMask - bitsToRead;
            var rawRead = _byteBuffer[currentByte] & ((1 << bitsToMask) - 1);
            value = (ulong)(rawRead >> bitsLeftover);
            currentByte++;
            _cursor += bitsToRead;
            bits -= bitsToRead;
            consumed += bitsToRead;
        }

        // Read as many whole bytes as possible. Each byte we read here saves work shifting and
        // masking that we would otherwise do on partial bytes.
        while (bits >= 8)
        {
            if (ReadyBits == 0)
            {
                FillBuffer();
                if (ReadyBits == 0) return value;
                currentByte = 0;
            }
            
            value = (value << 8) | _byteBuffer[currentByte];
            currentByte++;

            _cursor += 8;
            bits -= 8;
            consumed += 8;
        }
        
        // Cleanup any partial bits at the head of the buffer.
        if (bits > 0)
        {
            if (ReadyBits == 0)
            {
                FillBuffer();
                if (ReadyBits == 0) return value;
                currentByte = 0;
            }
            
            // Example:
            //
            //  _byteBuffer = [abcdefgh, ijklmnop, ...]
            //  _cursor = 8
            //  bits = 3 (should return "ijk" and leave "lmnop")
            //
            //  - bitsLeftover = 8 - bits = 5
            //  - read = _byteBuffer[currentByte] >> bitsLeftover = ijk
            //  - value = (value << bits) | read
            var bitsLeftover = 8 - bits;
            var read = (ulong)(_byteBuffer[currentByte] >> bitsLeftover);
            value = (value << bits) | read;
            _cursor += bits;
            consumed += bits;
        }
        return value;
    }
}

public sealed class OutputBitStream : IDisposable
{
    private Stream _stream;
    private ulong _buffer;
    private int _bitsInBuffer;
    private byte[] _byteBuffer;
    
    public OutputBitStream(Stream stream)
    {
        _stream = stream;
        _byteBuffer = new byte[8];
    }

    /// Flushes any remaining bits to the stream. Does not close the underlying stream.
    public void Dispose()
    {
        Flush();
    }

    /// Writes out a full buffer of bits to the output stream.
    private void FlushFullBits()
    {
        Debug.Assert(_bitsInBuffer == 64, "Non-full buffer was passed to FlushFullBits");
        BitConverter.TryWriteBytes(_byteBuffer, _buffer);
        if (BitConverter.IsLittleEndian) Array.Reverse(_byteBuffer);
        _stream.Write(_byteBuffer);
        _bitsInBuffer = 0;
        _buffer = 0;
    }
    
    // A note about bis positioning: when we write the buffer we put all new bits into the
    // least-significant portion, with future writes shifting up the already-written data.
    //
    // This works fine for normal writes but requires extra work on the flush. To make sure
    // the partial data is in the most-significant part of the byte, we have to shift up by
    // the data we didn't read during partial flush.
    
    /// Writes out a partial buffer of bits to the output stream. This writes only the minimum
    /// number of bytes required to store all the bits, but does pad the value out if it is not
    /// an even multiple of bytes.
    public void Flush()
    {
        if (_bitsInBuffer == 0) return;
        var unwritten = 64 - _bitsInBuffer;
        _buffer <<= unwritten;
        
        BitConverter.TryWriteBytes(_byteBuffer, _buffer);
        var bytesUsed = (_bitsInBuffer + 7) / 8;
        if (BitConverter.IsLittleEndian) Array.Reverse(_byteBuffer);

        _bitsInBuffer = 0;
        _buffer = 0;
        _stream.Write(_byteBuffer, 0, bytesUsed);
        _stream.Flush();
    }

    /// Writes between 1-64 of the value's bits into the stream. If fewer than 64 bits are written,
    /// only the least significant bits of the input are written.
    public void WriteBits(ulong value, int bits)
    {
        Debug.Assert(bits > 0 && bits <= 64, "Must write 1-64 bits in WriteBits");
        if (_bitsInBuffer == 64) FlushFullBits();
        
        var firstSlice = Math.Min(64 - _bitsInBuffer, bits);
        var secondSlice = bits - firstSlice;
        var firstSliceValue = value >> secondSlice;
        _buffer = (_buffer << firstSlice) | firstSliceValue;
        _bitsInBuffer += firstSlice;
        if (secondSlice == 0) return;
        
        FlushFullBits();
        var secondSliceValue = value & (ulong)((1 << secondSlice) - 1);
        _buffer = secondSliceValue;
        _bitsInBuffer = secondSlice;
    }
}