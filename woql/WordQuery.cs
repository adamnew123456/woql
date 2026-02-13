namespace woql.query;

using System.Diagnostics;

/// Used to identify a specific child node in the context of its parent.
enum ChildIdentifier
{
    LeftChild,
    RightChild
}

/// A node as well as its location within its parent.
internal record class QueryNode
{
    public WordQuery Query { get; init; }
    public int Depth { get; init; }
    public QueryNode? Parent { get; init; }
    public ChildIdentifier WhichChild { get; init; }

    /// Updates the parent query to replace this query with the provided query. Also returns a
    /// new node containing the new query.
    public QueryNode ReplaceWith(WordQuery newQuery)
    {
        if (Parent?.Query is AndImpl andParent)
        {
            switch (WhichChild)
            {
                case ChildIdentifier.LeftChild: andParent.Left = newQuery; break;
                case ChildIdentifier.RightChild: andParent.Right = newQuery; break;
            }
        }
        else if (Parent?.Query is OrImpl orParent)
        {
            switch (WhichChild)
            {
                case ChildIdentifier.LeftChild: orParent.Left = newQuery; break;
                case ChildIdentifier.RightChild: orParent.Right = newQuery; break;
            }
        }
        else if (Parent?.Query is InverseImpl notParent)
        {
            notParent.Source = newQuery;
        }
        else if (Parent?.Query is CacheImpl _)
            throw new InvalidOperationException("Cannot replace child of cache nodes, they are immutable");

        return this with { Query = newQuery };
    }
    
    public static QueryNode Root(WordQuery query) =>
        new QueryNode { Query = query, Depth = 0, Parent = null };

    public QueryNode LeftChild(WordQuery query) =>
        new QueryNode { Query = query, Depth = this.Depth + 1, Parent = this, WhichChild = ChildIdentifier.LeftChild };
    
    public QueryNode RightChild(WordQuery query) =>
        new QueryNode { Query = query, Depth = this.Depth + 1, Parent = this, WhichChild = ChildIdentifier.RightChild };
}

/// Interface for executing advanced queries on the word chain. Includes support for querying patterns combined via AND
/// and OR, as well as patterns containing specific number of letters in any position.
public abstract class WordQuery : IEquatable<WordQuery>
{
    public abstract IEnumerable<int> Evaluate(WordChain chain, WordCounts counts);
    public abstract bool Equals(WordQuery? other);

    public override bool Equals(object? obj) =>
        obj is WordQuery other && Equals(other);
    
    /// Flattens the provided query into a list, where the children of each element all occur
    /// before the element itself.
    private IEnumerable<QueryNode> BottomUpTraversal()
    {
        var toVisit = new Stack<QueryNode>();
        var toPush = new Dictionary<int, List<QueryNode>>();
        var maxDepth = 0;
        toVisit.Push(QueryNode.Root(this));

        while (toVisit.TryPop(out var current))
        {
            maxDepth = Math.Max(maxDepth, current.Depth);
            
            if (current.Query is OrImpl orQuery)
            {
                toVisit.Push(current.LeftChild(orQuery.Left));
                toVisit.Push(current.RightChild(orQuery.Right));
            }
            else if (current.Query is AndImpl andQuery)
            {
                toVisit.Push(current.LeftChild(andQuery.Left));
                toVisit.Push(current.RightChild(andQuery.Right));
            }
            else if (current.Query is InverseImpl inverseQuery)
            {
                toVisit.Push(current.LeftChild(inverseQuery.Source));
            }
            
            if (!toPush.ContainsKey(current.Depth))
                toPush[current.Depth] = new List<QueryNode>();
            toPush[current.Depth].Add(current);
        }

        while (maxDepth >= 0)
        {
            if (toPush.TryGetValue(maxDepth, out var layer))
            {
                foreach (var layerQuery in layer)
                    yield return layerQuery;
            }
            maxDepth--;
        }
    }
    
