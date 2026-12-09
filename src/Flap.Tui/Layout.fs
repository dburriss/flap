namespace Flap.Tui

open Flap.Console

/// Asks a `Region` where a named leaf sits, so the layout is defined once: `View` draws the region, and sizes
/// (a list's page) and hit tests (the mouse) read the same region instead of repeating its arithmetic.
[<RequireQualifiedAccess>]
module Layout =

    /// The box of the first leaf called `name` when `region` is placed in `size`, or `None` when there is no such
    /// leaf or it gets no room.
    let box (region: Region) (name: string) (size: Size) : RegionBox option =
        Region.place region size.Width size.Height |> List.tryFind (fun (n, _) -> n = name) |> Option.map snd

    /// The height of that leaf, or 0 when it is not there.
    let heightOf (region: Region) (name: string) (size: Size) : int =
        match box region name size with
        | Some b -> b.Height
        | None -> 0
