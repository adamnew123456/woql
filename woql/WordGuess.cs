using System.Text;
using woql.query;

namespace woql.guess;

using System.Diagnostics;

/// The result of matching a guess against a word. Each guess result is a list of letter statuses,
/// each status corresponding to a letter from the guess.
public enum GuessResult
{
    /// Green: the letter at this position is correct.
    Exact,
    /// Yellow: the letter at this position is present in the word, but not at this position.
    /// This tracks the total count of letters in the word. If the word has two instances of a
    /// letter and the guess has three, only the first two copies of that letter can be Exact or
    /// Present. The third is NotPresent.
    Present,
    /// Gray: the word contains no occurrences of the letter at this position.
    NotPresent
}

public static class WordGuess
{
    /// Parses a guess result given by the user, containing the characters "gya" (Green, Yellow, grAy).
    public static List<GuessResult> ParseGuessResult(string result) =>
        result.Select(ch => ch switch
        {
            'g' => GuessResult.Exact,
            'y' => GuessResult.Present,
            'a' => GuessResult.NotPresent,
            _ => throw new ArgumentException($"Invalid guess character '{ch}', must be one of: gya", nameof(result))
        }).ToList();

    public static string DisplayGuessResult(IEnumerable<GuessResult> result) =>
        string.Join("", result.Select(r => r switch
        {
            GuessResult.Exact => 'g',
            GuessResult.Present => 'y',
            GuessResult.NotPresent => 'a',
            _ => throw new ArgumentException($"Invalid guess result: {r}")
        }));
    
    /// Evaluates a guess against the provided word. Returns an enumerable of guess results that
    /// corresponds to the letters of the guess word.
    public static IEnumerable<GuessResult> EvaluateGuess(string word, string guess)
    {
        Debug.Assert(word.Length == guess.Length, "word and guess have different lengths");
        
        var wordLetterCounts = new int[WordChain.LETTERS];
        WordCounts.CountLetters(word, wordLetterCounts);
        
        // See if we have any exact matches and if so remove them from the letter pool beforehand.
        // For example, if we guess ABACK for the word BRAIN, we should get aygaa because the first
        // A in ABACK is "consumed" by the third one which is exactly right.
        foreach (var (wordLetter, guessLetter) in word.Zip(guess))
        {
            if (wordLetter == guessLetter)
                wordLetterCounts[guessLetter - 'a']--;
        }

        foreach (var (wordLetter, guessLetter) in word.Zip(guess))
        {
            GuessResult status;
            if (wordLetter == guessLetter)
                status = GuessResult.Exact;
            else if (wordLetterCounts[guessLetter - 'a'] > 0)
            {
                status = GuessResult.Present;
                wordLetterCounts[guessLetter - 'a']--;
            }
            else
                status = GuessResult.NotPresent;

            yield return status;
        }
    }

    /// Evaluates every word as a guess against every other word. Returns the word that has is closest to dividing the
    /// available words in half, taking all possible guess responses into account.
    public static (string, int) FindLowestEntropyGuess(List<string> possibleWords, IEnumerable<string> guessWords)
    {
        string minEntropyGuess = null;
        var minGuessEntropy = int.MaxValue;
        foreach (var word in guessWords)
        {
            var entropy = FindGuessEntropy(possibleWords, word);
            if (entropy < minGuessEntropy)
            {
                minEntropyGuess = word;
                minGuessEntropy = entropy;
            }
        }
        Debug.Assert(minEntropyGuess != null);
        return (minEntropyGuess, minGuessEntropy);
    }

    /// Compiles a guess result into a word query representing that guess result.
    public static WordQuery Compile(IEnumerable<GuessResult> result, string guess)
    {
        WordQuery expression = null;
        
        var counts = new int[WordChain.LETTERS];
        var countStatus = new GuessResult[WordChain.LETTERS];
        Array.Fill(countStatus, GuessResult.NotPresent);
        // Repurposing of GuessResult here:
        // - If it's Exact, then the count is exactly correct. We found some Exact or Present
        //   and at least one NotPresent for that letter.
        // - If it's Present, then the count is at least the given value. We found Exact or
        //   Present but no NotPresent.
        // - If it's NotPresent, then we have no information because we didn't guess that letter.

        var charPos = 0;
        foreach (var (charResult, guessChar) in result.Zip(guess))
        {
            var key = guessChar - 'a';
            switch (charResult)
            {
                case GuessResult.Exact:
                {
                    counts[key]++;
                    
                    // Make sure we only 'promote' the count status. If we got a gray A and then
                    // a green A, we know there's exactly one A, don't revert to 'at least one A'
                    if (countStatus[key] == GuessResult.NotPresent)
                        countStatus[key] = GuessResult.Present;

                    var letterExpr = WordQuery.LetterAtPos(charPos, guessChar);
                    expression = expression == null ? letterExpr : expression.And(letterExpr);
                    break;
                }
                case GuessResult.Present:
                {
                    counts[key]++;
                    if (countStatus[key] == GuessResult.NotPresent)
                        countStatus[key] = GuessResult.Present;
                    var letterExpr = WordQuery.LetterAtPos(charPos, guessChar).Invert();
                    expression = expression == null ? letterExpr : expression.And(letterExpr);
                    break;
                }
                case GuessResult.NotPresent:
                {
                    countStatus[key] = GuessResult.Exact;
                    var letterExpr = WordQuery.LetterAtPos(charPos, guessChar).Invert();
                    expression = expression == null ? letterExpr : expression.And(letterExpr);
                    break;
                }
            }
            charPos++;
        }

        for (var letter = 0; letter < WordChain.LETTERS; letter++)
        {
            WordQuery currentNode;
            switch (countStatus[letter])
            {
                case GuessResult.Exact:
                    currentNode = WordQuery.LetterCount(guess.Length, counts[letter], (char)(letter + 'a'));
                    expression = expression == null ? currentNode : expression.And(currentNode);
                    break;
                case GuessResult.Present:
                    currentNode = WordQuery.LetterCountMin(guess.Length, counts[letter], (char)(letter + 'a'));
                    expression = expression == null ? currentNode : expression.And(currentNode);
                    break;
            }
        }

        Debug.Assert(expression != null);
        return expression;
    }
    
