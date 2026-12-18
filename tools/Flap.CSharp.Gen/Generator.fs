/// Generates the C# API of Flap.CSharp from the F# API of Flap, by reflection.
///
/// For each F# module (`Command`, `Arg`, ...) it writes a static partial class of extension methods with the same
/// functions in PascalCase, converting F# types to C# ones at the edge (`Result`, nullables, `IReadOnlyList`,
/// `Func`/`Action`; see `pubD` and `conv`). It also writes `api/flap-api.txt`: every public function, its F#
/// signature and what became of it, so an F# change shows up as a reviewable diff.
///
/// Nothing here is called at run time: `files` is used by `Program.fs` (to write the files) and by the drift test
/// (to check they are current). Run `dotnet run --project tools/Flap.CSharp.Gen` after changing the F# API.
module Flap.CSharp.Gen.Generator

open System
open System.IO
open System.Reflection
open System.Text
open System.Text.RegularExpressions
open Microsoft.FSharp.Core

let private flapAsm : Assembly = typeof<Flap.Arg>.Assembly
let private consoleAsm : Assembly = typeof<Flap.Console.Style>.Assembly

/// One F# module mirrored in C#: where it lives, its F# name, the C# class, the type its functions take last
/// (the receiver), the IL name (`XModule` when a type has the same name; `Outer+Inner` for a nested module) and
/// the API listing it is written to.
type private ModuleSpec =
    { Asm: Assembly
      Ns: string
      Fs: string
      Cs: string
      Subjects: Type list
      Il: string
      Listing: string }

let private flapModule fs cs subject il =
    { Asm = flapAsm; Ns = "Flap"; Fs = fs; Cs = cs; Subjects = [ subject ]; Il = il; Listing = "api/flap-api.txt" }

/// A module of Flap.Console mirrored in C#. F# compiles a module that shares its name with a type (`Style`) to
/// `StyleModule`, and a module that does not to its own name, so the IL name is found, not written.
let private consoleModule (fs: string) cs (subjects: Type list) =
    // A module inside another (`Ask.Text`) is a nested type: `Ask+Text`, or `Ask+TextModule` when a type has its name.
    let path = fs.Replace('.', '+')
    let il = if consoleAsm.GetType("Flap.Console." + path + "Module") <> null then path + "Module" else path
    { Asm = consoleAsm; Ns = "Flap.Console"; Fs = fs; Cs = cs; Subjects = subjects; Il = il; Listing = "api/flap-console-api.txt" }

