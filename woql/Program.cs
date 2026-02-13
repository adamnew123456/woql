using System.Diagnostics;
using woql.guess;
using woql.query;

namespace woql;

public sealed class Program
{
    private const string Usage = @"Usage: woql SUBCOMMAND...
Subcommands:
    query DB [QUERY]
    solve DB [WORD-COUNT]
    entropy DB GUESS
    write-words DB WORD-FILE WORD-LENGTH
    read-words DB";

    /// Writes the provided message to stdout and ends the program.
    static void Die(string message)
    {
        Console.WriteLine(message);
        Environment.Exit(1);
    }

    static void DoWriteWords(string dbPath, string wordsPath, string wordLengthRaw)
    {
        if (!int.TryParse(wordLengthRaw, out var wordLength))
            Die($"WORD-LENGTH '{wordLengthRaw}' is not a valid integer");

        using var dbFile = File.Create(dbPath);
        var words = File.ReadLines(wordsPath).ToList();
        WordDb.EncodeWordList(words, wordLength, dbFile);
    }
    
    static void DoReadWords(string dbPath)
    {
        using var dbFile = File.OpenRead(dbPath);
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        Console.WriteLine("----- Words -----");
        foreach (var word in words)
            Console.WriteLine(word);
    }
    
    static void DoQueryInteractive(string dbPath)
    {
        using var dbFile = File.OpenRead(dbPath);
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        var chain = new WordChain(words, wordLength);
        var counts = new WordCounts(words, wordLength);
        
        ReadLine.HistoryEnabled = true;
        Console.WriteLine("woql Interactive Console");
        Console.WriteLine("Enter query to view results. Empty line exits.");
        while (true)
        {
            var line = ReadLine.Read("> ").Trim();

            WordQuery dbQuery;
            try
            {
                dbQuery = WordQueryParser.Parse(line, wordLength);
            }
            catch (InvalidDataException ex)
            {
                Console.WriteLine($"Invalid query. {ex}");
                continue;
            }
            
            var total = 0;
            foreach (var word in dbQuery.Evaluate(chain, counts))
            {
                Console.WriteLine(words[word]);
                total++;
            }
            Console.WriteLine($"Count: {total}");
        }
    }
    
    static void DoQuery(string dbPath, string query)
    {
        using var dbFile = File.OpenRead(dbPath);

        var timer = Stopwatch.StartNew();
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        Console.WriteLine($"Decoded words: {timer.LapMilliseconds()} ms");
        var chain = new WordChain(words, wordLength);
        Console.WriteLine($"Decoded chain: {timer.LapMilliseconds()} ms");
        var counts = new WordCounts(words, wordLength);
        Console.WriteLine($"Decoded counts: {timer.LapMilliseconds()} ms");
        var dbQuery = WordQueryParser.Parse(query, wordLength);
        Console.WriteLine($"Parsed query: {timer.LapMilliseconds()} ms");
        Console.WriteLine($"Result: {dbQuery}");
        
        timer.Restart();
        var resultsRaw = dbQuery.Evaluate(chain, counts).ToList();
        Console.WriteLine($"Evaluated baseline query ({resultsRaw.Count}): {timer.LapMilliseconds()} ms");
        
        dbQuery.Optimize();
        Console.WriteLine($"Optimized query: {timer.LapMilliseconds()} ms");
        Console.WriteLine($"Result: {dbQuery}");
        
        timer.Restart();
        var results = dbQuery.Evaluate(chain, counts).ToList();
        Console.WriteLine($"Evaluated query: {timer.ElapsedMilliseconds} ms");
        
        foreach (var word in results)
            Console.WriteLine(words[word]);
    }
    
    static void DoShowEntropy(string dbPath, string guess)
    {
        using var dbFile = File.OpenRead(dbPath);
        
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        var (bestGuess, bestGuessEntropy) = WordGuess.FindLowestEntropyGuess(words, words);
        Console.WriteLine($"Best guess is: {bestGuess}");
        Console.WriteLine($"Has largest entropy group: {bestGuessEntropy}");
        
        var userGuessEntropy = WordGuess.FindGuessEntropy(words, guess);
        Console.WriteLine($"Has largest entropy group: {userGuessEntropy}");
    }
    
