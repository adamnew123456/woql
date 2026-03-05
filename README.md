# What is this?

This is a query engine and a solver for `*ordle` style games.

# How do I use it?

## Getting Started

Starting from the *woql* subdirectory:

```
cd woql
```

1. Figure out how long the words in your puzzle are. woql uses a word database
   that requires all words to be of the same length. The typical length is 5
   but you can use shorter or longer words if you want.

2. Get a word file. `/usr/share/dict/words` from your preferred `*nix` is a
   good start. woql only supports words that contain English letters, so this
   should be a US or UK English words file. 

3. Clean the words file so it contains only words of the desired length and
   with the allowed characters. If it's not already sorted, do that too.

   `LC_ALL=C grep -E '^[a-z]{5}$' /usr/share/dict/words | sort > woql-words.txt`

4. Create a word database from that dictionary.

   `dotnet run -- write-words words.db woql-words.txt 5`

At this point you can use both the query engine and the solver.

## Query Engine

woql supports a basic query language that lets you filter the word database
down to sets of words that match specific criteria. The `query` command lets
you evaluate these queries against the database:

```
$ dotnet run -- query words.db
woql Interactive Console
Enter the query to view results. Empty line exits.
>
```

You can query in the following ways:

- `LETTER=NUMBER` The letter must appear a specific number of times in the
  word. `e=2` returns all words that contain exactly two `e`. `e=0` also
  works and returns words that contain *no* `e`.

- `LETTER+NUMBER` The letter must appear *at least* a number of times in the
  word. `e+1` returns all words with one or more `e`. `e+0` isn't allowed.

- `LETTER@NUMBER` The letter must appear at a specific position in the word.
  The position starts from 0. `e@0` returns all words that start with an `e`.

- `~PATTERN` Patterns are short-hand for combinations of `@` queries. You can
  think of this as a SQL LIKE. The pattern must be the same length the words
  in the dictionary, and each character is either a letter (which matches
  that character in that position like `@`) or an underscore (allowing any
  character). `~boot_` matches words like `boots`, `booty`, `booth`, etc.

- `QUERY & QUERY` Returns words matching both queries. For example,
  `b@0 & o@1 & o@2 & t@3` is equivalent to the `~boot_` pattern query.

- `QUERY | QUERY` Returns words matching either query. For example,
  `e=3 | e=4 | e=5` is equivalent to `e+3`.

- `!QUERY` Returns all words not matching the query. For example,
  `!e+1` is the same as `e=0` (a word that does *not* contain at
  least one `e` must contain no `e`)

- `(QUERY)` This is just a grouping operator. `!` has higher precedence than
  `&` and `|`, so if you want to negate an `|` you must write `!(QUERY | QUERY)`.

## Solver

You can also use woql as a more traditional solver, either by feeding in guess
results as you play a puzzle yourself, or by simulating a puzzle once you know
its solution.

The `solve` command lets you play interactively. By default it solves one-word
puzzles:

```
$ dotnet run -- solve word.db
Determining next best guess...
Next guess: aloes
Enter the 1 results, 1 per line (gya). Ignore words solved previously.
aaagy
Determining next best guess...
Next guess: strip
Enter the 1 results, 1 per line (gya). Ignore words solved previously.
gaaag
Determining next best guess...
Next guess: abash
Enter the 1 results, 1 per line (gya). Ignore words solved previously.
aaayy
- sheep
```

Here `gya` refers to the color of the tiles in the guess result: Green, Yellow,
and grAy.

It can also solve multi-word puzzles:

```
$ dotnet run -- solve word.db 4                
Determining next best guess...
Next guess: aloes
Enter the 4 results, 1 per line (gya). Ignore words solved previously.
gaaya
yaaaa
yaaaa
yyaya
Determining next best guess...
Next guess: carat
Enter the 4 results, 1 per line (gya). Ignore words solved previously.
ayayy
agaag
ayyaa
ygaaa
Determining next best guess...
Next guess: deign
Enter the 4 results, 1 per line (gya). Ignore words solved previously.
ayaya
aaayy
aayag
ayaay
- agate
- gaunt
- brain
- lance
```

If you already solved the puzzle and you want to see what the solver things,
you can give it a word (or multiple words) to solve for:

```
$ dotnet run -- solve word.db quest salve bears axles
Determining next best guess...
Next guess: aloes
  - aaayy
  - yyayy
  - yaayg
  - gyagg
Determining next best guess...
Next guess: stern
  - yygaa
  - gayaa
  - yayga
  - yayaa
Determining next best guess...
Next guess: beach
  - ayaaa
  - ayyaa
  - gggaa
  - ayyaa
Determining next best guess...
Next guess: acing
  - aaaaa
  - yaaaa
  - yaaaa
  - gaaaa
- quest
- salve
- bears
- axles
```

You can even force a set of initial guesses if you want to see what you should
have guessed next (given where you started from). This is helpful for players
who like to vary their initial guess instead of choosing a specific optimal
one each time:

```
$ dotnet run -- simulate word.db quest +dream +cakes
Determining next best guess...
Next guess: dream
  - aagaa
Determining next best guess...
Next guess: cakes
  - aaayy
Determining next best guess...
Next guess: lapse
  - aaagy
Determining next best guess...
Next guess: aegis
  - ayaay
- quest
```