/// The modules mirrored in C#.
let private modules : ModuleSpec list =
    [ flapModule "App" "FlapApp" typeof<Flap.App> "AppModule"
      flapModule "Command" "FlapCommand" typeof<Flap.Command> "CommandModule"
      flapModule "Arg" "FlapArg" typeof<Flap.Arg> "ArgModule"
      flapModule "Matches" "FlapMatches" typeof<Flap.Matches> "MatchesModule"
      flapModule "Context" "FlapContext" typeof<Flap.Context> "ContextModule"
      flapModule "HandlerError" "FlapHandlerError" typeof<Flap.HandlerError> "HandlerErrorModule"
      flapModule "Value" "FlapValue" typeof<unit> "Value"
      flapModule "ParseError" "FlapParseError" typeof<Flap.ParseError> "ParseErrorModule"
      // `ConsoleColor` would clash with `System.ConsoleColor` in any file with `using System;`.
      consoleModule "Color" "ConsoleColour" [ typeof<Flap.Console.Color> ]
      consoleModule "Link" "ConsoleLink" [ typeof<Flap.Console.Link> ]
      consoleModule "Style" "ConsoleStyle" [ typeof<Flap.Console.Style> ]
      consoleModule "Paint" "ConsolePaint" []
      consoleModule "Capability" "ConsoleCapability" []
      consoleModule "Theme" "ConsoleTheme" [ typeof<Flap.Console.Theme> ]
      consoleModule "Symbols" "ConsoleSymbols" [ typeof<Flap.Console.Symbol> ]
      consoleModule "Width" "ConsoleWidth" []
      consoleModule "Markup" "ConsoleMarkup" []
      consoleModule "MarkupOptions" "ConsoleMarkupOptions" [ typeof<Flap.Console.MarkupOptions> ]
      consoleModule "Block" "ConsoleBlock" []
      consoleModule "GridOptions" "ConsoleGridOptions" [ typeof<Flap.Console.GridOptions> ]
      consoleModule "Cell" "ConsoleCell" [ typeof<Flap.Console.Cell> ]
      consoleModule "Border" "ConsoleBorder" [ typeof<Flap.Console.Border> ]
      consoleModule "TableStyle" "ConsoleTableStyle" [ typeof<Flap.Console.TableStyle> ]
      consoleModule "Table" "ConsoleTable" [ typeof<Flap.Console.Table> ]
      consoleModule "Panel" "ConsolePanel" [ typeof<Flap.Console.Panel> ]
      consoleModule "PanelStyle" "ConsolePanelStyle" [ typeof<Flap.Console.PanelStyle> ]
      consoleModule "Tree" "ConsoleTree" [ typeof<Flap.Console.Tree> ]
      consoleModule "TreeGuides" "ConsoleTreeGuides" [ typeof<Flap.Console.TreeGuides> ]
      consoleModule "TreeOptions" "ConsoleTreeOptions" [ typeof<Flap.Console.TreeOptions> ]
      consoleModule "TreeStyle" "ConsoleTreeStyle" [ typeof<Flap.Console.TreeStyle> ]
      consoleModule "Divider" "ConsoleDivider" [ typeof<Flap.Console.Divider> ]
      consoleModule "DividerStyle" "ConsoleDividerStyle" [ typeof<Flap.Console.DividerStyle> ]
      consoleModule "Bullets" "ConsoleBullets" []
      consoleModule "BulletOptions" "ConsoleBulletOptions" [ typeof<Flap.Console.BulletOptions> ]
      consoleModule "BulletStyle" "ConsoleBulletStyle" [ typeof<Flap.Console.BulletStyle> ]
      consoleModule "Region" "ConsoleRegion" [ typeof<Flap.Console.Region> ]
      consoleModule "BarChart" "ConsoleBarChart" [ typeof<Flap.Console.BarChart> ]
      consoleModule "ChartStyle" "ConsoleChartStyle" [ typeof<Flap.Console.ChartStyle> ]
      consoleModule "Breakdown" "ConsoleBreakdown" [ typeof<Flap.Console.Breakdown> ]
      consoleModule "BreakdownStyle" "ConsoleBreakdownStyle" [ typeof<Flap.Console.BreakdownStyle> ]
      consoleModule "Sparkline" "ConsoleSparkline" [ typeof<Flap.Console.Sparkline> ]
      consoleModule "SparklineStyle" "ConsoleSparklineStyle" [ typeof<Flap.Console.SparklineStyle> ]
      consoleModule "JsonStyle" "ConsoleJsonStyle" [ typeof<Flap.Console.JsonStyle> ]
      consoleModule "JsonHighlight" "ConsoleJsonHighlight" []
      consoleModule "YamlStyle" "ConsoleYamlStyle" [ typeof<Flap.Console.YamlStyle> ]
      consoleModule "YamlHighlight" "ConsoleYamlHighlight" []
      consoleModule "MarkdownStyle" "ConsoleMarkdownStyle" [ typeof<Flap.Console.MarkdownStyle> ]
      consoleModule "MarkdownHighlight" "ConsoleMarkdownHighlight" []
      consoleModule "FigletOptions" "ConsoleFigletOptions" [ typeof<Flap.Console.FigletOptions> ]
      consoleModule "FigletStyle" "ConsoleFigletStyle" [ typeof<Flap.Console.FigletStyle> ]
      consoleModule "Figlet" "ConsoleFiglet" []
      consoleModule "CalendarDate" "ConsoleCalendarDate" [ typeof<Flap.Console.CalendarDate> ]
      consoleModule "CalendarStyle" "ConsoleCalendarStyle" [ typeof<Flap.Console.CalendarStyle> ]
      consoleModule "Calendar" "ConsoleCalendar" [ typeof<Flap.Console.Calendar> ]
      consoleModule "Progress" "ConsoleProgress" [ typeof<Flap.Console.ProgressBar> ]
      consoleModule "Spinner" "ConsoleSpinner" [ typeof<Flap.Console.Spinner> ]
      consoleModule "Format" "ConsoleFormat" []
      consoleModule "Line" "ConsoleLine" []
      consoleModule "Multi" "ConsoleMulti" []
      consoleModule "Ansi" "ConsoleAnsi" [ typeof<Flap.Console.AnsiHtmlOptions> ]
      consoleModule "Viewport" "ConsoleViewport" []
      consoleModule "EditBuffer" "ConsoleEditBuffer" [ typeof<Flap.Console.EditBuffer> ]
      consoleModule "Terminal" "ConsoleTerminal" [ typeof<Flap.Console.Terminal> ]
      consoleModule "TerminalInput" "ConsoleTerminalInput" [ typeof<Flap.Console.TerminalInput> ]
      consoleModule "Recording" "ConsoleRecording" [ typeof<Flap.Console.Recorder> ]
      consoleModule "Ask" "ConsoleAsk" [ typeof<Flap.Console.PromptEnv> ]
      consoleModule "Ask.Text" "ConsoleAskText" [ typedefof<Flap.Console.Ask.Text.Config<_>> ]
      consoleModule "Ask.Confirm" "ConsoleAskConfirm" [ typeof<Flap.Console.Ask.Confirm.Config> ]
      consoleModule "Ask.Toggle" "ConsoleAskToggle" [ typeof<Flap.Console.Ask.Toggle.Config> ]
      consoleModule "Ask.Password" "ConsoleAskPassword" [ typeof<Flap.Console.Ask.Password.Config> ]
      consoleModule "Ask.Select" "ConsoleAskSelect" [ typedefof<Flap.Console.Ask.Select.Config<_>> ]
      consoleModule "Ask.MultiSelect" "ConsoleAskMultiSelect" [ typedefof<Flap.Console.Ask.MultiSelect.Config<_>> ]
      consoleModule "Ask.Editor" "ConsoleAskEditor" [ typeof<Flap.Console.Ask.Editor.Config> ]
      consoleModule "Driver" "ConsoleDriver" [ typeof<Flap.Console.Driver.Handle>; typeof<Flap.Console.Driver.Group>; typeof<Flap.Console.Driver.TaskHandle>; typeof<Flap.Console.Terminal> ] ]

/// The IL type of a module.
let private ilType (m: ModuleSpec) : Type = m.Asm.GetType(m.Ns + "." + m.Il)

/// Members with no generated twin because C# has no good form for them: an option of a generic parameter has
/// no nullable form. Each has a hand-written twin in a `*.Extras.cs` file (the surface test checks that it exists).
let private handwritten : Set<string> =
    set [ "Matches.tryGet"; "Matches.tryGetWith"; "Context.tryGet"
          // Flap.Console: `parent : 'a -> 'k option`.
          "Tree.ofFlat"
          // Flap.Console: `value : 'T option`.
          "Ask.ifMissing"
          // Flap.Console: `int * int -> unit -> unit`, a function that returns a function: generated, it would be a
          // void method that subscribes and unsubscribes at once.
          "Terminal.noResize" ]

let commas (xs: seq<string>) = String.Join(", ", xs)
let isG (d: Type) (t: Type) = t.IsGenericType && t.GetGenericTypeDefinition() = d
let isFunc t = isG typedefof<FSharpFunc<_, _>> t
let isList t = isG typedefof<list<_>> t
let isOpt t = isG typedefof<option<_>> t
let isAsync t = isG typedefof<Async<_>> t
let isResult (t: Type) = isG typedefof<Result<_, _>> t
let isTask (t: Type) = isG typedefof<System.Threading.Tasks.Task<_>> t
/// An F# `seq<'a>`, which is `IEnumerable<'a>` itself (an F# list is a different type, so it is not one of these).
let isSeq (t: Type) = isG typedefof<System.Collections.Generic.IEnumerable<_>> t
let isTuple (t: Type) = t.IsGenericType && t.GetGenericTypeDefinition().FullName.StartsWith "System.Tuple`"
let isUnit (t: Type) = t = typeof<unit>
let elem (t: Type) = t.GetGenericArguments()[0]
let gname (n: string) = if Char.IsLower n[0] then "T" + n.ToUpperInvariant() else n

let rec flat (t: Type) : Type list * Type =
    if isFunc t then
        let a = t.GetGenericArguments()
        let (args, r) = flat a[1]
        (a[0] :: args, r)
    else ([], t)

