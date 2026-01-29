using System.Diagnostics;

namespace woql;

public sealed class Program
{
    private const string Usage = "Usage: woql (query DB QUERY | write-words DB WORD-FILE WORD-LENGTH | read-words DB)";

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
        var timer = new Stopwatch();
        
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        Console.WriteLine($"Read word list in {timer.ElapsedMilliseconds} ms");
        timer.Restart();
        
        var chain = new WordChain(words, wordLength);
        Console.WriteLine($"Built word chain in {timer.ElapsedMilliseconds} ms");
        timer.Restart();
        
        var counts = new WordCounts(words, wordLength);
        Console.WriteLine($"Built word counts in {timer.ElapsedMilliseconds} ms");
        timer.Restart();
        
        ReadLine.HistoryEnabled = true;
        Console.WriteLine("woql Interactive Console");
        Console.WriteLine("Enter query to view results. Empty line exits.");
        while (true)
        {
            var line = ReadLine.Read("> ").Trim();

            timer.Restart();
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
            Console.WriteLine($"Parsed in {timer.ElapsedMilliseconds} ms");
            
            timer.Restart();
            var total = 0;
            foreach (var word in dbQuery.Evaluate(chain, counts))
            {
                Console.WriteLine(words[word]);
                total++;
            }
            Console.WriteLine($"Count: {total}");
            Console.WriteLine($"Evaluated in {timer.ElapsedMilliseconds} ms");
        }
    }
    
    static void DoQuery(string dbPath, string query)
    {
        using var dbFile = File.OpenRead(dbPath);
        var words = WordDb.DecodeWordList(dbFile, out var wordLength).ToList();
        var chain = new WordChain(words, wordLength);
        var counts = new WordCounts(words, wordLength);
        var dbQuery = WordQueryParser.Parse(query, wordLength);
        foreach (var word in dbQuery.Evaluate(chain, counts))
            Console.WriteLine(words[word]);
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