    /// Replaces common subqueries in a query with cache nodes.
    public void Optimize()
    {
        // foundNodes is a tri-state mapping:
        //
        // - The first time a node is found, it has no entry. The node is (so far) unique and we
        //   don't gain by building a cache node here. Add a mapping for the node and its current
        //   context to replace it later.
        //
        // - The second time a node is found, build a cache entry for it. Replace both the node
        //   in its first location by looking up the QueryNode and performing the substitution.
        //   Update the mapping so that the query node is null.
        //
        // - If we find the node even more times, we replace the current node but not the one
        //   stored in this mapping. We set it to null the first time we found a repetition
        //   so the context of that first occurrence is no longer available.
        var foundNodes = new Dictionary<WordQuery, QueryNode?>();
        var repeatQueries = new Dictionary<WordQuery, int>();
        var cacheQueries = new List<WordQuery>();
        
        foreach (var node in BottomUpTraversal())
        {
            if (!foundNodes.TryAdd(node.Query, node))
            {
                var oldMapping = foundNodes[node.Query];
                WordQuery cacheQuery;
                if (oldMapping != null)
                {
                    repeatQueries[oldMapping.Query] = cacheQueries.Count;
                    cacheQuery = new CacheImpl { Source = oldMapping.Query };
                    cacheQueries.Add(cacheQuery);
                    oldMapping.ReplaceWith(cacheQuery);
                    foundNodes[node.Query] = null;
                }
                else
                    cacheQuery = cacheQueries[repeatQueries[node.Query]];
                
                node.ReplaceWith(cacheQuery);
            }
            else
                foundNodes[node.Query] = node;
        }
    }

    /// Returns a query whose result contains all words with the given letter at the given position.
    public static WordQuery LetterAtPos(int position, char letter) => 
        new LetterAtPosImpl {  Letter = letter, Position = position };

    /// Returns a query whose result contains all the given letters at the given positions. Each
    /// position can be either a letter, or the NUL character indicating the pattern does not
    /// care about the position.
    public static WordQuery Pattern(char[] pattern)
    {
        WordQuery? query = null;
        for (var i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] >= 'a' && pattern[i] <= 'z')
            {
                var fragment = LetterAtPos(i, pattern[i]);
                query = query == null ? fragment : query.And(fragment);
            }
            else
            {
                Debug.Assert(pattern[i] == '\0');
            }
        }
    
        Debug.Assert(query != null);
        return query;
    }

    /// Returns a query whose result contains all words that contain *exactly* a certain number of occurrences of a character.
    public static WordQuery LetterCount(int wordLength, int count, char letter)
    {
        Debug.Assert(count >= 0 && count <= wordLength);
        if (count == 0)
            return LetterCountMin(wordLength, 1, letter).Invert();
        else
            return new LetterCountImpl { Letter = letter, Count = count };
    }

    /// Returns a query whose result contains all words that contain *at least* a certain number of occurrences of a character.
    /// The count must be over zero.
    public static WordQuery LetterCountMin(int wordLength, int count, char letter)
    {
        Debug.Assert(count > 0 && count <= wordLength);
        WordQuery? query = null;
        for (var i = count; i <= wordLength; i++)
        {
            var fragment = LetterCount(wordLength, i, letter);
            query = query == null ? fragment : query.Or(fragment);
        }
        Debug.Assert(query != null);
        return query;
    }

    /// Returns a query whose result includes all words *not* included in this query.
    public WordQuery Invert() => new InverseImpl { Source = this };

    /// Returns a query whose result includes only words in this query *and* the other query.
    public WordQuery And(WordQuery other) => new AndImpl { Left = this, Right = other };

    /// Returns a query whose result includes words in this query *or* the other query (or both).
    public WordQuery Or(WordQuery other) => new OrImpl { Left = this, Right = other };
}

internal sealed class OrImpl : WordQuery
{
    public WordQuery Left { get; set; }
    public WordQuery Right { get; set; }
    
    public override string ToString() => $"(OR {Left} {Right})";
    public override int GetHashCode() => HashCode.Combine(1, Left, Right); // The 1 distinguishes us from AND
    