    /// Determines the entropy of this guess, by evaluating it against all input words and finding the largest group
    /// with the same guess result. Returns the size of that largest group.
    public static int FindGuessEntropy(IEnumerable<string> words, string guess)
    {
        var resultCounter = new Dictionary<ulong, int>();
        var largestGroupCount = 0;
        foreach (var word in words)
        {
            var packedResult = PackGuessResult(EvaluateGuess(word, guess));
            if (!resultCounter.TryAdd(packedResult, 1))
                resultCounter[packedResult]++;

            if (resultCounter[packedResult] > largestGroupCount)
                largestGroupCount = resultCounter[packedResult];
        }

        return largestGroupCount;
    }

    /// Packs a guess result into a 64-bit integer. This only supports words up to 32 characters
    /// in length, since each letter's guess result is packed into 2 bits.
    public static ulong PackGuessResult(IEnumerable<GuessResult> results)
    {
        var output = 0ul;
        foreach (var result in results)
        {
            output <<= 2;
            output |= result switch
            {
                // Don't use zero, we can use that as padding during unpack to determine how big the word is 
                GuessResult.Exact => 1ul,
                GuessResult.Present => 2ul,
                GuessResult.NotPresent => 3ul,
                _ => throw new ArgumentException($"Invalid guess result {result}")
            };
        }
        return output;
    }
    
    /// Unpacks a guess result from a 64-bit integer.
    public static IEnumerable<GuessResult> UnpackGuessResult(ulong packed)
    {
        var shift = 62;
        while (shift >= 0)
        {
            var unpacked = (packed >> shift) & 0x3;
            shift -= 2;
            if (unpacked == 0) continue;
            
            yield return unpacked switch
            {
                1 => GuessResult.Exact,
                2 => GuessResult.Present,
                _ => GuessResult.NotPresent
            };
        }
    }
}

public class WordSolver
{
    private List<string> _allWords;
    private WordChain _chain;
    private WordCounts _counts;
    private int _wordCount;

    private class SolveState
    {
        public List<string> RemainingWords { get; set; }
        public WordQuery? PreviousQuery { get; set; }
        
        public bool IsSolved => RemainingWords.Count == 0;
    }

    private List<SolveState> _solveStates;
    private string? _bestGuess;
    
    public WordSolver(List<string> words, int wordLength, int wordCount)
    {
        _allWords = words;
        _chain = new WordChain(_allWords, wordLength);
        _counts = new WordCounts(_allWords, wordLength);
        _wordCount = wordCount;
        Reset();
    }

    public void Reset()
    {
        _solveStates = new List<SolveState>(_wordCount);
        for (var i = 0; i < _wordCount; i++)
        {
            _solveStates.Add(new SolveState
            {
                PreviousQuery = null,
                RemainingWords = _allWords
            });
        }
        _bestGuess = null;
    }

    public string ForceGuess(string guess)
    {
        Debug.Assert(!IsSolved);
        Debug.Assert(_bestGuess == null);
        _bestGuess = guess;
        return _bestGuess;
    }

    public string CalculateBestGuess()
    {
        Debug.Assert(!IsSolved);
        if (_bestGuess != null) return _bestGuess;
        
        var firstPhase = _solveStates[0].PreviousQuery == null;
        if (firstPhase)
            _bestGuess = _allWords.MinBy(word => WordGuess.FindGuessEntropy(_allWords, word));
        else
            _bestGuess = _allWords.MinBy(word =>
                // Ignore all solved states when calculating entropy, the result isn't useful
                // because it doesn't help us decide the next word
                _solveStates.Where(state => state.RemainingWords.Count > 1)
                    .Sum(state => WordGuess.FindGuessEntropy(state.RemainingWords, word)));

        return _bestGuess;
    }

    public int GuessResultsRequired() =>
        _solveStates.Count(state => !state.IsSolved);

    public void ProcessGuessResults(List<List<GuessResult>> results)
    {
        Debug.Assert(_bestGuess != null);
        Debug.Assert(results.Count == GuessResultsRequired());

        var unsolvedStates = _solveStates.Where(state => !state.IsSolved);
        foreach (var (state, result) in unsolvedStates.Zip(results))
        {
            var stepQuery = WordGuess.Compile(result, _bestGuess);
            if (result.All(result => result == GuessResult.Exact))
            {
                // Avoid corrupting the original full word list (which we *reference* during Reset,
                // not copy) if the actual word is our initial guess
                state.RemainingWords = [_bestGuess]; 
                continue;
            }
            
            var completeQuery = state.PreviousQuery == null ? stepQuery : state.PreviousQuery.And(stepQuery);
            completeQuery.Optimize();
            state.PreviousQuery = completeQuery;
            state.RemainingWords = completeQuery.Evaluate(_chain, _counts)
                .Select(index => _allWords[index])
                .ToList();

            if (state.RemainingWords.Count == 0)
                throw new InvalidOperationException($"Invalid guess result {WordGuess.DisplayGuessResult(result)}, no words remaining after application");
        }

        _bestGuess = null;
    }

    public bool IsSolved => _solveStates.All(state => state.RemainingWords.Count <= 1);

    public IEnumerable<string> Solutions()
    {
        Debug.Assert(IsSolved);
        return _solveStates.Select(state => state.RemainingWords[0]);
    }
}