let rec mentionsAsync (t: Type) =
    isAsync t || (t.IsGenericType && t.GetGenericArguments() |> Array.exists mentionsAsync)

/// The type mentions an option of a generic parameter (`'k option`), which has no C# form: `TK?` is not nullable
/// when `TK` is a value type, so `None` and `Some default` could not be told apart.
let rec mentionsGenericOption (t: Type) =
    (isOpt t && (elem t).IsGenericParameter)
    || (t.IsGenericType && t.GetGenericArguments() |> Array.exists mentionsGenericOption)

let rec raw (t: Type) : string =
    if t = typeof<Void> then "void"
    elif t.IsGenericParameter then gname t.Name
    elif t = typeof<string> then "string"
    elif t = typeof<int> then "int"
    elif t = typeof<int64> then "long"
    elif t = typeof<bool> then "bool"
    elif t = typeof<char> then "char"
    elif t = typeof<obj> then "object"
    elif t.IsArray then raw (t.GetElementType()) + "[]"
    elif t.IsGenericType then
        let d = t.GetGenericTypeDefinition().FullName
        let d = d.Substring(0, d.IndexOf '`').Replace('+', '.')
        $"global::{d}<{commas (t.GetGenericArguments() |> Array.map raw)}>"
    else "global::" + t.FullName.Replace('+', '.')


let mutable counter = 0
let fresh () = counter <- counter + 1; $"v{counter}"

let isUnitResult (t: Type) = isResult t && isUnit (t.GetGenericArguments()[0])
let isValueLike (t: Type) = t.IsValueType || isTuple t
let rA (t: Type) = t.GetGenericArguments()[0]
let rB (t: Type) = t.GetGenericArguments()[1]

/// The C# type for `t`. `inb`: the value flows from the caller into Flap (a parameter), so a list is an
/// `IEnumerable`; otherwise (a return value) it is an `IReadOnlyList`. Function arguments flip the direction.
let rec pubD (inb: bool) (t: Type) : string =
    if isList t then
        let e = pubD inb (elem t)
        if inb then $"global::System.Collections.Generic.IEnumerable<{e}>" else $"global::System.Collections.Generic.IReadOnlyList<{e}>"
    elif isResult t then
        if isUnitResult t then pubD inb (rB t) + "?"
        else $"global::Flap.CSharp.Result<{pubD inb (rA t)}, {pubD inb (rB t)}>"
    elif isOpt t then
        // `genModule` checks for this first and names the function; this is the backstop.
        if (elem t).IsGenericParameter then failwithf "option of a generic parameter needs a hand-written twin: %O" t
        pubD inb (elem t) + "?"
    elif isTask t then $"global::System.Threading.Tasks.Task<{pubD inb (elem t)}>"
    elif isSeq t then $"global::System.Collections.Generic.IEnumerable<{pubD inb (elem t)}>"
    elif isTuple t then "(" + commas (t.GetGenericArguments() |> Array.map (pubD inb)) + ")"
    elif isFunc t then
        let (args, r) = flat t
        let args = args |> List.filter (isUnit >> not)
        let argText = args |> List.map (pubD (not inb))
        if isUnit r then
            if argText.IsEmpty then "global::System.Action" else $"global::System.Action<{commas argText}>"
        else $"global::System.Func<{commas (argText @ [ pubD inb r ])}>"
    else raw t

let rec needsConv (t: Type) = ((isTask t || isSeq t) && needsConv (elem t)) || isList t || isResult t || isOpt t || isTuple t || isFunc t

let rec toFs (t: Type) (e: string) : string = conv true t e
and fromFs (t: Type) (e: string) : string = conv false t e

/// `inb = true`: public value -> F# value. `inb = false`: F# value -> public value.
and conv (inb: bool) (t: Type) (e: string) : string =
    let lam (f: Type -> string -> string) (ty: Type) = let v = fresh () in $"{v} => {f ty v}"
    let same = conv inb
    if isList t then
        let et = elem t
        if inb then $"global::Flap.CSharp.Fs.ListFrom<{pubD true et}, {raw et}>({e}, {lam same et})"
        else $"global::Flap.CSharp.Fs.ListTo<{raw et}, {pubD false et}>({e}, {lam same et})"
    elif isResult t then
        let b = rB t
        if isUnitResult t then
            if inb then $"global::Flap.CSharp.Fs.UnitResultFrom<{pubD true b}, {raw b}>({e}, {lam same b})"
            else $"global::Flap.CSharp.Fs.UnitResultTo<{raw b}, {pubD false b}>({e}, {lam same b})"
        else
            let a = rA t
            if inb then $"global::Flap.CSharp.Fs.ResultFrom<{pubD true a}, {pubD true b}, {raw a}, {raw b}>({e}, {lam same a}, {lam same b})"
            else $"global::Flap.CSharp.Fs.ResultTo<{raw a}, {raw b}, {pubD false a}, {pubD false b}>({e}, {lam same a}, {lam same b})"
    elif isOpt t then
        let et = elem t
        let kind = if isValueLike et then "Val" else "Ref"
        if inb then $"global::Flap.CSharp.Fs.OptionFrom{kind}<{pubD true et}, {raw et}>({e}, {lam same et})"
        else $"global::Flap.CSharp.Fs.OptionTo{kind}<{raw et}, {pubD false et}>({e}, {lam same et})"
    elif isTask t then
        let et = elem t
        if not (needsConv et) then e
        elif inb then $"global::Flap.CSharp.Fs.TaskMap<{pubD true et}, {raw et}>({e}, {lam same et})"
        else $"global::Flap.CSharp.Fs.TaskMap<{raw et}, {pubD false et}>({e}, {lam same et})"
    elif isSeq t then
        // Both sides are `IEnumerable`: only the elements may need converting, lazily, as F# would.
        let et = elem t
        if not (needsConv et) then e
        elif inb then $"global::Flap.CSharp.Fs.SeqFrom<{pubD true et}, {raw et}>({e}, {lam same et})"
        else $"global::Flap.CSharp.Fs.SeqTo<{raw et}, {pubD false et}>({e}, {lam same et})"
    elif isTuple t then
        let parts = t.GetGenericArguments() |> Array.mapi (fun i a -> same a $"{e}.Item{i + 1}")
        if inb then $"global::System.Tuple.Create({commas parts})" else $"({commas parts})"
    elif isFunc t then
        // Arguments flow the other way to the result.
        let (args, r) = flat t
        let vars = args |> List.map (fun _ -> fresh ())
        if inb then
            // public Func -> F# function
            // A unit argument is not a parameter of the public delegate (see `pubD`), so it is not passed.
            let call =
                let given = List.zip args vars |> List.filter (fun (a, _) -> not (isUnit a)) |> List.map (fun (a, v) -> fromFs a v)
                $"{e}({commas given})"
            if args = [ typeof<unit> ] && isUnit r then
                $"global::Microsoft.FSharp.Core.FuncConvert.FromAction(() => {call})"
            elif args = [ typeof<unit> ] then
                $"global::Microsoft.FSharp.Core.FuncConvert.FromFunc<{raw r}>(() => {toFs r call})"
            elif isUnit r then
                $"global::Microsoft.FSharp.Core.FuncConvert.FromAction<{commas (args |> List.map raw)}>(({commas vars}) => {call})"
            else
                $"global::Microsoft.FSharp.Core.FuncConvert.FromFunc<{commas ((args |> List.map raw) @ [ raw r ])}>(({commas vars}) => {toFs r call})"
        else
            // F# function -> public Func
            // The F# function takes every argument; the public delegate leaves out the unit ones, which are `null`.
            let call =
                (e, List.zip args vars) ||> List.fold (fun acc (a, v) -> if isUnit a then $"{acc}.Invoke(null!)" else $"{acc}.Invoke({toFs a v})")
            let vars' = List.zip args vars |> List.filter (fun (a, _) -> not (isUnit a)) |> List.map snd
            $"(({commas vars'}) => {fromFs r call})"
    else e