    public override bool Equals(WordQuery? other)
    {
        if (other is OrImpl otherImpl)
            return otherImpl.Left.Equals(Left) && otherImpl.Right.Equals(Right);
        return false;
    }

    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts)
    {
        using var left = Left.Evaluate(chain, counts).GetEnumerator();
        using var right = Right.Evaluate(chain, counts).GetEnumerator();
        var leftValid = left.MoveNext();
        var rightValid = right.MoveNext();

        while (leftValid && rightValid)
        {
            var compared = left.Current.CompareTo(right.Current);
            var leftNext = true;
            var rightNext = true;
            if (compared == 0)
            {
                yield return left.Current;
            }
            else if (compared < 0)
            {
                yield return left.Current;
                rightNext = false;
            }
            else
            {
                yield return right.Current;
                leftNext = false;
            }

            if (leftNext) leftValid = left.MoveNext();
            if (rightNext) rightValid = right.MoveNext();
        }

        while (leftValid)
        {
            yield return left.Current;
            leftValid = left.MoveNext();
        }
        
        while (rightValid)
        {
            yield return right.Current;
            rightValid = right.MoveNext();
        }
    }
}

internal sealed class AndImpl : WordQuery
{
    public WordQuery Left { get; set; }
    public WordQuery Right { get; set; }

    public override string ToString() => $"(AND {Left} {Right})";
    public override int GetHashCode() => HashCode.Combine(0, Left, Right); // The 0 distinguishes us from OR
    
    public override bool Equals(WordQuery? other)
    {
        if (other is AndImpl otherImpl)
            return otherImpl.Left.Equals(Left) && otherImpl.Right.Equals(Right);
        return false;
    }
    
    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts)
    {
        using var left = Left.Evaluate(chain, counts).GetEnumerator();
        using var right = Right.Evaluate(chain, counts).GetEnumerator();
        if (!left.MoveNext() || !right.MoveNext())
            yield break;

        while (true)
        {
            var compared = left.Current.CompareTo(right.Current);
            var leftNext = true;
            var rightNext = true;
            
            if (compared == 0) 
                yield return left.Current;
            else if (compared < 0) 
                rightNext = false;
            else
                leftNext = false;

            if (leftNext && !left.MoveNext()) yield break;
            if (rightNext && !right.MoveNext()) yield break;
        }
    }
}

internal sealed class InverseImpl : WordQuery
{
    public WordQuery Source { get; set; }
    
    public override string ToString() => $"(NOT {Source})";
    public override int GetHashCode() => HashCode.Combine(0, Source.GetHashCode()); // This distinguishes us from the cacher

    public override bool Equals(WordQuery? other)
    {
        if (other is InverseImpl otherImpl)
            return otherImpl.Source.Equals(Source);
        return false;
    }
    
    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts) => 
        chain.InvertQuery(Source.Evaluate(chain, counts));
}

internal sealed class LetterCountImpl : WordQuery
{
    public int Count { get; init; }
    public char Letter { get; init; }
    
    public override string ToString() => $"{Letter}={Count}";
    public override int GetHashCode() => HashCode.Combine(Count, Letter);
    
    public override bool Equals(WordQuery? other)
    {
        if (other is LetterCountImpl otherImpl)
            return otherImpl.Count == Count && otherImpl.Letter == Letter;
        return false;
    }
    
    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts) => counts.Query(Count, Letter);
}

internal sealed class LetterAtPosImpl : WordQuery
{
    public int Position { get; init; }
    public char Letter { get; init; }
    
    public override string ToString() => $"{Letter}@{Position}";
    public override int GetHashCode() => HashCode.Combine(Position, Letter);
    
    public override bool Equals(WordQuery? other)
    {
        if (other is LetterAtPosImpl otherImpl)
            return otherImpl.Position == Position && otherImpl.Letter == Letter;
        return false;
    }

    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts) => chain.Query(Position, Letter);
}

internal sealed class CacheImpl : WordQuery
{
    public WordQuery Source { get; init; }
    private List<int>? _cache;

    public override bool Equals(WordQuery? other) =>
        other is CacheImpl otherImpl && otherImpl.Source.Equals(Source);
    
    public override int GetHashCode() => HashCode.Combine(1, Source.GetHashCode()); // This distinguishes us from NOT
    
    public override string ToString() => $"(CACHE {Source})";

