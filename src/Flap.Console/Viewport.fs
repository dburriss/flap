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

    /// The items (with their position in the full list) whose label contains `query`, case-insensitively
    /// (the text is lower-cased with the invariant culture). Labels that start with the query come first;
    /// otherwise the order is kept. An empty query keeps all.
    let filter (label: 'a -> string) (items: 'a list) (query: string) : (int * 'a) list =
        let indexed = items |> List.mapi (fun i item -> i, item)

        if query = "" then
            indexed
        else
            let q = query.ToLowerInvariant()

            indexed
            |> List.choose (fun (i, item) ->
                match indexOfText q ((label item).ToLowerInvariant()) with
                | -1 -> None
                | pos -> Some((if pos = 0 then 0 else 1), (i, item)))
            |> List.sortBy fst
            |> List.map snd
