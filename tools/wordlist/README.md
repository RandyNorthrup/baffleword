# Word list

Baffleword accepts exactly the words that North American tournament play
accepts: the NASPA Word List, 2023 edition (NWL2023). It has 196,601 words.
The 107 two-letter ones are too short to play, so the dictionary holds the
other **196,494**. Nothing is added and nothing is left out.

| File | Purpose |
|---|---|
| `build_wordlist.py` | Downloads the pinned source, checks it and writes the dictionary. Python 3.12 or later, standard library only. |
| `sources.json` | The source's URL (pinned to a commit), SHA-256 and word count. |
| `quiet_words.py` | The slurs and strong profanity that the game accepts but never asks for. |

## Rebuild

```sh
python -I tools/wordlist/build_wordlist.py
```

The script writes two files, and gives the same bytes every time:

| File | Contents |
|---|---|
| `src/Baffleword.App/Assets/WordLists/english.txt` | Every playable word, lowercase, one per line, sorted. |
| `src/Baffleword.Core/Dictionary/quiet-words.txt` | The 299 of them that the game never asks for. |

`--check` writes nothing and fails if either file differs from the source.

Only the words are taken. The source also has definitions; they stay in the
work directory (`~/.cache/baffleword-wordlist`, or `--work-dir`).

## Quiet words

The tournament list has slurs and strong profanity on it. They score like any
other word when a player traces them, and the results list them among the
words missed. The game never asks for one: not as a hint, a Golden Word or a
riddle. The online service refuses the same words in player names and chat
(`server/tools/build_data.py`).

## Moving to a new edition

1. Change the URL, SHA-256 and word count in `sources.json`.
2. Run the script.
3. Update the count and hash in
   `tests/Baffleword.Core.Tests/Dictionary/ShippedWordListTests.cs`, and
   `dictionaryHash` in `server/src/rounds.ts` and
   `src/Baffleword.App/Services/Online/OnlineProtocol.cs`.
4. Release the game and deploy the server together: ranked online play needs
   both to have the same dictionary.
