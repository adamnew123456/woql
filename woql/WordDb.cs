using System.Collections;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using woql.guess;

namespace woql;

public sealed class WordDb
{
    // WORD LIST
    //
    // We expect that the word list will be small enough to fit into memory. The only concern
    // here is packing it into as small an on-disk size as possible. gzip does a good first pass,
    // but we can beat it with a more specific algorithm.
    //
    // $ LC_ALL=C grep -E '^[a-z]{5}$' /usr/share/dict/words | wc -c
    // 28002
    // $ LC_ALL=C grep -E '^[a-z]{5}$' /usr/share/dict/words | gzip -c | wc -c
    // 11965
    //
    // All words are composed of a fixed number ASCII lowercase letters. Each latter can be
    // packed into 5 bits giving 25 bits for a typical 5 letter board. We're not wasting space
    // aligning these to the byte except at the very end of the file, so it really is 5 bits per
    // letter except for some 0-7 bit padding at the very end of the file.
    //
    // 00000111 11222223 33334444 40000011 ...
    //
    // Each letter is 5 bits in order to store values 0-25, but this leaves a hole for the values 26-31.
    // We can take advantage of this to store extra information in the unused values. In this case we
    // use the following scheme:
    //
    // - All words are encoded in lexicographic order.
    // - The encoder knows the last word that was encoded.
    // - When encoding a new word, the encoder counts how many characters are shared with the
    //   beginning of the previous word. If that count is at least 2, it writes out a value from
    //   26-30 instead of the first letter. It then skips the shared prefix and writes out only
    //   the characters after it. 26-01 gives a range of 2-7 characters (ignoring 1 since it
    //   doesn't save any space)
    // - After the end of the final word, the encoder writes out the value 31.
    //
    // Using variable-length prefixes lets us take advantage of longer shared prefixes like 'sto' and
    // 'cha' while still giving us savings even with less common prefixes like 'sn' and 'si'. The total
    // size for this scheme is 9249 bytes after padding the final byte.
    //
    // OPTIMAL WORD
    // After the end of the word list, we also write out the index of the optimal initial guess for that
    // word database. This solves a significant amount of time when solving, since the optimal guess does
    // not change but it requires the most work to compute.
    //
    // The initial word is written as a 16-bit integer.

    /// The number of bits a single letter requires in our encoding. Letters are lowercase ASCII
    /// letters of which there are 26.
    private const int LETTER_BITS = 5;

    /// The first value that's treated as a prefix sharing marker.
    private const int PREFIX_BASE = 26;

    /// The minimum number of characters required to prefix share. Is 2 rather than 1 because
    /// sharing 1 character would not reduce the storage requirement.
    private const int MIN_PREFIX_LEN = 2;

    /// The maximum number of characters required to prefix share. Is 6 rather than 7 because we
    /// reserve one letter to mark the end of the file.
    private const int MAX_PREFIX_LEN = 6;

    /// Letter indicating the end of the file.
    private const int EOF_LETTER = (1 << LETTER_BITS) - 1;

    /// Compresses the sorted list of words and writes the result onto the output stream. Returns
    /// the number of words written.
    public static void EncodeWordList(List<string> sortedWords, int wordLength, Stream output)
    {
        var (bestInitialGuess, _) = WordGuess.FindLowestEntropyGuess(sortedWords, sortedWords);
        
        using (var bitStream = new OutputBitStream(output))
        {
            bitStream.WriteBits((ulong)wordLength, LETTER_BITS);

            var bestGuessIndex = -1;
            var lastWord = new string('a', wordLength);
            foreach (var (word, wordPosition) in sortedWords.Select((w, i) => (word: w, index: i)))
            {
                Debug.Assert(word.Length == wordLength);
                if (bestGuessIndex == -1 && bestInitialGuess == word)
                    bestGuessIndex = wordPosition;
                
                var wordLower = word.ToLowerInvariant();
                var commonPrefix = wordLower.Zip(lastWord).TakeWhile(pair => pair.First == pair.Second).Count();
                if (commonPrefix < MIN_PREFIX_LEN)
                {
                    // A common prefix of 1 doesn't have any advantage over just repeating the
                    // original character
                    commonPrefix = 0;
                }
                else
                {
                    commonPrefix = Math.Min(commonPrefix, MAX_PREFIX_LEN);
                    bitStream.WriteBits((ulong)((commonPrefix - MIN_PREFIX_LEN) + PREFIX_BASE), LETTER_BITS);
                }

                for (int i = commonPrefix; i < word.Length; i++)
                {
                    Debug.Assert(wordLower[i] >= 'a' && wordLower[i] <= 'z', $"Word {word} is not ASCII");
                    var coding = wordLower[i] - 'a';
                    bitStream.WriteBits((ulong)coding, LETTER_BITS);
                }

                lastWord = word;
            }

            bitStream.WriteBits(EOF_LETTER, LETTER_BITS);
            bitStream.WriteBits((ulong)bestGuessIndex, 16);
        }
    }

