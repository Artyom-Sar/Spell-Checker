# Spell Checker

A C#/.NET implementation of the spell-checking problem described in `CQG - Spell Checker.pdf`.

## The problem

Input is a dictionary (free-format words) followed by a `===` line, then zero or more lines of
text followed by another `===` line. Every word (a maximal run of letters) in the text is checked
against the dictionary, case-insensitively, and replaced according to these rules:

- If the word is in the dictionary, print it unchanged, in its **original casing from the text**.
- Otherwise, look for dictionary words reachable within **two edits**, where an edit is a single
  character **insertion or deletion** (there are no substitutions) — with one restriction: **if
  both edits are insertions, or both are deletions, they may not be of adjacent characters**.
  - If any one-edit correction exists, all two-edit corrections are discarded.
  - Zero candidates → print `{word?}`.
  - One candidate → print it, in the dictionary's casing.
  - More than one → print `{W1 W2 ...}`, in the order the words first appear in the dictionary.
- All whitespace between words is reproduced exactly.

The specification warns that the dictionary and text may be large enough to raise performance
issues, so comparing every text word against every dictionary word is not acceptable.

## Algorithm

### Length difference determines the edit type

Because only insertion and deletion are permitted, the length difference between the query and a
candidate fixes what kind of correction could connect them:

| `len(candidate) − len(query)` | Only possible correction |
|---|---|
| 0 | identical (0 edits), or one deletion **plus** one insertion (2 edits) — never exactly 1 |
| ±1 | a single deletion or insertion |
| ±2 | two deletions or two insertions — the adjacency restriction applies |
| otherwise | unreachable within two edits |

This follows from `distance(A, B) = |A| + |B| − 2·LCS(A, B)` for insert/delete-only edit distance.
Equal-length pairs therefore always pair a deletion with an insertion — a *mixed* pair — and since
the restriction applies only when "the edits are both insertions or both deletions," equal-length
corrections are never restricted. Only the ±2 cases need the adjacency check.

### Candidate lookup: a single-deletion index

Instead of scanning the dictionary, each dictionary word is indexed by the strings obtained by
deleting exactly one of its characters. Given a query the engine then performs only hash lookups:

| Case | How candidates are found |
|---|---|
| Exact | look the query up directly |
| Candidate 1 shorter | look up each single-deletion variant of the query |
| Candidate 1 longer | look up the query in the deletion index |
| Candidate same length | look up each single-deletion variant of the query in the deletion index |
| Candidate 2 shorter | look up each double-deletion variant of the query, then verify adjacency |
| Candidate 2 longer | insert one letter into the query, look that up in the deletion index, then verify adjacency |

Two-edit work only runs when no one-edit candidate was found, matching the specification's rule
that one-edit corrections suppress two-edit ones. A word-length histogram lets each branch be
skipped outright when the dictionary contains no word of the length that branch targets.

