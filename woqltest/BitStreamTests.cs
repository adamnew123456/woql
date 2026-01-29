namespace woqltest;
using woql;

[TestFixture]
public class BitStreamTests
{
    [Test]
    public void Output_64Bits_1Write()
    {
        // Simplest case: just copy from our input to the buffer
        using (var stream = new MemoryStream())
        {
            using (var bitStream = new OutputBitStream(stream))
            {
                bitStream.WriteBits(0x12345678abcdef98ul, 64);
            }
            
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x12));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x34));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x56));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x78));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xab));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcd));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xef));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x98));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Output_64Bits_64Writes()
    {
        // To get the same order of bits as the 1-write case, we have to move the current bit (from
        // most significant to least significant) into the bottom of the input value.
        using (var stream = new MemoryStream())
        {
            var seedValue = 0x12345678abcdef98ul;
            using (var bitStream = new OutputBitStream(stream))
            {
                for (var i = 63; i >= 0; i--)
                {
                    bitStream.WriteBits(seedValue >> i, 1);
                }
            }
            
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x12));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x34));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x56));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x78));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xab));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcd));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xef));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x98));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Output_32Bits_32Writes()
    {
        // To get the same order of bits as the 1-write case, we have to move the current bit (from
        // most significant to least significant) into the bottom of the input value.
        using (var stream = new MemoryStream())
        {
            var seedValue = 0x12345678ul;
            using (var bitStream = new OutputBitStream(stream))
            {
                for (var i = 31; i >= 0; i--)
                {
                    bitStream.WriteBits(seedValue >> i, 1);
                }
            }
            
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x12));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x34));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x56));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x78));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Output_31Bits_31Writes()
    {
        // To get the same order of bits as the 1-write case, we have to move the current bit (from
        // most significant to least significant) into the bottom of the input value.
        using (var stream = new MemoryStream())
        {
            var seedValue = 0x12345678ul;
            using (var bitStream = new OutputBitStream(stream))
            {
                for (var i = 30; i >= 0; i--)
                {
                    bitStream.WriteBits(seedValue >> i, 1);
                }
            }
            
            // The bit we didn't write shifts the value up, seedValue << 1 == 0x2468acf0
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x24));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x68));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xac));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xf0));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Output_128Bits_2Writes()
    {
        // Requires working with multiple buffers, so we can validate the full flush logic.
        using (var stream = new MemoryStream())
        {
            var seedValue = 0x12345678abcdef98ul;
            var seedValue2 = ~seedValue;
            using (var bitStream = new OutputBitStream(stream))
            {
                bitStream.WriteBits(seedValue, 64);
                bitStream.WriteBits(seedValue2, 64);
            }
            
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x12));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x34));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x56));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x78));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xab));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcd));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xef));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x98));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xed));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcb));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xa9));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x87));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x54));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x32));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x10));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x67));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Output_128Bits_7Writes()
    {
        // Combine buffer straddling with requiring multiple buffers:
        //
        // 1-3. Write 20 bits from the first buffer 3 times
        // 4. Write 4 bits from the first buffer and 16 from the second.
        // 5-6. Write 20 bits from the second buffer twice.
        // 7. Write 8 bits from the second buffer.
        using (var stream = new MemoryStream())
        {
            var seedValue = 0x12345678abcdef98ul;
            var seedValue2 = ~seedValue;
            using (var bitStream = new OutputBitStream(stream))
            {
                bitStream.WriteBits(seedValue >> 44, 20);
                bitStream.WriteBits(seedValue >> 24, 20);
                bitStream.WriteBits(seedValue >> 4, 20);
                var mask4Bits = (1 << 4) - 1;
                var firstSeedPart = (seedValue & (ulong)mask4Bits) << 16;
                bitStream.WriteBits(firstSeedPart | (seedValue2 >> 48), 20);
                bitStream.WriteBits(seedValue2 >> 28, 20);
                bitStream.WriteBits(seedValue2 >> 8, 20);
                bitStream.WriteBits(seedValue2, 8);
            }
            
            stream.Seek(0, SeekOrigin.Begin);
            Assert.That(stream.ReadByte(), Is.EqualTo(0x12));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x34));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x56));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x78));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xab));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcd));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xef));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x98));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xed));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xcb));
            Assert.That(stream.ReadByte(), Is.EqualTo(0xa9));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x87));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x54));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x32));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x10));
            Assert.That(stream.ReadByte(), Is.EqualTo(0x67));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }
    }
    
    [Test]
    public void Input_64Bits_1Read()
    {
        var seedValue = 0x12345678abcdef98ul;
        var buffer = BitConverter.GetBytes(seedValue);
        if (BitConverter.IsLittleEndian) Array.Reverse(buffer);
        
        using (var stream = new MemoryStream(buffer))
        {
            var bitStream = new InputBitStream(stream);
            Assert.That(bitStream.ReadBits(64, out var consumed), Is.EqualTo(seedValue));
            Assert.That(consumed, Is.EqualTo(64));
        }
    }
    
    [Test]
    public void Input_64Bits_64Reads()
    {
        var seedValue = 0x12345678abcdef98ul;
        var buffer = BitConverter.GetBytes(seedValue);
        if (BitConverter.IsLittleEndian) Array.Reverse(buffer);
        var value = 0ul;
        
        using (var stream = new MemoryStream(buffer))
        {
            var bitStream = new InputBitStream(stream);
            for (int i = 0; i < 64; i++)
            {
                value = (value << 1) | bitStream.ReadBits(1, out var consumed);
                Assert.That(consumed, Is.EqualTo(1), "Incorrect consumption for bit {0}", i);
            }

            Assert.That(value, Is.EqualTo(seedValue));
        }
    }
    
    [Test]
    public void Input_64Bits_4Reads()
    {
        var seedValue = 0x12345678abcdef98ul;
        var buffer = BitConverter.GetBytes(seedValue);
        if (BitConverter.IsLittleEndian) Array.Reverse(buffer);
        var value = 0ul;
        
        using (var stream = new MemoryStream(buffer))
        {
            var bitStream = new InputBitStream(stream);
            value = (value << 20) | bitStream.ReadBits(20, out var consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value = (value << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value = (value << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value = (value << 4) | bitStream.ReadBits(4, out consumed);
            Assert.That(consumed, Is.EqualTo(4));

            Assert.That(value, Is.EqualTo(seedValue));
        }
    }
    
    [Test]
    public void Input_128Bits_7Reads()
    {
        var seedValue = 0x12345678abcdef98ul;
        var seedValue2 = ~seedValue;
        var buffer = BitConverter.GetBytes(seedValue);
        var buffer2 = BitConverter.GetBytes(seedValue2);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(buffer);
            Array.Reverse(buffer2);
        }
        var value = 0ul;
        var value2 = 0ul;
        
        Array.Resize(ref buffer, 16);
        Array.Copy(buffer2, 0, buffer, 8, 8);
        
        using (var stream = new MemoryStream(buffer))
        {
            var bitStream = new InputBitStream(stream);
            value = (value << 20) | bitStream.ReadBits(20, out var consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value = (value << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value = (value << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));

            var combined = bitStream.ReadBits(20, out consumed); // 4 of value, 16 of value2
            value = (value << 4) | (combined >> 16);
            value2 = combined & 0xFFFF;
            Assert.That(consumed, Is.EqualTo(20));
            
            value2 = (value2 << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value2 = (value2 << 20) | bitStream.ReadBits(20, out consumed);
            Assert.That(consumed, Is.EqualTo(20));
            
            value2 = (value2 << 8) | bitStream.ReadBits(8, out consumed);
            Assert.That(consumed, Is.EqualTo(8));

            Assert.That(value2, Is.EqualTo(seedValue2));
            Assert.That(value, Is.EqualTo(seedValue));
        }
    }
}