    /// Decompresses the sorted list of words from the input stream. Returns a list giving
    /// the list of words, along with the lengths of words in the stream and the best initial
    /// guess word.
    public static List<string> DecodeWordList(Stream input, out int wordLength, out string bestGuess)
    {
        var bitStream = new InputBitStream(input);
        var result = new List<string>();

        int consumed;
        wordLength = (int)bitStream.ReadBits(LETTER_BITS, out consumed);
        Debug.Assert(wordLength > 0 && wordLength < 32);
        Debug.Assert(consumed == LETTER_BITS);

        var word = new char[wordLength];
        Array.Fill(word, 'a');
        while (true)
        {
            var firstChar = (byte)bitStream.ReadBits(LETTER_BITS, out consumed);
            Debug.Assert(consumed == LETTER_BITS);
            if (firstChar == EOF_LETTER) break;

            int readStart;
            if (firstChar >= PREFIX_BASE)
            {
                var prefixSize = firstChar - PREFIX_BASE + MIN_PREFIX_LEN;
                readStart = prefixSize;
            }
            else
            {
                word[0] = (char)('a' + firstChar);
                readStart = 1;
            }

            for (var i = readStart; i < wordLength; i++)
            {
                var rawChar = (byte)bitStream.ReadBits(LETTER_BITS, out consumed);
                Debug.Assert(consumed == LETTER_BITS);
                word[i] = (char)('a' + rawChar);
            }

            result.Add(new string(word));
        }

        var bestGuessIndex = (int) bitStream.ReadBits(16, out _);
        bestGuess = result[bestGuessIndex];
        return result;
    }
}

// WORD CHAIN
//
// An important type of query to answer is "find all words that have an A in the second position".
// There's two ways to frame this question: an absolute way, "find all words that have an A in the
// second position", and a relative way, "find all words that have the same letter in the third
// position as word X". THe relative question is more compact because there's only a few positions
// you can ask the question of. The absolute question must have an answer for each letter*position
// combo.
//
// We only need to answer the absolute question once, to find the first word with that particular
// letter positioning. Once we have an exemplar we can keep asking the relative question until we
// run out of answers. This lets us use the more compact form for most cases and only use the larger
// version to find the first word.
//
// We store position values as 16-bit unsigned integers since Debian /usr/share/dict/words
// counts just shy of 65k words:
// 
// $ LC_ALL=C grep -E '^[a-z]+$' /usr/share/dict/words | wc -l
// 63875
//
// The chain contains two parts:
//
// - An initial matrix, a 26xNUMLETTER matrix (ordered by position then letter) that gives
//   the index of the first word in the chain with that letter in that position.
//
// - The chain entries, one per word containing NUMLETTER positions. Each position gives
//   the next word in the chain with that letter in that position.

/// Interface for de/serializing the word chain and performing basic queries on it.
public sealed class WordChain
{
    /// The number of letters in the alphabet. All words are stored lower-case and only ASCII is supported.
    public const int LETTERS = 26;
    
    /// Position chain indicating no word exists for the given letter X position pair.
    public const ushort NO_POSITION = 0xFFFF;

    private ushort[] _initMatrix;
    private ushort[] _chain;
    private int _wordCount;
    public int WordLength { get; private set; }

    public WordChain(List<string> sortedWords, int wordLength)
    {
        WordLength = wordLength;
        _wordCount = sortedWords.Count;
        _initMatrix = new ushort[wordLength * LETTERS];
        _chain = new ushort[_wordCount * wordLength];
        BuildChain(sortedWords);
    }

    private void BuildChain(List<string> sortedWords)
    {
        // Processing the word list backwards lets us save space: if we always record the *last*
        // known word with a given letter X position combo, that's the *next* known word when
        // read front to back. At the start that's just our initial matrix.
        Array.Fill(_initMatrix, NO_POSITION);

        var wordOffset = _chain.Length;
        var currentWord = sortedWords.Count;
        foreach (var word in sortedWords.Reversed())
        {
            Debug.Assert(word.Length == WordLength);
            wordOffset -= word.Length;
            currentWord--;
            for (var letterPos = 0; letterPos < WordLength; letterPos++)
            {
                var matrixOffset = (letterPos * LETTERS) + (word[letterPos] - 'a');
                _chain[wordOffset + letterPos] = _initMatrix[matrixOffset];
                _initMatrix[matrixOffset] = (ushort) currentWord;
            }
        }
    }

    /// Returns an enumerable that scans the chain for all words that have the given letter at
    /// the given position.
    public IEnumerable<int> Query(int letterPos, char letter)
    {
        Debug.Assert(letterPos >= 0 && letterPos < WordLength);
        Debug.Assert(letter >= 'a' && letter <= 'z');

        var matrixPos = (letterPos * LETTERS) + (letter - 'a');
        var current = _initMatrix[matrixPos];
        if (current == NO_POSITION)
            yield break;

        while (current != NO_POSITION)
        {
            yield return current;
            
            var chainPos = (current * WordLength) + letterPos;
            current = _chain[chainPos];
        }
    }
    
