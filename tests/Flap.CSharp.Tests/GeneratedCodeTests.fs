/// The generated part of Flap.CSharp is what the generator makes of the current F# API: if the F# API changed
/// and the generator was not run, this fails with the diff. Accept with `FLAP_UPDATE_SNAPSHOTS=1`
/// (or run `dotnet run --project tools/Flap.CSharp.Gen`), then review the diff.
module Flap.CSharp.Tests.GeneratedCodeTests

open System.IO
open Xunit
open Flap.Testing

let private project = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "src", "Flap.CSharp"))
let private options = Snapshot.options project

let private under (dir: string) =
    Flap.CSharp.Gen.Generator.files () |> List.filter (fun (path, _) -> path.StartsWith(dir + "/"))

[<Fact>]
let ``the generator produces files`` () =
    Assert.NotEmpty(under "Generated")
    Assert.NotEmpty(under "api")

[<Fact>]
let ``the generated C# is up to date`` () = Snapshot.verifyAll options "Generated" (under "Generated")

[<Fact>]
let ``the API listing is up to date`` () = Snapshot.verifyAll options "api" (under "api")