/// The C# `where` clauses for the generic parameters of a method, from the IL constraints. F# `equality` and
/// `comparison` leave none in IL (the F# compiler checks them), so they need none in C# either; `not struct`,
/// `struct`, `new()` and type constraints do.
let whereClauses (m: MethodInfo) : string =
    if not m.IsGenericMethodDefinition then ""
    else
        [ for g in m.GetGenericArguments() do
            let a = g.GenericParameterAttributes
            let has (f: GenericParameterAttributes) = a.HasFlag f
            let isStruct = has GenericParameterAttributes.NotNullableValueTypeConstraint
            let parts =
                [ if isStruct then "struct"
                  elif has GenericParameterAttributes.ReferenceTypeConstraint then "class"
                  for c in g.GetGenericParameterConstraints() do
                      if not (isStruct && c = typeof<ValueType>) then raw c
                  if has GenericParameterAttributes.DefaultConstructorConstraint && not isStruct then "new()" ]
            if not parts.IsEmpty then $" where {gname g.Name} : {commas parts}" ]
        |> String.concat ""

// ---------------------------------------------------------------- names

let private keywords =
    set [ "short"; "long"; "default"; "params"; "string"; "object"; "event"; "base"; "ref"; "out"; "in"; "is"; "as"
          "class"; "namespace"; "lock"; "fixed"; "checked"; "char"; "int"; "bool"; "byte"; "decimal"; "delegate"
          "do"; "double"; "enum"; "explicit"; "extern"; "false"; "true"; "finally"; "float"; "for"; "foreach"; "goto"
          "if"; "implicit"; "interface"; "internal"; "new"; "null"; "operator"; "override"; "private"; "protected"
          "public"; "readonly"; "return"; "sbyte"; "sealed"; "sizeof"; "stackalloc"; "static"; "struct"; "switch"
          "this"; "throw"; "try"; "typeof"; "uint"; "ulong"; "unchecked"; "unsafe"; "ushort"; "using"; "virtual"
          "void"; "volatile"; "while"; "case"; "catch"; "const"; "continue"; "abstract"; "break"; "else"; "var"; "type"; "global" ]

let private ident (s: string) =
    let s = s.Replace("'", "")
    if keywords.Contains s then "@" + s else s

let private pascal (s: string) =
    let s = s.Replace("'", "")
    string (Char.ToUpperInvariant s[0]) + s.Substring 1

/// The names that appear more than once among the C# members of one class (by `(C# name, where it came from)`),
/// or that are the name of the class itself: C# would not compile either. Each clash, described.
let clashes (csClass: string) (members: (string * string) list) : string list =
    [ for (name, group) in members |> List.groupBy fst do
        if group.Length > 1 then
            let from = group |> List.map snd |> String.concat " and "
            $"{csClass}.{name}: {from} would both become {name}"
      for (name, from) in members do
          if name = csClass then $"{csClass}.{name}: {from} would have the name of its class" ]

// ---------------------------------------------------------------- F# signatures, for the API listing

let rec private fsType (t: Type) : string =
    let arg (x: Type) = let s = fsType x in if isFunc x || isTuple x then "(" + s + ")" else s
    if t = typeof<Void> || isUnit t then "unit"
    elif t.IsGenericParameter then "'" + t.Name.TrimStart('\'')
    elif t = typeof<string> then "string"
    elif t = typeof<int> then "int"
    elif t = typeof<int64> then "int64"
    elif t = typeof<bool> then "bool"
    elif t = typeof<char> then "char"
    elif t = typeof<double> then "float"
    elif t = typeof<obj> then "obj"
    elif isList t then arg (elem t) + " list"
    elif isOpt t then arg (elem t) + " option"
    elif isTuple t then String.Join(" * ", t.GetGenericArguments() |> Array.map arg)
    elif isFunc t then
        let (args, r) = flat t
        String.Join(" -> ", (args |> List.map arg) @ [ fsType r ])
    elif t.IsGenericType then
        let n = t.Name.Substring(0, t.Name.IndexOf '`')
        n + "<" + commas (t.GetGenericArguments() |> Array.map fsType) + ">"
    else t.Name

// ---------------------------------------------------------------- doc comments

let private xmlDocs = System.Collections.Generic.Dictionary<string, string>()

/// The XML documentation file of an assembly, read once.
let private xml (asm: Assembly) : string =
    match xmlDocs.TryGetValue asm.Location with
    | true, text -> text
    | _ ->
        let path = Path.ChangeExtension(asm.Location, ".xml")
        let text = if File.Exists path then File.ReadAllText path else failwithf "%s not found: build %s with documentation first" path (asm.GetName().Name)
        xmlDocs[asm.Location] <- text
        text

