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
    simulate DB WORD... [+GUESS...]
    solve-stats DB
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
        var words = WordDb.DecodeWordList(dbFile, out var wordLength, out var bestGuess);
        Console.WriteLine("----- Words -----");
        foreach (var word in words)
            Console.WriteLine(word);
        Console.WriteLine($"Best guess: {bestGuess}");
    }
    
    static void DoQueryInteractive(string dbPath)
    {
        using var dbFile = File.OpenRead(dbPath);
        var words = WordDb.DecodeWordList(dbFile, out var wordLength, out _);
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
        var words = WordDb.DecodeWordList(dbFile, out var wordLength, out _);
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

        var words = WordDb.DecodeWordList(dbFile, out var wordLength, out var bestGuess);
        var bestGuessEntropy = WordGuess.FindGuessEntropy(words, bestGuess);
        Console.WriteLine($"Best guess is: {bestGuess}");
        Console.WriteLine($"Has largest entropy group: {bestGuessEntropy}");
        
        var userGuessEntropy = WordGuess.FindGuessEntropy(words, guess);
        Console.WriteLine($"Has largest entropy group: {userGuessEntropy}");
    }
    
    static void DoSolve(string dbPath, int wordCount)
    {
        using var dbFile = File.OpenRead(dbPath);
        var allWords = WordDb.DecodeWordList(dbFile, out var wordLength, out var initialGuess).ToList();
        var solver = new WordSolver(allWords, wordLength, wordCount);
        var firstGuess = true;

        while (!solver.IsSolved)
        {
            Console.WriteLine("Determining next best guess...");
            var bestGuess = firstGuess ? solver.ForceGuess(initialGuess) : solver.CalculateBestGuess();
            firstGuess = false;
            
            Console.WriteLine($"Next guess: {bestGuess}");
            var resultsRequired = solver.GuessResultsRequired();
            Console.WriteLine($"Enter the {resultsRequired} results, 1 per line (gya). Ignore words solved previously.");
            var results = new List<List<GuessResult>>();
            for (var i = 0; i < resultsRequired; i++)
                results.Add(WordGuess.ParseGuessResult(Console.ReadLine().Trim()));

            solver.ProcessGuessResults(results);
        }

        foreach (var solution in solver.Solutions())
            Console.WriteLine($"- {solution}");
    }
    
    static void DoSimulate(string dbPath, List<string> words)
    {
        var solutions = new List<string>();
        var forcedGuesses = new List<string>();
        foreach (var word in words)
        {
            if (word.StartsWith('+'))
                forcedGuesses.Add(word.Substring(1));
            else
                solutions.Add(word);
        }

        if (solutions.Count == 0)
        {
            Console.WriteLine("'simulate' requires at least one solution word");
            return;
        }
        
        using var dbFile = File.OpenRead(dbPath);
        var allWords = WordDb.DecodeWordList(dbFile, out var wordLength, out var initialGuess).ToList();
        var solver = new WordSolver(allWords, wordLength, solutions.Count);

        if (forcedGuesses.Count == 0)
            forcedGuesses.Add(initialGuess);

        var currentGuess = 0;
        while (!solver.IsSolved)
        {
            Console.WriteLine("Determining next best guess...");
            var bestGuess = currentGuess < forcedGuesses.Count 
                ? solver.ForceGuess(forcedGuesses[currentGuess]) 
                : solver.CalculateBestGuess();
            currentGuess++;
            
            Console.WriteLine($"Next guess: {bestGuess}");
            
            var results = solutions
                .Select(w => WordGuess.EvaluateGuess(w, bestGuess).ToList())
                .ToList();
            
            foreach (var result in results)
                Console.WriteLine($"  - {WordGuess.DisplayGuessResult(result)}");
                
            solver.ProcessGuessResults(results);

            var offset = 0;
            for (var i = 0; i < results.Count; i++)
            {
                // Prune any word that we haven't guessed completely. The solver won't accept
                // results on solved words later. This mimics the "ignore previously solved"
                // instruction we give to interactive players.
                if (results[i].Any(r => r != GuessResult.Exact)) continue;
                
                Console.WriteLine($"Solution! {bestGuess}");
                words.RemoveAt(i + offset);
                offset--;
            }
        }

        foreach (var solution in solver.Solutions())
        {
            Console.WriteLine($"- {solution}");
        }
    }
    
    static void DoSolveStats(string dbPath)
    {
        using var dbFile = File.OpenRead(dbPath);
        var allWords = WordDb.DecodeWordList(dbFile, out var wordLength, out var initialGuess);
       
        var solver = new WordSolver(allWords, wordLength, 1);
        Console.WriteLine($"Dictionary has {allWords.Count} words");
        var worstGames = allWords.Select(solution =>
            {
                Console.WriteLine($"Solving {solution}...");
                var guesses = 0;
                solver.Reset();
                while (!solver.IsSolved)
                {
                    var bestGuess = guesses == 0 ? solver.ForceGuess(initialGuess) : solver.CalculateBestGuess();
                    var results = new List<List<GuessResult>> { WordGuess.EvaluateGuess(solution, bestGuess).ToList() };
                    solver.ProcessGuessResults(results);
                    guesses++;
                }

                return (solution, guesses + 1);
            })
            .OrderByDescending(wordGuesses => wordGuesses.Item2)
            .ToList();

        Console.WriteLine("Worst 10 games:");
        foreach (var (solution, guessCount) in worstGames.Take(10))
            Console.WriteLine($"- {solution}, {guessCount} guesses");

        var (medianSolution, medianGuessCount) = worstGames.Skip(allWords.Count / 2).First();
        Console.WriteLine($"Median game: {medianSolution}, {medianGuessCount} guesses");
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
            case "simulate":
                if (args.Length >= 3)
                    DoSimulate(args[1], args.Skip(2).ToList());
                else
                    Die("Usage: woql simulate DB WORD... [+GUESS...]");
                break;
            case "solve-stats":
                if (args.Length == 2)
                    DoSolveStats(args[1]);
                else
                    Die("Usage: woql solve-stats DB");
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
