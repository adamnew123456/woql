using woql;

namespace woqltest;
using woql.query;

[TestFixture]
public class OptimizerTests
{
    private List<string> _words;
    private WordChain _chain;
    private WordCounts _counts;

    private void Initialize(params string[] words)
    {
        _words = new List<string>(words);
        _chain = new WordChain(_words, 5);
        _counts = new WordCounts(_words, 5);
    }

    private void ExecuteQuery(string queryStr, params int[] expectedIdxs)
    {
        var query = WordQueryParser.Parse(queryStr, 5);
        var expected = expectedIdxs.Select(i => _words[i]).ToList();
        var preOptimize = query.ToString();
        var actual = query.Evaluate(_chain, _counts).Select(i => _words[i]).ToList();
        Assert.That(actual, Is.EqualTo(expected),
            "{0}: Pre-optimization query did not have expected results", queryStr);
        query.Optimize();
        var postOptimize = query.ToString();
        actual = query.Evaluate(_chain, _counts).Select(i => _words[i]).ToList();
        Assert.That(actual, Is.EqualTo(expected),
            "{0}: Post-optimization query did not have expected results", queryStr);
        Console.WriteLine($"{queryStr}: {preOptimize} => {postOptimize}");
    }
    
    [Test]
    public void AtomicQueries()
    {
        Initialize("cloud", "horse", "bacon");
        ExecuteQuery("h@0", 1);
        ExecuteQuery("o=1", 0, 1, 2);
        ExecuteQuery("u+1", 0);
    }
    
    [Test]
    public void AndQueries_NonOptimizing()
    {
        // None of these queries contain repeated sub-clauses
        Initialize("cloud", "horse", "bacon");
        // Don't use + here since that's internally expanded into OR
        ExecuteQuery("o=1 & e=1", 1);
        ExecuteQuery("h@0 & o@2 & d@4");
        ExecuteQuery("~h_r_e", 1);
    }
    
    [Test]
    public void AndQueries_Optimizing()
    {
        Initialize("cloud", "horse", "bacon", "moose", "boots");
        // Don't use + here since that's internally expanded into OR
        ExecuteQuery("o@1 & o@1", 1, 3, 4);
        ExecuteQuery("o=2 & o=2 & o=2", 3, 4);
        // Patterns are shorthand for lists of positions combined via AND
        // (AND o@1 o@2) AND o@1
        ExecuteQuery("~_oo__ & ~_o___", 3, 4);
    }
    
    [Test]
    public void OrQueries_NonOptimizing()
    {
        Initialize("cloud", "horse", "bacon", "moose", "boots");
        ExecuteQuery("o@1 | o@2", 0, 1, 3, 4);
        ExecuteQuery("o=1 | o=2 | o=3", 0, 1, 2, 3, 4);
        // + is shorthand for lists of counts combined via OR
        // (OR (OR (OR (OR o=1 o=2) o=3) o=4) o=5)
        ExecuteQuery("o+1", 0, 1, 2, 3, 4);
    }
    
    [Test]
    public void OrQueries_Optimizing()
    {
        Initialize("cloud", "horse", "bacon", "moose", "boots");
        ExecuteQuery("o@1 | o@1", 1, 3, 4);
        ExecuteQuery("o=2 | o=2 | o=2", 3, 4);
        // (OR (OR (OR (OR (OR o=1 o=2) o=3) o=4) o=5)
        //     (OR (OR (OR         o=2  o=3) o=4) o=5))
        ExecuteQuery("o+1 | o+2", 0, 1, 2, 3, 4);
    }
    
    // NOT itself isn't optimizable since there is only one child query, but we have to make sure
    // the optimizer traverses it and does replacement on it correctly.
    
    [Test]
    public void NotQueries_NonOptimizing()
    {
        Initialize("cloud", "horse", "bacon");
        ExecuteQuery("!o=1");
        ExecuteQuery("!c=1 & !b=1", 1);
        ExecuteQuery("!~h_r_e", 0, 2);
    }
    
    [Test]
    public void NotQueries_Optimizing()
    {
        Initialize("cloud", "horse", "bacon", "moose", "boots");
        ExecuteQuery("!(o+1 | o+2)");
        ExecuteQuery("!(~h_r_e & ~hor__)", 0, 2, 3, 4);
    }
}