/// The member names of each mirrored module, by F# module name.
let private membersOf : Lazy<Map<string, Set<string>>> =
    lazy
        (let flags = BindingFlags.Public ||| BindingFlags.Static ||| BindingFlags.DeclaredOnly
         modules
         |> List.map (fun spec ->
             let t = ilType spec
             let names =
                 [ for m in t.GetMethods flags do
                     if not m.IsSpecialName then m.Name
                   for p in t.GetProperties flags do
                     p.Name ]
             spec.Fs, Set.ofList names)
         |> Map.ofList)

/// Every member name of the Flap modules: what a bare backticked name in a Flap doc comment may refer to.
let private flapMemberNames : Lazy<Set<string>> =
    lazy
        (modules
         |> List.filter (fun spec -> spec.Asm = flapAsm)
         |> List.map (fun spec -> membersOf.Value[spec.Fs])
         |> Set.unionMany)

/// The F# docs, as C# docs: backticked names become `<c>`, and the name of an F# function is the C# one
/// (`Command.middlewareTask` -> `MiddlewareTask`). `asm` is where the doc comes from and `own` the members of the
/// module it documents. A bare name is resolved among the Flap members in a Flap doc (as it always was), and among
/// `own` only in another assembly, whose many short names (`text`, `width`) are mostly parameters. `Module.name` is
/// resolved in that module; within Flap it stays `Name`, but across assemblies, or into another assembly, the C#
/// class is kept: `Theme.winter` in a Flap doc is `ConsoleTheme.Winter`.
let private csharpDoc (asm: Assembly) (own: Set<string>) (text: string) : string =
    Regex.Replace(text, "`([^`]+)`", fun m ->
        let inner = m.Groups[1].Value
        let r = Regex.Match(inner, @"^(?:([A-Z][A-Za-z]*)\.)?([a-z][A-Za-z0-9']*)$")
        let plain = "<c>" + inner + "</c>"
        if not r.Success then plain
        else
            let fn = r.Groups[2].Value
            if r.Groups[1].Success then
                match modules |> List.tryFind (fun spec -> spec.Fs = r.Groups[1].Value) with
                | Some spec when membersOf.Value[spec.Fs].Contains fn ->
                    if asm = flapAsm && spec.Asm = flapAsm then "<c>" + pascal fn + "</c>"
                    else "<c>" + spec.Cs + "." + pascal fn + "</c>"
                | _ -> plain
            else
                let known = if asm = flapAsm then flapMemberNames.Value else own
                if known.Contains fn then "<c>" + pascal fn + "</c>" else plain)

let private doc (asm: Assembly) (own: Set<string>) (prefix: string) (typeName: string) (name: string) : string list =
    let rx = Regex($"<member name=\"{prefix}:{Regex.Escape typeName}\\.{Regex.Escape name}(\\(|``|\"|\\.)[^>]*>\\s*<summary>(.*?)</summary>", RegexOptions.Singleline)
    let m = rx.Match (xml asm)
    if m.Success then
        let body = m.Groups[2].Value
        let body = Regex.Replace(body, "<see cref=\"[A-Z]:?([^\"]*)\" */>", "<c>$1</c>")
        let body = Regex.Replace(body, "<see cref=\"([^\"]*)\" */>", "<c>$1</c>")
        body.Trim().Split('\n')
        |> Array.map (fun l -> l.Trim())
        |> Array.filter ((<>) "")
        |> Array.map (csharpDoc asm own)
        |> List.ofArray
    else []

// ---------------------------------------------------------------- one module

let private headerFor (source: string) (text: string) =
    "// <auto-generated>\n"
    + $"// Generated by tools/Flap.CSharp.Gen from the F# API of {source}. Do not edit: change the F# code or the\n"
    + "// generator, then run `dotnet run --project tools/Flap.CSharp.Gen`.\n"
    + "// </auto-generated>\n"
    + "#nullable enable\n"
    + text

let private header (text: string) = headerFor "Flap" text

/// Whether `t` is one of the subject types of a module. A subject that is an open generic type (`Config<_>`) is any
/// instance of it, so `Config<'T>` is a receiver whatever its `'T`.
let private isSubject (subjects: Type list) (t: Type) =
    subjects |> List.exists (fun s -> t = s || (s.IsGenericTypeDefinition && t.IsGenericType && t.GetGenericTypeDefinition() = s))

/// Members with an option of a generic parameter that nobody has marked `handwritten` yet.
let private unresolved = ResizeArray<string>()