    public override IEnumerable<int> Evaluate(WordChain chain, WordCounts counts)
    {
        if (_cache == null)
            _cache = Source.Evaluate(chain, counts).ToList();
        return _cache;
    }
}

/// Parses a text representation of word queries into WordQuery structures.
public sealed class WordQueryParser
{
    enum Operator
    {
        Position,
        ExactCount,
        AtLeastCount,
    }

    enum TermCharacter
    {
        Letter,
        Operator,
        Number,
        Negation
    }

    /// Contains information required to parse a parenthesized group.
    private class GroupState(int wordLength)
    {
        // FIXME: Some of this could be moved into the parent class, since it's only useful when
        // building terms and we can't split terms across groups.
        public List<WordQuery> Disjunctions = new();
        public WordQuery? Conjunction = null;
        public bool TermAllowed = true;
        public bool Negated = false;
        public Operator? Op = null;
        public char? Letter = null;
        public char[] Pattern = new char[wordLength];
        public int PatternPos = -1;
    }

    private string _query;
    private int _wordLength;
    private GroupState _current;
    private Stack<GroupState> _groups;

    private WordQueryParser(string query, int wordLength)
    {
        _query = query;
        _wordLength = wordLength;
        _current = new GroupState(wordLength);
        _groups = new Stack<GroupState>();
    }

    public static WordQuery Parse(string query, int wordLength)
    {
        var parser = new WordQueryParser(query, wordLength);
        parser.Parse();
        return parser.FoldGroupDisjunctions();
    }

    private void Parse()
    {
        for (var i = 0; i < _query.Length; i++)
        {
            var ch = _query[i];
            if (char.IsWhiteSpace(ch)) continue;
        
            ch = char.ToLowerInvariant(ch);
            TermCharacter? chType = ClassifyPatternCharacter(ch);
            if (ch == '~' || _current.PatternPos >= 0)
            {
                HandlePatternCharacter(i, ch);
            }
            else if (chType != null)
            {
                HandleTermCharacter(i, ch, chType.Value);
            }
            else if (ch == '(')
            {
                // Don't check partial term here because that also includes '!', which we want to
                // allow as a prefix before groups. Also don't bother checking the pattern position
                // since the first branch will have handled this character if we were in a pattern.
                if (!_current.TermAllowed || _current.Letter != null)
                    throw new InvalidDataException($"At {i}: Must have '&' or '|' between two terms");
            
                _groups.Push(_current);
                _current = new GroupState(_wordLength);
            }
            else if (ch == ')')
            {
                if (_groups.Count == 0)
                    throw new InvalidDataException($"At {i}: Cannot have ')' without matching '('");
                
                ValidateEndOfGroup();
                var term = FoldGroupDisjunctions();
                _current = _groups.Pop();
                FinalizeTerm(term);
            }
            else if (ch == '&')
            {
                if (_current.TermAllowed || _current.Conjunction == null || PartialTerm())
                    throw new InvalidDataException($"At {i}: Expected term before '&'");
            
                // Nothing to do here, all completed terms are merged into conjunctions by default
                _current.TermAllowed = true;
            }
            else if (ch == '|')
            {
                if (_current.TermAllowed || _current.Conjunction == null || PartialTerm())
                    throw new InvalidDataException($"At {i}: Expected term before '|'");

                _current.TermAllowed = true;
                _current.Disjunctions.Add(_current.Conjunction);
                _current.Conjunction = null;
            }
            else
                throw new InvalidDataException($"At {i}: Expression has unexpected character '{ch}'");
        }
    
        if (_groups.Count > 0)
            throw new InvalidDataException("Query ended while a '()' group was still open");
        ValidateEndOfGroup();
    }

    private void ValidateEndOfGroup()
    {
        if (_current.PatternPos != -1)
            throw new InvalidDataException("Group ended on an unfinished pattern");
        if (_current.Letter != null || _current.Op != null || _current.Negated)
            throw new InvalidDataException("Group ended on an unfinished term");
        if (_current.Conjunction == null || _current.TermAllowed)
            throw new InvalidDataException("Group is empty, or ends with an '&' or '|'");
    }

