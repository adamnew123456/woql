using woql.query;

namespace woqltest;
using woql;

[TestFixture]
public class WordQueryTests
{
    private static List<string> ResolveQuery(WordQuery query, List<string> words, int wordLength)
    {
        var chain = new WordChain(words, wordLength);
        var counts = new WordCounts(words, wordLength);
        return query.Evaluate(chain, counts).Select(i => words[i]).ToList();
    }
    
    [Test]
    public void Query_OneWordMatch()
    {
        var allWords = new List<string> { "hello", "world" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterAtPos(0, 'h');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Query_TwoWordMatch()
    {
        var allWords = new List<string> { "hello", "world" };
        var query = WordQuery.LetterAtPos(3, 'l');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void Query_NoMatch()
    {
        var allWords = new List<string> { "hello", "world" };
        var query = WordQuery.LetterAtPos(0, 'a');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void Invert_OneWordMatch_First()
    {
        var allWords = new List<string> { "hello", "htead", "world" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterAtPos(4, 'd').Invert();
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Invert_OneWordMatch_Middle()
    {
        var allWords = new List<string> { "hello", "htead", "world" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.LetterAtPos(3, 'l').Invert();
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Invert_OneWordMatch_Last()
    {
        var allWords = new List<string> { "hello", "htead", "world" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterAtPos(0, 'h').Invert();
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Invert_TwoWordMatch()
    {
        var allWords = new List<string> { "hello", "world" };
        var query = WordQuery.LetterAtPos(3, 'l').Invert();
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void Invert_NoMatch()
    {
        var allWords = new List<string> { "hello", "world" };
        var query = WordQuery.LetterAtPos(0, 'a').Invert();
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void And_OneWordMatch_First()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterAtPos(0, 'j')
            .And(WordQuery.LetterAtPos(4, 'o'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void And_OneWordMatch_Middle()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.LetterAtPos(3, 'p')
            .And(WordQuery.LetterAtPos(4, 's'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void And_OneWordMatch_Last()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterAtPos(3, 'p')
            .And(WordQuery.LetterAtPos(4, 'y'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void And_TwoWordMatch()
    {
        var allWords = new List<string> { "jumbo", "jumps" };
        var query = WordQuery.LetterAtPos(0, 'j')
            .And(WordQuery.LetterAtPos(1, 'u'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void And_NoMatch_Left()
    {
        var allWords = new List<string> { "jumbo", "jumps" };
        var query = WordQuery.LetterAtPos(0, 'j')
            .And(WordQuery.LetterAtPos(1, 'a'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void And_NoMatch_Right()
    {
        var allWords = new List<string> { "jumbo", "jumps" };
        var query = WordQuery.LetterAtPos(1, 'a')
            .And(WordQuery.LetterAtPos(0, 'j'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void And_NoMatch_Both()
    {
        var allWords = new List<string> { "jumbo", "jumps" };
        var query = WordQuery.LetterAtPos(1, 'y')
            .And(WordQuery.LetterAtPos(0, 'x'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void Or_AllWordMatch_AllLeft()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var query = WordQuery.LetterAtPos(2, 'm')
            .Or(WordQuery.LetterAtPos(0, 'x'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void Or_AllWordMatch_AllRight()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var query = WordQuery.LetterAtPos(0, 'x')
            .Or(WordQuery.LetterAtPos(2, 'm'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void Or_AllWordMatch_AllOverlap()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var query = WordQuery.LetterAtPos(0, 'j')
            .Or(WordQuery.LetterAtPos(2, 'm'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void Or_OneWordMatch_Left_First()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterAtPos(4, 'o')
            .Or(WordQuery.LetterAtPos(0, 'x'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Or_OneWordMatch_LeftMiddle()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.LetterAtPos(4, 's')
            .Or(WordQuery.LetterAtPos(0, 'x'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Or_OneWordMatch_LeftLast()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterAtPos(4, 'y')
            .Or(WordQuery.LetterAtPos(0, 'x'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Or_OneWordMatch_Right_First()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterAtPos(0, 'x')
            .Or(WordQuery.LetterAtPos(4, 'o'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Or_OneWordMatch_RightMiddle()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.LetterAtPos(0, 'x')
            .Or(WordQuery.LetterAtPos(4, 's'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Or_OneWordMatch_RightLast()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterAtPos(0, 'x')
            .Or(WordQuery.LetterAtPos(4, 'y'));
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Pattern_OneChar()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[0], allWords[1] };
        var query = WordQuery.Pattern(new[] { 'j', '\0', '\0', '\0', '\0' });
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Pattern_TwoChar()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[0], allWords[1] };
        var query = WordQuery.Pattern(new[] { 'j', '\0', 'm', '\0', '\0' });
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Pattern_ThreeChar()
    {
        var allWords = new List<string> { "jumbo", "jumps", "campy" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.Pattern(new[] { 'j', '\0', '\0', 'p', '\0' });
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void LetterCount_One()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var expected = new List<string> { allWords[0] };
        var query = WordQuery.LetterCount(5, 1, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void LetterCount_Two()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var expected = new List<string> { allWords[1] };
        var query = WordQuery.LetterCount(5, 2, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void LetterCount_Three()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterCount(5, 3, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void LetterCount_Four()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var query = WordQuery.LetterCount(5, 4, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(new List<string>()));
    }
    
    [Test]
    public void LetterCountMin_One()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var query = WordQuery.LetterCountMin(5, 1, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(allWords));
    }
    
    [Test]
    public void LetterCountMin_Two()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var expected = new List<string> { allWords[1], allWords[2] };
        var query = WordQuery.LetterCountMin(5, 2, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void LetterCountMin_Three()
    {
        var allWords = new List<string> { "jumbo", "mumps", "mommy" };
        var expected = new List<string> { allWords[2] };
        var query = WordQuery.LetterCountMin(5, 3, 'm');
        var actual = ResolveQuery(query, allWords, allWords[0].Length);
        Assert.That(actual, Is.EqualTo(expected));
    }
}