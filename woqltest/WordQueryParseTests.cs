using woql.query;

namespace woqltest;

[TestFixture]
public class WordQueryParseTests
{
    private void AssertParses(WordQuery expected, string query)
    {
        var actual = WordQueryParser.Parse(query, 5);
        Assert.That(actual, Is.EqualTo(expected));
    }
    
    [Test]
    public void Fail_Empty()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("", 5));
    }
    
    [Test]
    public void Fail_WhitespaceOnly()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse(" \t\r\n", 5));
    }
    
    [Test]
    public void Success_ExactCount()
    {
        AssertParses(WordQuery.LetterCount(5, 1, 'a'), "a=1");
        AssertParses(WordQuery.LetterCount(5, 1, 'a'), "  a  =  1  ");
    }
    
    [Test]
    public void Success_MinCount()
    {
        AssertParses(WordQuery.LetterCountMin(5, 1, 'a'), "a+1");
        AssertParses(WordQuery.LetterCountMin(5, 1, 'a'), "  a  +  1  ");
    }
    
    [Test]
    public void Success_Position()
    {
        AssertParses(WordQuery.LetterAtPos( 1, 'a'), "a@1");
        AssertParses(WordQuery.LetterAtPos( 1, 'a'), "  a  @  1  ");
    }
    
    [Test]
    public void Fail_MissingOperator()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a1", 5));
    }
    
    [Test]
    public void Fail_MissingOperatorLetter()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("1", 5));
    }
    
    [Test]
    public void Fail_DuplicateOperator()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a==1", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a+@1", 5));
    }
    
    [Test]
    public void Fail_MissingCount()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a+", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a@", 5));
    }
    
    [Test]
    public void Fail_MissingOperatorCount()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("1", 5));
    }
    
    [Test]
    public void Fail_DuplicateCount()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=12", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a@34", 5));
    }
    
    [Test]
    public void Fail_MissingLetter()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("=5", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("+5", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("@5", 5));
    }
    
    [Test]
    public void Fail_DuplicateLetter()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("aa=5", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("aa+5", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("aa@5", 5));
    }
    
    [Test]
    public void Success_Pattern()
    {
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern), "~a____");
        AssertParses(WordQuery.Pattern(pattern), "  ~  a  _  _  _  _  ");
        
        Array.Fill(pattern, '\0');
        pattern[1] = 'b';
        AssertParses(WordQuery.Pattern(pattern), "~_b___");
        AssertParses(WordQuery.Pattern(pattern), "  ~  _  b  _  _  _  ");
        
        Array.Fill(pattern, '\0');
        pattern[2] = 'c';
        pattern[3] = 'd';
        AssertParses(WordQuery.Pattern(pattern), "~__cd_");
        AssertParses(WordQuery.Pattern(pattern), "  ~  _  _  c  d  _  ");
        
        Array.Fill(pattern, '\0');
        pattern[3] = 'e';
        pattern[4] = 'f';
        AssertParses(WordQuery.Pattern(pattern), "~___ef");
        AssertParses(WordQuery.Pattern(pattern), "  ~  _  _  _  e  f  ");
    }
    
    [Test]
    public void Fail_ShortPattern()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~a", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~ab", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~abc", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~abcd", 5));
    }
    
    [Test]
    public void Fail_LongPattern()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~abcdef", 5));
    }
    
    [Test]
    public void Fail_PatternRepeatedTilde()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~~", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~abc~", 5));
    }
    
    [Test]
    public void Fail_PatternInvalidCharacter()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~0", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~abcd0", 5));
    }
    
    [Test]
    public void Success_Not()
    {
        AssertParses(WordQuery.LetterAtPos(1, 'a').Invert(), "  !  a@1  ");
        AssertParses(WordQuery.LetterAtPos(1, 'a').Invert(), "!a@1");
        
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern).Invert(), "!~a____");
    }
    
    [Test]
    public void Fail_MultiNot()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("!!a=1", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("!!!a=1", 5));
    }
    
    [Test]
    public void Fail_IncompleteNot()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("!", 5));
    }
    
    [Test]
    public void Fail_TwoTerms()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 a=2", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~aaaaa b=2", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("c=2 ~ddddd", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1a=2", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~aaaaab=2", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("c=2~ddddd", 5));
    }
    
    [Test]
    public void Success_And()
    {
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern).And(WordQuery.LetterAtPos(0, 'a')), 
            "  ~a____  &  a@0  ");
        AssertParses(WordQuery.Pattern(pattern).And(WordQuery.LetterAtPos(0, 'a')), 
            "~a____&a@0");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a').And(WordQuery.Pattern(pattern)), 
            "  a@0  &  ~a____  ");
        AssertParses(WordQuery.LetterAtPos(0, 'a').And(WordQuery.Pattern(pattern)), 
            "a@0&~a____");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a')
                .And(WordQuery.LetterAtPos(1, 'b').Invert())
                .And(WordQuery.LetterAtPos(2, 'c')),
                "a@0 & !b@1 & c@2");
    }
    
    [Test]
    public void Fail_AndIncomplete()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 &", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("& a=1", 5));
    }
    
    [Test]
    public void Fail_PartialTermBeforeAnd()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a= &", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~a___ &", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 & ! & a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 & !a & a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 & a & a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 & a= & a=3", 5));
    }
    
    [Test]
    public void Fail_GarbageBeforeAnd()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=11 &", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~a_____ &", 5));
    }
    
    [Test]
    public void Success_Or()
    {
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern).Or(WordQuery.LetterAtPos(0, 'a')), 
            "  ~a____  |  a@0  ");
        AssertParses(WordQuery.Pattern(pattern).Or(WordQuery.LetterAtPos(0, 'a')), 
            "~a____|a@0");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a').Or(WordQuery.Pattern(pattern)), 
            "  a@0  |  ~a____  ");
        AssertParses(WordQuery.LetterAtPos(0, 'a').Or(WordQuery.Pattern(pattern)), 
            "a@0|~a____");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a')
                .Or(WordQuery.LetterAtPos(1, 'b').Invert())
                .Or(WordQuery.LetterAtPos(2, 'c')),
            "a@0 | !b@1 | c@2");
    }
    
    [Test]
    public void Success_OrAndPrecedence()
    {
        var lhs = WordQuery.LetterAtPos(0, 'a').And(WordQuery.LetterAtPos(1, 'b'));
        var rhs = WordQuery.LetterAtPos(2, 'c').And(WordQuery.LetterAtPos(3, 'd'));
        AssertParses(lhs.Or(rhs), "a@0 & b@1 | c@2 & d@3");
    }
    
    [Test]
    public void Fail_OrIncomplete()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 |", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("| a=1", 5));
    }
    
    [Test]
    public void Fail_PartialTermBeforeOr()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a= |", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~a___ |", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 | ! | a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 | !a | a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 | a | a=3", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 | a= | a=3", 5));
    }
    
    [Test]
    public void Fail_GarbageBeforeOr()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=11 |", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("~a_____ |", 5));
    }
    
    [Test]
    public void Success_Group()
    {
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern), "  (  ~a____  )  ");
        AssertParses(WordQuery.Pattern(pattern), "(~a____)");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a'), "(a@0)");
        AssertParses(WordQuery.LetterAtPos(0, 'a'), "((a@0))");
        AssertParses(WordQuery.LetterAtPos(0, 'a'), "(((a@0)))");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a')
                .Or(WordQuery.LetterAtPos(1, 'a'))
                .And(WordQuery.LetterAtPos(2, 'a')),
            "(a@0 | a@1) & a@2");
    }
    
    [Test]
    public void Success_GroupNegate()
    {
        var pattern = new char[5];
        Array.Fill(pattern, '\0');
        pattern[0] = 'a';
        AssertParses(WordQuery.Pattern(pattern).Invert(), "!(~a____)");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a').Invert(), "!(a@0)");
        AssertParses(WordQuery.LetterAtPos(0, 'a').Invert().Invert(), "!(!(a@0))");
        
        AssertParses(WordQuery.LetterAtPos(0, 'a')
                .Or(WordQuery.LetterAtPos(1, 'a'))
                .Invert()
                .And(WordQuery.LetterAtPos(2, 'a')),
            "!(a@0 | a@1) & a@2");
    }
    
    [Test]
    public void Fail_GroupEmpty()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("()", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("  (  \r\n\t  )  ", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(()))", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("((()))", 5));
    }
    
    [Test]
    public void Fail_GroupIncomplete()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a@)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a=)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a+)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(~a)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(~a___)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(!)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(!a)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(!a@)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a@1 &)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a@1 |)", 5));
    }
    
    [Test]
    public void Fail_GroupInvalidStart()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(& a=1)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(| a=1)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 (& a=1)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a=1 (| a=1)", 5));
    }
    
    [Test]
    public void Fail_GroupMismatched()
    {
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a@1", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("a@1)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("((a@1)", 5));
        Assert.Throws(typeof(InvalidDataException), () => WordQueryParser.Parse("(a@1))", 5));
    }
}