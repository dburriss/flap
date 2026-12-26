namespace Flap.Console

/// The pure parts of a scrolling list: which rows are in view, where a navigation key moves the cursor, and
/// filtering items by what the user typed. Nothing here draws or reads input, so the prompts (`Ask.select`,
/// `Ask.multiSelect`) and any other list widget can share it. Compiles under Fable.
module Viewport =

    /// `v` limited to the range `lo` to `hi`.
    let clamp (lo: int) (hi: int) (v: int) : int = max lo (min hi v)

    /// The first row of the window of `page` rows that keeps `cursor` in view, roughly centred. The window
    /// never runs past the last of `count` rows, and is 0 when everything fits (`count <= page`).
    let windowStart (count: int) (page: int) (cursor: int) : int =
        if count <= page then 0 else clamp 0 (count - page) (cursor - page / 2)

    /// The window of rows to show when rows take different numbers of lines (a label that wraps): its first row
    /// and how many rows it holds, for `count` rows where row `i` takes `linesOf i` lines, with at most `page`
    /// rows and `budget` lines, and the `cursor` row in it. Rows join above and below the cursor in turn (above
    /// first), so the cursor sits near the middle as with `windowStart`; a side stops at its end or at a row
    /// that does not fit, and the other side goes on. The cursor row is always in, even when taller than
    /// `budget`. With every row one line and `budget` at least `page`, the window is `windowStart`'s. `(0, 0)`
    /// when there are no rows. Pure.
    let windowLines (linesOf: int -> int) (budget: int) (page: int) (count: int) (cursor: int) : int * int =
        if count <= 0 then
            0, 0
        else
            let cursor = clamp 0 (count - 1) cursor

            let rec grow (first: int) (last: int) (used: int) (aboveOpen: bool) (belowOpen: bool) (aboveNext: bool) =
                let n = last - first + 1

                if n >= page || (not aboveOpen && not belowOpen) then
                    first, n
                elif (aboveNext && aboveOpen) || not belowOpen then
                    let lines = if first > 0 then linesOf (first - 1) else 0

                    if first > 0 && lines <= budget - used then grow (first - 1) last (used + lines) true belowOpen false
                    else grow first last used false belowOpen false
                else
                    let lines = if last < count - 1 then linesOf (last + 1) else 0

                    if last < count - 1 && lines <= budget - used then grow first (last + 1) (used + lines) aboveOpen true true
                    else grow first last used aboveOpen false true

            grow cursor cursor (linesOf cursor) true true true

    /// Move the cursor for a navigation key over `count` rows, or `None` when the key is not navigation (or
    /// there are no rows). Up and Down wrap around the ends; PageUp and PageDown move by `page` rows and stop
    /// at the ends; Home and End go to the first and last row.
    let navigate (page: int) (count: int) (cursor: int) (key: Key) : int option =
        if count = 0 then
            None
        else
            match key with
            | Key.Up -> Some((cursor - 1 + count) % count)
            | Key.Down -> Some((cursor + 1) % count)
            | Key.PageUp -> Some(max 0 (cursor - page))
            | Key.PageDown -> Some(min (count - 1) (cursor + page))
            | Key.Home -> Some 0
            | Key.End -> Some(count - 1)
            | _ -> None

    // Plain substring search, ordinal; both sides are already lower-cased by the caller.
    let private indexOfText (needle: string) (haystack: string) : int =
        let last = haystack.Length - needle.Length

        let rec go i =
            if i > last then -1
            elif haystack.Substring(i, needle.Length) = needle then i
            else go (i + 1)

        go 0

    /// The items (with their position in the full list) that `score query label` accepts, best score first; items
    /// with the same score keep their order. A query that is empty or only spaces keeps all, in order. `score`
    /// gets the query as typed and the label, and returns `None` to leave the item out.
    let rank (score: string -> string -> int option) (label: 'a -> string) (items: 'a list) (query: string) : (int * 'a) list =
        let indexed = items |> List.mapi (fun i item -> i, item)

        if query.Trim() = "" then
            indexed
        else
            indexed
            |> List.choose (fun (i, item) -> score query (label item) |> Option.map (fun s -> s, (i, item)))
            |> List.sortBy (fun (s, (i, _)) -> -s, i)
            |> List.map snd

    /// The score of `filter`: the text contains the query, case-insensitively (lower-cased with the invariant
    /// culture); 1 when it starts with it, 0 otherwise.
    let containsScore (query: string) (text: string) : int option =
        match indexOfText (query.ToLowerInvariant()) (text.ToLowerInvariant()) with
        | -1 -> None
        | 0 -> Some 1
        | _ -> Some 0

    /// The items (with their position in the full list) whose label contains `query`, case-insensitively
    /// (the text is lower-cased with the invariant culture). Labels that start with the query come first;
    /// otherwise the order is kept. An empty query keeps all.
    let filter (label: 'a -> string) (items: 'a list) (query: string) : (int * 'a) list =
        if query = "" then items |> List.mapi (fun i item -> i, item) else rank containsScore label items query

    // ---- fzf-style search ---------------------------------------------------------------------------------

    // A character that starts a word: the first, one after a non-alphanumeric, or an upper-case letter after a
    // lower-case one (camelCase). `original` keeps the case; positions are the same in the lower-cased text.
    let private wordStart (original: string) (i: int) : bool =
        i = 0
        || not (System.Char.IsLetterOrDigit original.[i - 1])
        || (System.Char.IsUpper original.[i] && System.Char.IsLower original.[i - 1])

    // The best score of `needle` as a subsequence of `hay` (both lower-cased), or None. Each start where the first
    // character matches is tried, the rest matched greedily: 16 per character, 8 more for one that follows the
    // previous match, 8 more at a word start, 1 off per character skipped between matches.
    let private fuzzyScore (needle: string) (hay: string) (original: string) : int option =
        if needle = "" then
            Some 0
        else
            let attempt (start: int) : int option =
                let mutable score = 16 + (if wordStart original start then 8 else 0)
                let mutable last = start
                let mutable n = 1
                let mutable ok = true

                while ok && n < needle.Length do
                    let next = hay.IndexOf(needle.[n], last + 1)

                    if next < 0 then
                        ok <- false
                    else
                        score <-
                            score
                            + 16
                            + (if next = last + 1 then 8 else -(next - last - 1))
                            + (if wordStart original next then 8 else 0)

                        last <- next
                        n <- n + 1

                if ok then Some score else None

            [ 0 .. hay.Length - 1 ]
            |> List.filter (fun i -> hay.[i] = needle.[0])
            |> List.choose attempt
            |> List.fold (fun best s -> match best with Some b when b >= s -> best | _ -> Some s) None

    // One term of a search query, already lower-cased.
    type private Term =
        | Fuzzy of string
        | Exact of string
        | Prefix of string
        | Suffix of string
        | Whole of string

    let private termOf (raw: string) : bool * Term =
        let negated, body = if raw.StartsWith "!" && raw.Length > 1 then true, raw.Substring 1 else false, raw
        let starts = body.StartsWith "^" && body.Length > 1
        let ends = body.EndsWith "$" && body.Length > 1
        let term =
            match body with
            | _ when body.StartsWith "'" && body.Length > 1 -> Exact(body.Substring 1)
            | _ when starts && ends && body.Length > 2 -> Whole(body.Substring(1, body.Length - 2))
            | _ when starts -> Prefix(body.Substring 1)
            | _ when ends -> Suffix(body.Substring(0, body.Length - 1))
            // a negated plain term is an exact one: "does not contain" is what !word means
            | _ when negated -> Exact body
            | _ -> Fuzzy body
        negated, term

    let private termScore (term: Term) (hay: string) (original: string) : int option =
        match term with
        | Fuzzy t -> fuzzyScore t hay original
        | Exact t ->
            match indexOfText t hay with
            | -1 -> None
            | i -> Some(24 * t.Length + (if wordStart original i then 8 else 0))
        | Prefix t -> if hay.StartsWith t then Some(24 * t.Length + 8) else None
        | Suffix t -> if hay.EndsWith t then Some(24 * t.Length) else None
        | Whole t -> if hay = t then Some(24 * t.Length + 16) else None

    /// The score of an fzf-style query (the "extended search" syntax): the query is split on spaces into terms and
    /// every term must match. A plain term matches fuzzily (its characters in order, gaps allowed); `'term` is an
    /// exact substring, `^term` a prefix, `term$` a suffix, `^term$` the whole text; `!term` (also `!^term`,
    /// `!term$`) must not match. Case-insensitive. Higher is better: consecutive characters and matches at the
    /// start of a word score more, gaps less. `None` when a term fails. Pure.
    let searchScore (query: string) (text: string) : int option =
        let hay = text.ToLowerInvariant()
        let terms = query.ToLowerInvariant().Split([| ' ' |], System.StringSplitOptions.RemoveEmptyEntries)

        terms
        |> Array.fold
            (fun acc raw ->
                match acc with
                | None -> None
                | Some total ->
                    let negated, term = termOf raw

                    match termScore term hay text, negated with
                    | Some s, false -> Some(total + s)
                    | None, true -> Some total
                    | _ -> None)
            (Some 0)

    /// The items (with their position in the full list) that match an fzf-style `query` (see `searchScore`),
    /// best match first; equal scores keep their order. An empty query keeps all.
    let search (label: 'a -> string) (items: 'a list) (query: string) : (int * 'a) list =
        rank searchScore label items query
