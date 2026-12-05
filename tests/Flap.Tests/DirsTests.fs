module Flap.Tests.DirsTests

open Xunit
open Flap

let private env (pairs: (string * string) list) (name: string) = pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

[<Fact>]
let ``XDG variables win on Linux and macOS`` () =
    let e = env [ "HOME", "/home/d"; "XDG_CONFIG_HOME", "/x/c"; "XDG_DATA_HOME", "/x/d"; "XDG_CACHE_HOME", "/x/k" ]
    for os in [ Os.Linux; Os.MacOs ] do
        Assert.Equal(Some "/x/c/app", Dirs.configDirWith e os "app")
        Assert.Equal(Some "/x/d/app", Dirs.dataDirWith e os "app")
        Assert.Equal(Some "/x/k/app", Dirs.cacheDirWith e os "app")

[<Fact>]
let ``fall back to the home directory`` () =
    let e = env [ "HOME", "/home/d" ]
    Assert.Equal(Some "/home/d/.config/app", Dirs.configDirWith e Os.Linux "app")
    Assert.Equal(Some "/home/d/.local/share/app", Dirs.dataDirWith e Os.MacOs "app")
    Assert.Equal(Some "/home/d/.cache/app", Dirs.cacheDirWith e Os.Linux "app")

[<Fact>]
let ``a relative or empty XDG value is ignored`` () =
    let e = env [ "HOME", "/home/d"; "XDG_CONFIG_HOME", "rel/path"; "XDG_DATA_HOME", "" ]
    Assert.Equal(Some "/home/d/.config/app", Dirs.configDirWith e Os.Linux "app")
    Assert.Equal(Some "/home/d/.local/share/app", Dirs.dataDirWith e Os.Linux "app")

[<Fact>]
let ``no home and no XDG variable gives none`` () =
    Assert.Equal(None, Dirs.configDirWith (env []) Os.Linux "app")

[<Fact>]
let ``Windows uses APPDATA and LOCALAPPDATA`` () =
    let e = env [ "APPDATA", @"C:\Users\d\AppData\Roaming"; "LOCALAPPDATA", @"C:\Users\d\AppData\Local"; "PROGRAMDATA", @"C:\ProgramData" ]
    Assert.Equal(Some @"C:\Users\d\AppData\Roaming\app", Dirs.configDirWith e Os.Windows "app")
    Assert.Equal(Some @"C:\Users\d\AppData\Local\app", Dirs.dataDirWith e Os.Windows "app")
    Assert.Equal(Some @"C:\Users\d\AppData\Local\app\cache", Dirs.cacheDirWith e Os.Windows "app")
    Assert.Equal(Some @"C:\ProgramData\app", Dirs.systemConfigDirWith e Os.Windows "app")

[<Fact>]
let ``Windows falls back to USERPROFILE`` () =
    let e = env [ "USERPROFILE", @"C:\Users\d" ]
    Assert.Equal(Some @"C:\Users\d\AppData\Roaming\app", Dirs.configDirWith e Os.Windows "app")
    Assert.Equal(Some @"C:\Users\d\AppData\Local\app", Dirs.dataDirWith e Os.Windows "app")
    Assert.Equal(None, Dirs.systemConfigDirWith e Os.Windows "app")

[<Fact>]
let ``the system directory is under etc on Unix`` () =
    Assert.Equal(Some "/etc/app", Dirs.systemConfigDirWith (env []) Os.Linux "app")

[<Fact>]
let ``the real helpers answer for this machine`` () =
    let os = Dirs.currentOs ()
    Assert.Equal(Dirs.configDir "app", Dirs.configDirWith (fun n -> match System.Environment.GetEnvironmentVariable n with | null -> None | v -> Some v) os "app")