    static void DoSolve(string dbPath, int wordCount)
    {
        using var dbFile = File.OpenRead(dbPath);
        var allWords = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        var chain = new WordChain(allWords, wordLength);
        var counts = new WordCounts(allWords, wordLength);

        var wordsRemaining = new List<List<string>>();
        var previousQueries = new List<WordQuery>();
        for (var i = 0; i < wordCount; i++)
        {
            wordsRemaining.Add(allWords);
            previousQueries.Add(null);
        }

        var firstPhase = true;
        while (wordsRemaining.Any(w => w.Count > 1))
        {
            Console.WriteLine("Determining next best guess...");
            
            var wordWithLowestCombinedEntropy = "";
            var lowestCombinedEntropy = int.MaxValue;
            foreach (var word in allWords)
            {
                var combinedEntropy = int.MaxValue;
                if (firstPhase)
                {
                    // Only calculate once if we're in the first phase, no need to duplicate the
                    // same calculation for all words
                    combinedEntropy = WordGuess.FindGuessEntropy(allWords, word);
                }
                else
                {
                    foreach (var remaining in wordsRemaining)
                    {
                        if (remaining.Count <= 1) continue;
                        combinedEntropy += WordGuess.FindGuessEntropy(remaining, word);
                    }
                }

                if (combinedEntropy < lowestCombinedEntropy)
                {
                    lowestCombinedEntropy = combinedEntropy;
                    wordWithLowestCombinedEntropy = word;
                }
            }

            firstPhase = false;
            
            Console.WriteLine($"Next guess: {wordWithLowestCombinedEntropy}");
            Console.WriteLine("Enter the results of each guess, 1 result per line (gya). Ignore words solved in previous rounds.");

            for (var i = 0; i < wordCount; i++)
            {
                if (wordsRemaining[i].Count == 0) continue;
                
                var result = WordGuess.ParseGuessResult(Console.ReadLine().Trim());
                if (result.All(r => r == GuessResult.Exact))
                {
                    wordsRemaining[i].Clear();
                    continue;
                }
                
                var stepQuery = WordGuess.Compile(result, wordWithLowestCombinedEntropy);
                var completeQuery = previousQueries[i] == null ? stepQuery : previousQueries[i].And(stepQuery);
                completeQuery.Optimize();
                previousQueries[i] = completeQuery;
                wordsRemaining[i] = completeQuery.Evaluate(chain, counts).Select(w => allWords[w]).ToList();
            }
        }
        
        Console.WriteLine("Solutions:");
        foreach (var remaining in wordsRemaining)
        {
            Console.WriteLine($"- {remaining[0]}");
        }
    }
    
    static void Main(string[] args)
    {
        if (args.Length == 0)
            Die(Usage);

        switch (args[0])
        {
            case "query":
                if (args.Length == 2)
                    DoQueryInteractive(args[1]);
                else if (args.Length == 3)
                    DoQuery(args[1], args[2]);
                else
                    Die("Usage: woql query DB [QUERY]");
                break;
            case "solve":
                if (args.Length == 2)
                    DoSolve(args[1], 1);
                else if (args.Length == 3)
                {
                    if (int.TryParse(args[2], out var wordCount))
                        DoSolve(args[1], wordCount);
                    else
                        Die("Usage: woql solve DB [WORD-COUNT]");
                }
                else
                    Die("Usage: woql solve DB [WORD-COUNT]");
                break;
            case "entropy":
                if (args.Length != 3)
                    Die("Usage: woql entropy DB GUESS");
                DoShowEntropy(args[1], args[2]);
                break;
            case "write-words":
                if (args.Length != 4)
                    Die("Usage: woql write-words DB WORD-FILE WORD-LENGTH");
                DoWriteWords(args[1], args[2], args[3]);
                break;
            case "read-words":
                if (args.Length != 2)
                    Die("Usage: woql read-words DB");
                DoReadWords(args[1]);
                break;
            default:
                Die(Usage);
                break;
        }
    }
}