**Why only single deletions are stored.** The textbook SymSpell approach also stores a
*two*-deletion index, which answers the "candidate 2 longer" case in a single lookup. That index
costs `O(L²)` entries per word instead of `O(L)`, and measurement showed it dominating everything
else — see [Memory](#space-complexity). This implementation drops it and instead reaches those
candidates by inserting one letter into the query and consulting the single-deletion index: any
word two characters longer than the query must pass through such an intermediate string. Only
letters actually observed in the dictionary are tried, since inserting any other letter could not
produce a dictionary word.

### The adjacency restriction

A candidate found at a ±2 length difference is not yet a valid correction. The index only shows
that *some* pair of deleted positions produces a match; it does not show whether that pair was
adjacent, nor whether a different, non-adjacent pair also works. Repeated letters make this a real
distinction: several position pairs can delete down to the same string, and the restriction
disqualifies a correction only when **every** such pair is adjacent.

`DoubleDeletionValidator` therefore checks the two strings directly, searching for the existence of
one non-adjacent pair rather than testing whichever pair happened to surface the candidate. It
narrows the search using two necessary conditions — the first removed index cannot exceed the
common prefix length, and the second cannot precede the start of the common suffix — which makes
the typical case a handful of probes instead of `O(L²)`.

Adjacency is always evaluated on positions in the **longer** string, which is where the two
characters actually sit next to each other. That makes the deletion and insertion cases exact
mirrors, as they must be, since the two operations are inverses.

This is the specification's own example: `hints` → `his` requires deleting `n` and `t`, which are
adjacent, and because `h`, `i` and `s` each occur once there is no other alignment — so the
correction is rejected and the output is `{hints?}`.

## Complexity

Let `D` = distinct dictionary words, `T` = words in the text, `L` = maximum word length, `Σ` = the
number of distinct letters in the dictionary. The specification bounds `L` at 50.

### Time

**Building the index:** each word contributes `O(L)` variants, each costing `O(L)` to materialise
and hash — `O(D · L²)` overall, i.e. **`O(D)`** for bounded `L`.

**Correcting one word:**

| Branch | Lookups | Cost each |
|---|---|---|
| exact | 1 | `O(L)` |
| one edit | `O(L)` | `O(L)` |
| two edits, equal length | `O(L)` | `O(L)` |
| two edits, 2 shorter | `O(L²)` | `O(L)` |
| two edits, 2 longer | `O(Σ · L)` | `O(L)` |

The dominant term is `O(L² · L) = O(L³)` for the double-deletion branch and `O(Σ · L²)` for the
insertion branch, plus adjacency verification of surviving candidates. With `L` bounded this is
**`O(1)` per word**, so **`O(T)`** across the text.

**Overall: `O(D + T)`** — linear in the input — against `O(D · T)` for brute-force pairwise
comparison, or worse if each comparison computed a full edit distance.

Note the constants differ sharply by branch: correctly spelled words cost a single hash lookup,
while a word with no one-edit match runs the full two-edit search. Real text is mostly spelled
correctly, so the cheap path dominates in practice.

### Space

The index stores, per distinct dictionary word, `O(L)` variant strings of length `O(L)`, giving
**`O(D · L²)` characters**, i.e. **`O(D)`** for bounded `L`. Posting lists are held in one flat
`int[]` addressed by offsets (a compressed sparse-row layout) rather than one `List<T>` per key,
which matters because most variants are produced by exactly one word and a per-key list object
would cost roughly 128 bytes of object header and growth slack each, versus four bytes per posting.

Measured retained heap after building the index (64-bit, .NET 9):

| Dictionary | Two-deletion index | This implementation |
|---|---|---|
| 50,000 words, 4–12 chars | 330 MB | **38 MB** |
| 50,000 words, 4–20 chars | 864 MB | **53 MB** |
| 20,000 words, 40–50 chars | 4,953 MB | **139 MB** |
| 200,000 words, 4–12 chars | — | **158 MB** |

The `O(L²)`-entry variant is not merely heavier but unusable at the specification's stated 50-character
maximum: extrapolating the third row, a 100,000-word dictionary of long words would need roughly
25 GB.

### The trade-off

Dropping the two-deletion index moves work from build time to query time. Measured with a
deliberately pathological workload — 20,000 probes that are *all* random strings, so nearly every
one misses and runs the complete two-edit search:

| Corpus | Build (before → after) | 20k all-miss queries (before → after) | Total |
|---|---|---|---|
| 50k words, 4–12 | 1687 → **193 ms** | 240 → 972 ms | 1927 → **1165 ms** |
| 50k words, 4–20 | 3407 → **215 ms** | 282 → 1895 ms | 3689 → **2110 ms** |
| 20k words, 40–50 | 19793 → **547 ms** | 3118 → 8892 ms | 22911 → **9439 ms** |

Individual misses are 3–7× more expensive, but the build saving more than pays for it: the current
design is faster end-to-end in every configuration measured, while using 8–36× less memory. The
crossover — where storing the second index would start to win on time — is around 40,000 *missing*
words per run for the first corpus, and it would still cost 8.6× the memory. Since the task is a
single batch pass and real text is mostly spelled correctly, this is the right side of the trade.

Per-query allocation is 56–97 bytes (essentially just the candidate list): variant generation
writes into stack buffers and probes the index through .NET 9's `GetAlternateLookup<ReadOnlySpan<char>>`,
so no strings are allocated for lookups. Words longer than a 256-character stack buffer fall back
to the heap, so oversized input is handled rather than overflowing the stack.

## Implementation decisions

- **Project layout.** `SpellChecker.Core` holds all logic as a testable library whose only I/O
  dependency is `TextReader`/`TextWriter`. `SpellChecker.Cli` is a thin console wrapper.
- **Casing.** "Print it as is" preserves the *text's* casing for an exact match; a correction uses
  the *dictionary's* casing. Where a word repeats case-insensitively in the dictionary, the first
  occurrence fixes both its casing and its ordering position.
- **Ordering.** Word ids are assigned in dictionary order and posting lists are built by a stable
  counting sort, so postings emerge already in dictionary order and ordering candidates is a plain
  integer sort — no separate ordering table is needed.
- **What counts as a word.** The specification defines words as "strings of letters," so word
  boundaries are runs of `char.IsLetter`; everything else is inter-word content reproduced
  verbatim. Consequently `don't` is two words, `don` and `t`, and digits are not part of words.
- **Section delimiters.** A line is a delimiter if it equals `===` after trimming. A missing
  closing `===` is tolerated (end of input ends the section) rather than treated as an error.
- **Tokenization.** Tokens carry offsets into the line rather than substrings, so tokenizing
  allocates nothing and correctly spelled words are echoed straight from the source line.
- **Thread safety.** `SpellingDictionary` is immutable once built and holds no lazy state, and
  `SpellCheckerEngine` keeps every buffer local to a call, so one instance of each may be shared
  across threads and queried concurrently without synchronisation. Lookups hand back
  `ReadOnlySpan<int>` views over internal storage, so callers cannot mutate it. This is covered by
  tests, not just asserted here.
- **Line endings.** Output uses the writer's newline convention. Whitespace *within* a line is
  preserved character for character, as the specification requires.

## Project structure

```
SpellChecker.sln
Directory.Build.props            Shared compiler settings (nullable, warnings as errors)
src/
  SpellChecker.Core/
    Tokenization/                Allocation-free splitting of lines into word / non-word runs
    Dictionary/                  SpellingDictionary index + span-based variant writing
    Correction/                  SpellCheckerEngine + adjacency-restriction verification
    Formatting/                  Rendering a CorrectionResult as output text
    Parsing/                     Splitting raw input into dictionary words + text lines
    SpellCheckDocumentProcessor.cs
  SpellChecker.Cli/              Console entry point (stdin/stdout or file arguments)
tests/
  SpellChecker.Core.Tests/       Unit, integration, fuzz, concurrency and performance tests
```

## Build and run

Requires the .NET 9 SDK.

```bash
dotnet build
```

Read a file, write to stdout:

```bash
dotnet run --project src/SpellChecker.Cli -- input.txt
```

Pipe via stdin, matching the specification's input/output style:

```bash
dotnet run --project src/SpellChecker.Cli < input.txt
```

Write to a file (either argument may be `-` for the console):

```bash
dotnet run --project src/SpellChecker.Cli -- input.txt output.txt
```

## Run the tests

```bash
dotnet test
```

89 tests covering:

- the specification's worked example, end to end and byte for byte;
- exact matches, no-correction, one-edit, two-edit, multiple corrections, dictionary ordering,
  case-insensitive matching, casing preservation, whitespace preservation and empty sections;
- **differential fuzz tests** against an independent brute-force oracle that enumerates reachable
  strings by literally applying edit operations and tracking edited positions, rather than reusing
  the engine's length-difference reasoning. The fuzz tests assert that every outcome branch — and
  rejection caused specifically by the adjacency restriction — was actually exercised, so a passing
  run cannot be vacuous;
- robustness: absent delimiters, empty input, words at and beyond the 256-character stack-buffer
  boundary, degenerate dictionaries and null arguments;
- concurrency: a shared dictionary and engine queried from eight threads produce identical results;
- performance: linear-ish scaling, lookup cost independent of dictionary size, and a memory ceiling
  that would trip if the per-word index regressed from `O(L)` to `O(L²)` entries.