/// The C# class for one F# module, and its lines of the API listing.
let private genModule (spec: ModuleSpec) : string * string list =
    let fsName, csName, subjects = spec.Fs, spec.Cs, spec.Subjects
    let t = ilType spec
    let typePath = t.FullName.Replace('+', '.')
    let sb = StringBuilder()
    let listing = ResizeArray<string>()
    let flags = BindingFlags.Public ||| BindingFlags.Static ||| BindingFlags.DeclaredOnly
    let ms =
        t.GetMethods flags
        |> Array.filter (fun m -> not m.IsSpecialName && not (m.Name.Contains "@"))
        |> Array.sortBy (fun m -> m.Name)
    let ps = t.GetProperties flags |> Array.sortBy (fun p -> p.Name)
    // F# types carry no nullable annotations, so `string?` options do not line up with them.
    sb.AppendLine("#pragma warning disable CS8619").AppendLine().AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    sb.AppendLine($"/// <summary>C# twins of the F# <c>{fsName}</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the {fsName.ToLower()} last.</summary>") |> ignore
    sb.AppendLine($"public static partial class {csName}").AppendLine("{") |> ignore
    // Every C# member written, with the F# member it came from, for the clash check.
    let written = ResizeArray<string * string>()
    // `exclude`: the parameters of the member, whose names a doc comment uses for them, not for a function of the module.
    let docLines (exclude: Set<string>) prefix name =
        match doc spec.Asm (Set.difference membersOf.Value[spec.Fs] exclude) prefix typePath name with
        | [] -> [ $"/// <summary>C# twin of <c>{pascal name}</c>.</summary>" ]
        | ls -> ("/// <summary>" :: (ls |> List.map (fun l -> "/// " + l))) @ [ "/// </summary>" ]
    for p in ps do
        let line status = $"{fsName}.{p.Name} : {fsType p.PropertyType}  [{status}]"
        if mentionsAsync p.PropertyType then listing.Add(line "no C# twin: Async")
        else
            listing.Add(line $"{csName}.{pascal p.Name}")
            written.Add((pascal p.Name, $"{fsName}.{p.Name}"))
            for l in docLines Set.empty "P" p.Name do sb.AppendLine("    " + l) |> ignore
            let access = "global::" + typePath + "." + ident p.Name
            let body = fromFs p.PropertyType access
            if p.CanWrite && not (isNull (p.GetSetMethod())) then
                // A `let mutable` in the module: C# can set it too.
                let set = toFs p.PropertyType "value"
                sb.AppendLine($"    public static {pubD false p.PropertyType} {pascal p.Name}").AppendLine("    {") |> ignore
                sb.AppendLine($"        get => {body};").AppendLine($"        set => {access} = {set};").AppendLine("    }").AppendLine() |> ignore
            else
                sb.AppendLine($"    public static {pubD false p.PropertyType} {pascal p.Name} => {body};").AppendLine() |> ignore
    for m in ms do
        let pars = m.GetParameters()
        let signature = String.Join(" -> ", (if pars.Length = 0 then [ "unit" ] else [] ) @ [ for p in pars -> (let s = fsType p.ParameterType in if isFunc p.ParameterType || isTuple p.ParameterType then "(" + s + ")" else s) ] @ [ fsType m.ReturnType ])
        let line status = $"{fsName}.{m.Name} : {signature}  [{status}]"
        if handwritten.Contains($"{fsName}.{m.Name}") then listing.Add(line $"hand-written: {csName}.{pascal m.Name}")
        elif mentionsAsync m.ReturnType || pars |> Array.exists (fun p -> mentionsAsync p.ParameterType) then
            listing.Add(line "no C# twin: Async")
        elif mentionsGenericOption m.ReturnType || pars |> Array.exists (fun p -> mentionsGenericOption p.ParameterType) then
            // Collected, so one run names them all; `generate` fails with the list.
            unresolved.Add($"{fsName}.{m.Name} ({spec.Asm.GetName().Name}): {signature}")
            listing.Add(line "unresolved")
        elif (pars |> Array.exists (fun p -> not (isUnit p.ParameterType) && (pubD true p.ParameterType).Contains "Microsoft.FSharp")
              || (pubD false m.ReturnType).Contains "Microsoft.FSharp") then
            // `PromptMachine<unit, bool>`, a generic argument that is an F# list: no C# form, whatever the conversion.
            listing.Add(line "no C# twin: an F# type in the signature")
        else
            counter <- 0
            listing.Add(line $"{csName}.{pascal m.Name}")
            written.Add((pascal m.Name, $"{fsName}.{m.Name}"))
            let gen = if m.IsGenericMethodDefinition then "<" + commas (m.GetGenericArguments() |> Array.map (fun a -> gname a.Name)) + ">" else ""
            // The receiver is the parameter of the subject type: the last one in Flap, whose functions all take it last,
            // and the one parameter of that type, wherever it is, in a Flap.Console function (`Table.render table width`).
            let recv =
                if spec.Asm = flapAsm then (if pars.Length > 0 && isSubject subjects pars[pars.Length - 1].ParameterType then pars.Length - 1 else -1)
                else
                    // Where the subject type is given twice (`daysBetween a b`, `withBasic basic theme`) no one of them
                    // is "the" receiver: the function stays a plain static method and the caller says which is which.
                    match pars |> Array.filter (fun p -> isSubject subjects p.ParameterType) with
                    | [| _ |] -> pars |> Array.findIndexBack (fun p -> isSubject subjects p.ParameterType)
                    | _ -> -1
            let isExt = recv >= 0
            // A `unit` parameter (`noResize handler ()`) is not one in C#: it is left out, and `null` is passed.
            let visible = pars |> Array.mapi (fun i p -> i, p) |> Array.filter (fun (_, p) -> not (isUnit p.ParameterType))
            let plist =
                visible
                |> Array.map (fun (i, p) ->
                    let thisKw = if isExt && i = recv then "this " else ""
                    $"{thisKw}{pubD true p.ParameterType} {ident p.Name}")
            // C# wants `this` first: move the receiver to the front.
            let recvAt = visible |> Array.tryFindIndex (fun (i, _) -> i = recv) |> Option.defaultValue -1
            let plist = if recvAt >= 0 then Array.concat [ [| plist[recvAt] |]; plist[.. recvAt - 1]; plist[recvAt + 1 ..] ] else plist
            let argExprs = pars |> Array.map (fun p -> if isUnit p.ParameterType then "null!" else toFs p.ParameterType (ident p.Name))
            let call = $"global::{typePath}.{ident m.Name}{gen}({commas argExprs})"
            for l in docLines (pars |> Array.map (fun p -> p.Name) |> Set.ofArray) "M" m.Name do sb.AppendLine("    " + l) |> ignore
            let ret = pubD false m.ReturnType
            let decl = $"    public static {ret} {pascal m.Name}{gen}({commas plist}){whereClauses m}"
            if m.ReturnType = typeof<Void> then
                sb.AppendLine(decl).AppendLine("    {").AppendLine($"        {call};").AppendLine("    }").AppendLine() |> ignore
            elif needsConv m.ReturnType then
                let conv = fromFs m.ReturnType "result"
                sb.AppendLine(decl).AppendLine("    {").AppendLine($"        var result = {call};").AppendLine($"        return {conv};").AppendLine("    }").AppendLine() |> ignore
            else
                sb.AppendLine($"{decl} =>").AppendLine($"        {call};").AppendLine() |> ignore
    sb.AppendLine("}") |> ignore
    match clashes csName (List.ofSeq written) with
    | [] -> ()
    | found -> failwith ("C# names clash, so the generated C# would not compile; rename one or list it in `handwritten`:\n  " + String.Join("\n  ", found))
    (headerFor (spec.Asm.GetName().Name) (sb.ToString()), List.ofSeq listing)

// ---------------------------------------------------------------- ParseError, for C# callers