    private WordQuery FoldGroupDisjunctions()
    {
        // ValidateEndOfGroup() must have been called before this point, either in Parse() or
        // before Parse() returns
        Debug.Assert(_current.Conjunction != null);
        if (_current.Disjunctions.Count == 0)
            return _current.Conjunction;

        _current.Disjunctions.Add(_current.Conjunction);
        return _current.Disjunctions.Aggregate((result, disj) => result.Or(disj));
    }

    private TermCharacter? ClassifyPatternCharacter(char ch) =>
        ch switch
        {
            >= '0' and <= '9' => TermCharacter.Number,
            >= 'a' and <= 'z' => TermCharacter.Letter,
            '@' or '=' or '+' => TermCharacter.Operator,
            '!' => TermCharacter.Negation,
            _ => null
        };

    private void HandleTermCharacter(int i, char ch, TermCharacter chType)
    {
        switch (chType)
        {
            case TermCharacter.Negation:
                if (!_current.TermAllowed)
                    throw new InvalidDataException($"At {i}: Must have '&' or '|' between two terms");
                if (_current.Negated)
                    throw new InvalidDataException($"At {i}: Cannot repeat '!'");
            
                _current.Negated = true;
                break;
            case TermCharacter.Letter:
                if (!_current.TermAllowed)
                    throw new InvalidDataException($"At {i}: Must have '&' or '|' between two terms");
                if (_current.Letter != null)
                    throw new InvalidDataException($"At {i}: Term has letter, expected operator (@ = +)");
            
                _current.Letter = ch;
                break;
            case TermCharacter.Operator:
                if (_current.Letter == null)
                    throw new InvalidDataException($"At {i}: Expected letter before operator");
                if (_current.Op != null)
                    throw new InvalidDataException($"At {i}: Term has repeated operator, expected position or count");
            
                _current.Op = ch switch
                {
                    '@' => Operator.Position,
                    '=' => Operator.ExactCount,
                    '+' => Operator.AtLeastCount,
                    _ => throw new NotImplementedException("Unreachable")
                };
                break;
            case TermCharacter.Number:
                if (_current.Op == null)
                    throw new InvalidDataException($"At {i}: Expected operator before count or position");

                // op != null implies that letter != null. (a) You cannot set the operator
                // without having a letter, and (b) we clear both the letter and operator after constructing a term
                Debug.Assert(_current.Letter != null);
                var value = ch - '0';
                var term = _current.Op switch
                {
                    Operator.Position => WordQuery.LetterAtPos(value, _current.Letter.Value),
                    Operator.ExactCount => WordQuery.LetterCount(_wordLength, value, _current.Letter.Value),
                    Operator.AtLeastCount => WordQuery.LetterCountMin(_wordLength, value, _current.Letter.Value),
                    _ => throw new NotImplementedException("Unreachable")
                };
            
                FinalizeTerm(term);
                _current.Letter = null;
                _current.Op = null;
                _current.Negated = false;
                break;
        }
    }

    private void HandlePatternCharacter(int i, char ch)
    {
        if (ch == '~')
        {
            if (!_current.TermAllowed)
                throw new InvalidDataException($"At {i}: Must have '&' or '|' between two terms");
            else if (_current.PatternPos != -1 || _current.Letter != null || _current.Op != null)
                throw new InvalidDataException($"At {i}: '~' can only appear before a pattern");

            _current.PatternPos = 0;
        }
        else if (ch == '_')
            _current.Pattern[_current.PatternPos++] = '\0';
        else if (ch >= 'a' && ch <= 'z')
            _current.Pattern[_current.PatternPos++] = ch;
        else
            throw new InvalidDataException($"At {i}: Pattern can only contain '_' or letters");

        if (_current.PatternPos == _wordLength)
        {
            var term = WordQuery.Pattern(_current.Pattern);
            FinalizeTerm(term);
            _current.PatternPos = -1;
        }
    }

    private bool PartialTerm() =>
        _current.Negated || _current.Letter != null || _current.PatternPos != -1;

    private void FinalizeTerm(WordQuery term)
    {
        if (_current.Negated)
            term = term.Invert();
    
        _current.Negated = false;
        _current.Conjunction = _current.Conjunction == null ? term : _current.Conjunction.And(term);
        _current.TermAllowed = false;
    }
}