    /// Returns an enumerable that includes all valid words *not* returned by the provided query result.
    /// The query result must return words in order without duplicates.
    public IEnumerable<int> InvertQuery(IEnumerable<int> query)
    {
        var rangeStart = 0;
        foreach (var found in query)
        {
            while (rangeStart < found)
            {
                yield return rangeStart;
                rangeStart++;
            }
            rangeStart++;
        }

        while (rangeStart < _wordCount)
        {
            yield return rangeStart;
            rangeStart++;
        }
    }
}

// WORD COUNTS
//
// The other major type of query is "find all words that have between X (or between X and Y)
// occurrences of a letter". This can be done with the letter chain but it's not ideal.
// Because this type of query is non-positional, and the chain only encodes positional info,
// we end up with a large disjunction for a simple query like "find all words with at least two
// r's": (word[0] == 'r' && word[1] == 'r') || (word[0] == 'r' && word[2] == 'r') || ... all the
// way out for each unique pairing.
//
// Instead, we build a structure like the word chain, but that only contains entries for words
// that contain a certain number of a letter. This gives us an initial matrix of NLETTER * 26
// (for chains of words that contain 1-NLETTER occurrences of each letter).
//
// After is the chain. Naively we could store a ushort for each letter, giving 52 bytes per
// letter or 208 kilobytes for 4000 words. We can do better though if we store only 7 ushorts
// for each word. The first two are a mask indicating which of the 26 letters are indicated
// by the remaining 5 ushorts. Then those 5 are the indices of words sharing the corresponding
// letter from the mask. The 1st of the 5 is for the lowest letter included in the mask (going
// from a-z), the 2nd for the next lowest, etc. Some letters will be unused if the word repeats
// letters but we have to have space for all of them so that we know what position the Nth word's
// 7 values are at. This gives us 14 bytes per letter or 56 kilobytes.

public sealed class WordCounts
{
    private ushort[] _initMatrix;
    private ushort[] _chain;
    public int WordLength { get; private set; }

    public WordCounts(List<string> sortedWords, int wordLength)
    {
        WordLength = wordLength;
        _initMatrix = new ushort[wordLength * WordChain.LETTERS];
        _chain = new ushort[sortedWords.Count * (2 + wordLength)];
        BuildChain(sortedWords);
    }

    public static void CountLetters(string word, int[] counts)
    {
        Array.Fill(counts, 0);
        foreach (var ch in word)
        {
            counts[ch - 'a']++;
        }
    }

    private static int WordMask(int[] letterCounts)
    {
        var mask = 0;
        for (var i = WordChain.LETTERS - 1; i >= 0; i--)
        {
            mask <<= 1;
            if (letterCounts[i] > 0)
                mask |= 1;
        }
        return mask;
    }

    private static int ChainOffsetForLetter(int wordMask, char letter)
    {
        // Return a value relative to the start of the word entry, including the mask
        var index = 2;
        var letterNum = letter - 'a';
        var letterMask = 1;
        for (var i = 0; i < letterNum; i++)
        {
            if ((wordMask & letterMask) != 0)
                index++;
            letterMask <<= 1;
        }
        return index;
    }
    
    private void BuildChain(List<string> sortedWords)
    {
        // Like with WordChain, we process the list backwards to save space. The matrix acts as
        // our scratch space and at the end it contains the first word for each letter X count pair.
        Array.Fill(_initMatrix, WordChain.NO_POSITION);

        var wordOffset = _chain.Length;
        var currentWord = sortedWords.Count;
        var letterCounts = new int[WordChain.LETTERS]; 
        foreach (var word in sortedWords.Reversed())
        {
            Debug.Assert(word.Length == WordLength);
            wordOffset -= WordLength + 2;
            currentWord--;
            CountLetters(word, letterCounts);
            var mask = WordMask(letterCounts);
            _chain[wordOffset] = (ushort)(mask & 0xFFFF);
            _chain[wordOffset + 1] = (ushort)((mask >> 16) & 0xFFFF);
            var letterInWord = 0;
            for (var letter = 0; letter < WordChain.LETTERS; letter++)
            {
                if (letterCounts[letter] == 0) continue;
                var matrixOffset = ((letterCounts[letter] - 1) * WordChain.LETTERS) + letter;
                _chain[wordOffset + 2 + letterInWord] = _initMatrix[matrixOffset];
                _initMatrix[matrixOffset] = (ushort)currentWord;
                letterInWord++;
            }
        }
    }
    
    /// Returns an enumerable that scans the chain for all words containing the given number of occurrences of the given letter.
    public IEnumerable<int> Query(int count, char letter)
    {
        Debug.Assert(count >= 0 && count <= WordLength);
        Debug.Assert(letter >= 'a' && letter <= 'z');

        var matrixPos = ((count - 1) * WordChain.LETTERS) + (letter - 'a');
        var current = _initMatrix[matrixPos];
        if (current == WordChain.NO_POSITION)
            yield break;

        while (current != WordChain.NO_POSITION)
        {
            yield return current;

            var maskPos = current * (WordLength + 2);
            var mask = _chain[maskPos] | (_chain[maskPos + 1] << 16);
            var chainOffset = ChainOffsetForLetter(mask, letter);
            current = _chain[maskPos + chainOffset];
        }
    }
}