/// `ParseError` is a union of 24 cases whose fields differ. C# gets a `ParseErrorKind` to switch on, and one
/// accessor per kind of field (`Argument`, `Value`, `Reason`, ...) that gives `null` when the case has none, so a
/// caller never matches on the union. Both are written from the union's cases, so they follow the F# type.
let private parseErrorFiles () : (string * string) list =
    // The names invented for lambdas must not depend on which module was generated last.
    counter <- 0
    let cases = Microsoft.FSharp.Reflection.FSharpType.GetUnionCases typeof<Flap.ParseError>
    let nested (c: Microsoft.FSharp.Reflection.UnionCaseInfo) = "global::Flap.ParseError." + c.Name
    let fieldOf (names: string list) (c: Microsoft.FSharp.Reflection.UnionCaseInfo) =
        c.GetFields() |> Array.tryFind (fun f -> List.contains f.Name names)

    let kinds = StringBuilder()
    kinds.AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    kinds.AppendLine("/// <summary>Why parsing did not produce matches: the case of the F# <c>ParseError</c>. Help and version are here too (exit code 0).</summary>") |> ignore
    kinds.AppendLine("public enum ParseErrorKind").AppendLine("{") |> ignore
    for c in cases do
        kinds.AppendLine($"    /// <summary>The <c>{c.Name}</c> case of <c>ParseError</c>.</summary>").AppendLine($"    {c.Name},") |> ignore
    kinds.AppendLine("}") |> ignore

    let sb = StringBuilder()
    sb.AppendLine("#pragma warning disable CS8619").AppendLine().AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    sb.AppendLine("public static partial class FlapParseError").AppendLine("{") |> ignore
    // Which case this is.
    sb.AppendLine("    /// <summary>Which case this error is.</summary>") |> ignore
    sb.AppendLine("    public static ParseErrorKind Kind(this global::Flap.ParseError e) => e switch").AppendLine("    {") |> ignore
    for c in cases do
        sb.AppendLine($"        {nested c} => ParseErrorKind.{c.Name},") |> ignore
    sb.AppendLine("        _ => throw new global::System.ArgumentOutOfRangeException(nameof(e), \"Unknown ParseError case\"),").AppendLine("    };").AppendLine() |> ignore
    // One accessor per kind of field.
    let accessor (name: string) (summary: string) (fields: string list) =
        let arms =
            [ for c in cases do
                match fieldOf fields c with
                | Some f ->
                    let value = fromFs f.PropertyType ("c." + f.Name)
                    $"        {nested c} c => {value},"
                | None -> () ]
        sb.AppendLine($"    /// <summary>{summary} <c>null</c> when this case has none.</summary>") |> ignore
        sb.AppendLine($"    public static string? {name}(this global::Flap.ParseError e) => e switch").AppendLine("    {") |> ignore
        for a in arms do sb.AppendLine a |> ignore
        sb.AppendLine("        _ => null,").AppendLine("    };").AppendLine() |> ignore
    accessor "Argument" "The argument, subcommand or group the error is about." [ "arg"; "name"; "group" ]
    accessor "Value" "The value that was given." [ "value" ]
    accessor "Reason" "Why the value or file was refused." [ "reason" ]
    accessor "Related" "The other argument involved: the one in conflict, or the one that is required." [ "other"; "required" ]
    accessor "Suggestion" "What was probably meant." [ "suggestion" ]
    accessor "Tip" "A second line of advice." [ "tip" ]
    // The lists.
    let missing = cases |> Array.find (fun c -> c.Name = "MissingRequired")
    let missingField = (fieldOf [ "args" ] missing).Value
    sb.AppendLine("    /// <summary>The arguments the error is about: all the missing ones for <c>MissingRequired</c>, else <c>Argument</c> (if any).</summary>") |> ignore
    sb.AppendLine("    public static global::System.Collections.Generic.IReadOnlyList<string> Arguments(this global::Flap.ParseError e) => e switch").AppendLine("    {") |> ignore
    let missingValue = fromFs missingField.PropertyType ("c." + missingField.Name)
    sb.AppendLine($"        {nested missing} c => {missingValue},") |> ignore
    sb.AppendLine("        _ => e.Argument() is { } a ? new[] { a } : global::System.Array.Empty<string>(),").AppendLine("    };").AppendLine() |> ignore
    let candidates =
        [ for c in cases do
            match fieldOf [ "candidates" ] c with
            | Some f ->
                let value = fromFs f.PropertyType ("c." + f.Name)
                $"        {nested c} c => {value},"
            | None -> () ]
    sb.AppendLine("    /// <summary>The full spellings an abbreviation could mean (<c>AmbiguousArgument</c>, <c>AmbiguousSubcommand</c>); empty otherwise.</summary>") |> ignore
    sb.AppendLine("    public static global::System.Collections.Generic.IReadOnlyList<string> Candidates(this global::Flap.ParseError e) => e switch").AppendLine("    {") |> ignore
    for a in candidates do sb.AppendLine a |> ignore
    sb.AppendLine("        _ => global::System.Array.Empty<string>(),").AppendLine("    };") |> ignore
    sb.AppendLine("}") |> ignore
    [ "Generated/ParseErrorKind.cs", header (kinds.ToString())
      "Generated/FlapParseError.Fields.cs", header (sb.ToString()) ]

