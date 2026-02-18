using woql.guess;

namespace woqltest;

[TestFixture]
public class WordGuessTests
{
    [Test]
    public void ParseGuessResult()
    {
        List<GuessResult> expected = [GuessResult.Exact, GuessResult.Present, GuessResult.NotPresent, GuessResult.Exact, GuessResult.Present];
        Assert.That(WordGuess.ParseGuessResult("gyagy"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessMatch()
    {
        var expected = WordGuess.ParseGuessResult("ggggg");
        Assert.That(WordGuess.EvaluateGuess("words", "words"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessAllPresentSingle()
    {
        var expected = WordGuess.ParseGuessResult("yyyyy");
        Assert.That(WordGuess.EvaluateGuess("abcde", "edbca"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessNone()
    {
        var expected = WordGuess.ParseGuessResult("aaaaa");
        Assert.That(WordGuess.EvaluateGuess("abcde", "fghij"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessAllPresentMultiple()
    {
        var expected = WordGuess.ParseGuessResult("yyyyy");
        Assert.That(WordGuess.EvaluateGuess("aabbc", "bbaca"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessPresentFewer()
    {
        var expected = WordGuess.ParseGuessResult("yaaaa");
        Assert.That(WordGuess.EvaluateGuess("goopy", "olive"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateGuessPresentMore()
    {
        var expected = WordGuess.ParseGuessResult("ayaaa");
        Assert.That(WordGuess.EvaluateGuess("olive", "goopy"), Is.EqualTo(expected));
    }
    
    [Test]
    public void EvaluateExactOverPresent()
    {
        var expected = WordGuess.ParseGuessResult("aygaa");
        Assert.That(WordGuess.EvaluateGuess("brain", "aback"), Is.EqualTo(expected));
    }
    
    [Test]
    public void PackGuessResult()
    {
        var result = WordGuess.ParseGuessResult("gyagy");
        Assert.That(WordGuess.PackGuessResult(result), Is.EqualTo(0x1b6));
    }
    
    [Test]
    public void UnpackGuessResult()
    {
        var result = WordGuess.ParseGuessResult("gyagy");
        Assert.That(WordGuess.UnpackGuessResult(0x1b6), Is.EqualTo(result));
    }
}
