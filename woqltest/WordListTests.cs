namespace woqltest;
using woql;

[TestFixture]
public class WordListTests
{
    private static void AssertRoundTrips(List<string> words, byte[] encoded)
    {
        using (var stream = new MemoryStream(encoded))
        {
            var outWords = WordDb.DecodeWordList(stream, out var wordLength, out var _);
            Assert.That(words[0].Length, Is.EqualTo(wordLength));
            Assert.That(words, Is.EqualTo(outWords));
        }
    }
    
    private static void DumpLetters(byte[] bits)
    {
        using (var stream = new MemoryStream(bits))
        {
            var consumed = 0;
            var position = 0;
            var bitStream = new InputBitStream(stream);
            while (true)
            {
                var current = bitStream.ReadBits(5, out consumed);
                if (consumed != 5) break;
                Console.WriteLine("Letter [{0}]: {1} ({2})", position, current, current + 'a');
                position++;
            }
        }
    }
    
    [Test]
    public void NoSharedLetters_One()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(1, 5);
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(4, 5);
            bits.WriteBits(5, 5);
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(0, 16);
        });

        var words = new List<string> { "bcdef" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
    
    [Test]
    public void NoSharedLetters_Two()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(1, 5);
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(4, 5);
            bits.WriteBits(5, 5);
            bits.WriteBits(6, 5);
            bits.WriteBits(7, 5);
            bits.WriteBits(8, 5);
            bits.WriteBits(9, 5);
            bits.WriteBits(10, 5);
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(0, 16);
        });

        var words = new List<string> { "bcdef", "ghijk" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
    
    [Test]
    public void OneSharedLetter()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(0, 5); // Shares a letter with "aaaaa", but the prefix isn't long enough to be used
            bits.WriteBits(1, 5);
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(4, 5);
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(0, 16);
        });

        var words = new List<string> { "abcde" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
    
    [Test]
    public void TwoSharedLetters()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(26, 5); // Shares two letters with "aaaaa"
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(4, 5);
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(0, 16);
        });

        var words = new List<string> { "aacde" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
    
    [Test]
    public void SharedLetters_MultiWord()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(26, 5); // Shares two with "aaaaa"
            bits.WriteBits(1, 5);
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(27, 5); // Shares three with "aabcd"
            bits.WriteBits(4, 5);
            bits.WriteBits(5, 5);
            bits.WriteBits(28, 5); // Shares four with "aabef"
            bits.WriteBits(6, 5);
            bits.WriteBits(29, 5); // Shares five with "aabeg"
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(1, 16);
        });

        var words = new List<string> { "aabcd", "aabef", "aabeg", "aabeg" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
    
    [Test]
    public void SharedLetters_BreakChain()
    {
        var expectedBytes = StreamUtil.BitsToBytes(bits =>
        {
            bits.WriteBits(5, 5); // Word length
            bits.WriteBits(26, 5); // Shares two with "aaaaa"
            bits.WriteBits(1, 5);
            bits.WriteBits(2, 5);
            bits.WriteBits(3, 5);
            bits.WriteBits(4, 5);
            bits.WriteBits(5, 5);
            bits.WriteBits(6, 5);
            bits.WriteBits(7, 5);
            bits.WriteBits(8, 5);
            bits.WriteBits(28, 5); // Shares four with "efghi"
            bits.WriteBits(9, 5);
            bits.WriteBits(31, 5); // EOF
            bits.WriteBits(1, 16);
        });

        var words = new List<string> { "aabcd", "efghi", "efghj" };
        var actualBytes = StreamUtil.WriteBytes(stream =>
        {
            WordDb.EncodeWordList(words, words[0].Length, stream);
        });

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        AssertRoundTrips(words, actualBytes);
    }
}