/// `Matches.valueSource` gives an F# union in an option. C# gets `ValueSourceKind` (the cases, with the union's tag
/// as the value, so a cast is the conversion) and `Matches.Source` / `SourceOrigin`, written from the cases.
let private valueSourceFiles () : (string * string) list =
    let cases = Microsoft.FSharp.Reflection.FSharpType.GetUnionCases typeof<Flap.ValueSource>
    let kinds = StringBuilder()
    kinds.AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    kinds.AppendLine("/// <summary>Where the value of an arg came from: the case of the F# <c>ValueSource</c>.</summary>") |> ignore
    kinds.AppendLine("public enum ValueSourceKind").AppendLine("{") |> ignore
    for c in cases do
        kinds.AppendLine($"    /// <summary>The <c>{c.Name}</c> case of <c>ValueSource</c>.</summary>").AppendLine($"    {c.Name} = {c.Tag},") |> ignore
    kinds.AppendLine("}") |> ignore
    let withOrigin = cases |> Array.find (fun c -> c.GetFields() |> Array.exists (fun f -> f.Name = "origin"))
    let sb = StringBuilder()
    sb.AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    sb.AppendLine("public static partial class FlapMatches").AppendLine("{") |> ignore
    sb.AppendLine("    /// <summary>Where the value of arg <paramref name=\"id\"/> came from: the command line, the environment, config or its default. <c>null</c> when it has no value.</summary>") |> ignore
    sb.AppendLine("    public static ValueSourceKind? Source(this global::Flap.Matches m, string id)").AppendLine("    {") |> ignore
    sb.AppendLine("        var source = m.ValueSource(id);").AppendLine("        return source is null ? null : (ValueSourceKind)source.Tag;").AppendLine("    }").AppendLine() |> ignore
    sb.AppendLine($"    /// <summary>Where the config value of arg <paramref name=\"id\"/> was loaded from, such as a file path. <c>null</c> unless its source is <c>{withOrigin.Name}</c>.</summary>") |> ignore
    sb.AppendLine("    public static string? SourceOrigin(this global::Flap.Matches m, string id) =>") |> ignore
    sb.AppendLine($"        m.ValueSource(id) is global::Flap.ValueSource.{withOrigin.Name} c ? c.origin : null;") |> ignore
    sb.AppendLine("}") |> ignore
    // The same for a handler: `Context.get` and `Context.flag` use the nearest command in the chain that has a value
    // (or a default) for the arg, so a global arg set on the root is found from a subcommand. So does this.
    let ctx = StringBuilder()
    ctx.AppendLine("namespace Flap.CSharp;").AppendLine() |> ignore
    ctx.AppendLine("public static partial class FlapContext").AppendLine("{") |> ignore
    ctx.AppendLine("    // The matches of the nearest command that has a value (or a default) for the arg: what `Context.get` reads.") |> ignore
    ctx.AppendLine("    private static global::Flap.Matches? Owner(global::Flap.Context ctx, string id)").AppendLine("    {") |> ignore
    ctx.AppendLine("        foreach (var m in ctx.Chain)").AppendLine("        {") |> ignore
    ctx.AppendLine("            if (m.Contains(id))").AppendLine("            {").AppendLine("                return m;").AppendLine("            }") |> ignore
    ctx.AppendLine("        }").AppendLine().AppendLine("        return null;").AppendLine("    }").AppendLine() |> ignore
    ctx.AppendLine("    /// <summary>Where the value of arg <paramref name=\"id\"/> came from, on the nearest command that has one: the command line, the environment, config or its default. <c>null</c> when no command has a value for it.</summary>") |> ignore
    ctx.AppendLine("    public static ValueSourceKind? Source(this global::Flap.Context ctx, string id) => Owner(ctx, id)?.Source(id);").AppendLine() |> ignore
    ctx.AppendLine($"    /// <summary>Where the config value of arg <paramref name=\"id\"/> was loaded from, such as a file path. <c>null</c> unless its source is <c>{withOrigin.Name}</c>.</summary>") |> ignore
    ctx.AppendLine("    public static string? SourceOrigin(this global::Flap.Context ctx, string id) => Owner(ctx, id)?.SourceOrigin(id);").AppendLine() |> ignore
    ctx.AppendLine("    /// <summary>What was typed for arg <paramref name=\"id\"/> on the command line, on any command in the chain, in command line order: one list of values per appearance. Empty for a value from the environment, config or a default, and when nothing was typed.</summary>") |> ignore
    ctx.AppendLine("    public static global::System.Collections.Generic.IReadOnlyList<global::System.Collections.Generic.IReadOnlyList<string>> Occurrences(this global::Flap.Context ctx, string id)").AppendLine("    {") |> ignore
    ctx.AppendLine("        // What was typed is recorded where it was typed, which is not always the command that holds the value: a global").AppendLine("        // arg typed before the subcommand is on the root. So collect the appearances of the whole chain, by position.") |> ignore
    ctx.AppendLine("        var found = new global::System.Collections.Generic.List<(int Position, global::System.Collections.Generic.IReadOnlyList<string> Values)>();") |> ignore
    ctx.AppendLine("        foreach (var m in ctx.Chain)").AppendLine("        {") |> ignore
    ctx.AppendLine("            foreach (var o in m.OccurrenceList(id))").AppendLine("            {") |> ignore
    ctx.AppendLine("                found.Add((o.Position, o.Values));").AppendLine("            }") |> ignore
    ctx.AppendLine("        }").AppendLine() |> ignore
    ctx.AppendLine("        found.Sort((a, b) => a.Position.CompareTo(b.Position));").AppendLine("        return found.ConvertAll(f => f.Values);").AppendLine("    }") |> ignore
    ctx.AppendLine("}") |> ignore
    [ "Generated/ValueSourceKind.cs", header (kinds.ToString())
      "Generated/FlapMatches.Sources.cs", header (sb.ToString())
      "Generated/FlapContext.Sources.cs", header (ctx.ToString()) ]

let private generate () : (string * string) list =
    // Two modules with one C# class would be merged into one partial class and written to one file.
    for (cs, specs) in modules |> List.groupBy (fun m -> m.Cs) do
        if specs.Length > 1 then
            failwith $"""C# class {cs} is used by more than one module: {String.Join(" and ", specs |> List.map (fun m -> m.Ns + "." + m.Fs))}"""
    let results = [ for spec in modules -> spec, genModule spec ]
    if unresolved.Count > 0 then
        failwith (
            $"{unresolved.Count} members take or give an option of a generic parameter, which has no C# form. For each, add its name to `handwritten` in Generator.fs and write its twin in a *.Extras.cs file:\n  "
            + String.Join("\n  ", unresolved))
    let classes = [ for (spec, (src, _)) in results -> $"Generated/{spec.Cs}.cs", src ]
    // One listing per assembly that has modules.
    let listings =
        results
        |> List.groupBy (fun (spec, _) -> spec.Listing)
        |> List.map (fun (path, group) ->
            let assemblyName = (fst group.Head).Asm.GetName().Name
            let text =
                (if assemblyName = "Flap" then "# The public functions of the F# modules mirrored by Flap.CSharp, and what became of each.\n"
                 else $"# The public functions of the F# modules of {assemblyName} mirrored by Flap.CSharp, and what became of each.\n")
                + "# Generated by tools/Flap.CSharp.Gen; do not edit. A diff here is a change to the F# API.\n"
                + String.Join("", [ for (spec, (_, lines)) in group -> "\n# " + spec.Fs + "\n" + String.Join("\n", lines) + "\n" ])
            path, text)
    classes @ parseErrorFiles () @ valueSourceFiles () @ listings

let private cached : Lazy<(string * string) list> = lazy (generate ())

/// The files to write, as `(path relative to src/Flap.CSharp, text)`. Computed once (the generator keeps a counter
/// for the names it invents, so it must not run concurrently).
let files () : (string * string) list = cached.Value
