namespace Flap.Console

/// Pure colour-capability detection; callers supply the inputs.
module Capability =

    /// Whether to emit colour. False when output is not a terminal, when `NO_COLOR` is set to a
    /// non-empty value (https://no-color.org), or when `TERM` is `dumb`.
    let supportsColour (isTty: bool) (noColor: string option) (term: string option) : bool =
        let noColorSet =
            match noColor with
            | Some v -> v <> ""
            | None -> false

        let dumb =
            match term with
            | Some "dumb" -> true
            | _ -> false

        isTty && not noColorSet && not dumb

    /// Whether to animate (redraw a line in place). False when output is not a terminal or `TERM` is
    /// `dumb`. Unlike colour, `NO_COLOR` does not affect it.
    let supportsAnimation (isTty: bool) (term: string option) : bool =
        let dumb =
            match term with
            | Some "dumb" -> true
            | _ -> false

        isTty && not dumb
