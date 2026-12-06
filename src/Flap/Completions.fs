namespace Flap

module Completions =

    open CompletionModel

    // ---------------------------------------------------------------------------------------------
    // Quoting
    // ---------------------------------------------------------------------------------------------

    /// POSIX single-quoted word (bash/zsh).
    let private sq (s: string) = "'" + s.Replace("'", "'\\''") + "'"

    /// PowerShell single-quoted string.
    let private psq (s: string) = "'" + s.Replace("'", "''") + "'"

    /// fish single-quoted string.
    let private fsq (s: string) = "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'"

    /// Collapse help text to a single line (shells treat each output line as a separate candidate).
    let private oneLine (s: string) = s.Replace("\r", "").Replace("\n", " ").Trim()

    /// fish double-quoted string.
    let private fdq (s: string) =
        "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("$", "\\$") + "\""

    // ---------------------------------------------------------------------------------------------
    // bash / zsh (shared structure: walk words, track subcommand context, positional count and
    // whether the word being completed is the value of an option)
    // ---------------------------------------------------------------------------------------------

    let private posCond (var: string) (s: Slot) =
        match s.Last with
        | Some l when l = s.First -> "(( " + var + " == " + string s.First + " ))"
        | Some l -> "(( " + var + " >= " + string s.First + " && " + var + " <= " + string l + " ))"
        | None -> "(( " + var + " >= " + string s.First + " ))"

    /// A candidate's description as one line, or None when it has none.
    let private descOf (c: Candidate) : string option =
        match c.Help with
        | Some h when oneLine h <> "" -> Some(oneLine h)
        | _ -> None

    /// Whether any value in the tree has a description: only then do the scripts carry description code, so
    /// a command without descriptions generates the same script as before.
    let private anyDescribed (m: Messages) (cmd: Command) =
        all m cmd |> List.exists (fun c -> c.Args |> List.exists (fun a -> described (specOf a |> Option.map (fun s -> s.Values) |> Option.defaultValue [])))

    /// Whether any arg in the tree filters paths by extension: only then do the scripts carry extension code,
    /// so a command without `FileWithExt` generates the same script as before.
    let private anyExts (m: Messages) (cmd: Command) =
        all m cmd |> List.exists (fun c -> c.Args |> List.exists (fun a -> not (extsOf a).IsEmpty))

    /// Whether any arg in the tree has a directive: only then do the scripts carry directive code.
    let private anyDir (m: Messages) (cmd: Command) =
        all m cmd |> List.exists (fun c -> c.Args |> List.exists (fun a -> a.Directive <> Directive.none))

    /// `zsh` also sets `vdesc`, the display strings (`value -- description`) for `compadd -d`.
    let private shSpec (zsh: bool) (s: ValueSpec) =
        let dirPart = if s.Dir = Directive.none then [] else [ "dir=" + dirLetters s.Dir ]
        if s.Dynamic then String.concat "; " ("dyn=1" :: dirPart) else
        (if s.Values.IsEmpty then [] else [ "vals=(" + (s.Values |> List.map (fun c -> sq c.Value) |> String.concat " ") + ")" ])
        @ (if zsh && described s.Values then
               [ "vdesc=("
                 + (s.Values
                    |> List.map (fun c -> sq (c.Value + (descOf c |> Option.map (fun d -> " -- " + d) |> Option.defaultValue "")))
                    |> String.concat " ")
                 + ")" ]
           else
               [])
        @ (match s.Path with
           | Some p -> [ "hint=" + string p ]
           | None -> [])
        @ (if s.Exts.IsEmpty then [] else [ "exts=(" + (s.Exts |> List.map sq |> String.concat " ") + ")" ])
        @ dirPart
        |> String.concat "; "

    /// True when any arg in the tree has a runtime completer (otherwise scripts stay fully static).
    let private hasDynamic (m: Messages) (cmd: Command) =
        all m cmd |> List.exists (fun c -> c.Args |> List.exists (fun a -> a.Completer.IsSome))

    let private casePat (id: string) (names: string list) =
        names |> List.map (fun n -> sq (id + "," + n)) |> String.concat "|"

    /// The word-walking loop and value/positional dispatch shared by bash and zsh.
    let private shBody (zsh: bool) (indent: string) (ctxs: Ctx list) (loopHead: string) : string list =
        let i = indent
        let transitions =
            ctxs
            |> List.collect (fun c ->
                transitionsOf c
                |> List.map (fun (w, child) -> i + "        " + sq (c.CtxId + "," + w) + ") cmd=" + sq child + "; pos=0; continue ;;"))
        let skips =
            ctxs
            |> List.collect (fun c ->
                valueOptions c
                |> List.map (fun a -> i + "        " + casePat c.CtxId (optNames a) + ") skip=1; lastopt=\"$w\"; continue ;;"))
        let values =
            ctxs
            |> List.collect (fun c ->
                optionSpecs c |> List.map (fun (ns, s) -> i + "        " + casePat c.CtxId ns + ") " + shSpec zsh s + " ;;"))
        let positional (c: Ctx) =
            match slots c with
            | [] -> []
            | ss ->
                [ i + "            if [[ \"$cur\" != -* ]]; then" ]
                @ (ss |> List.map (fun s -> i + "                if " + posCond "pos" s + "; then " + shSpec zsh s.Spec + "; fi"))
                @ [ i + "            fi" ]
        let cases =
            ctxs
            |> List.collect (fun c ->
                [ i + "        " + sq c.CtxId + ")"
                  i + "            opts=(" + (flagsOf c |> List.map sq |> String.concat " ") + ")"
                  i + "            subs=(" + (subNames c.Cmd |> List.map sq |> String.concat " ") + ")" ]
                @ positional c
                @ [ i + "            ;;" ])
        [ i + loopHead
          i + "        if [[ \"$w\" == \"=\" && -n \"$lastopt\" ]]; then skip=1; continue; fi"
          i + "        if (( skip )); then skip=0; lastopt=\"\"; continue; fi"
          i + "        case \"$cmd,$w\" in" ]
        @ transitions
        @ [ i + "        esac"; i + "        case \"$cmd,$w\" in" ]
        @ skips
        @ [ i + "        esac"
            i + "        [[ \"$w\" == -* ]] || pos=$((pos+1))"
            i + "    done" ]
        @ [ i + "    if (( skip )); then"; i + "        case \"$cmd,$lastopt\" in" ]
        @ values
        @ [ i + "        esac"; i + "    else"; i + "        case \"$cmd\" in" ]
        @ cases
        @ [ i + "        esac"; i + "    fi" ]

    let private bash (m: Messages) (cmd: Command) =
        let f = "_" + ident cmd.Name
        String.concat
            "\n"
            ([ f + "() {"
               "    local cur=\"${COMP_WORDS[COMP_CWORD]}\" cmd=" + sq (ident cmd.Name) + " w i pos=0 skip=0 dyn=0 lastopt=\"\" hint=\"\""
               "    local -a opts=() subs=() vals=()" + (if anyExts m cmd then " exts=()" else "")
               "    COMPREPLY=()" ]
             @ (if anyDir m cmd then [ "    local dir=\"\"" ] else [])
             @ shBody false "" (all m cmd) "    for ((i=1; i<COMP_CWORD; i++)); do\n        w=\"${COMP_WORDS[i]}\""
             @ [ "    # `--opt=` is split into `--opt` `=` by COMP_WORDBREAKS"
                 "    if (( skip )) && [[ \"$cur\" == \"=\" ]]; then cur=\"\"; fi" ]
             @ (if anyDir m cmd then
                    [ "    if (( dyn || skip || ${#vals[@]} )) || [[ -n \"$hint\" ]]; then"
                      "      if [[ \"$dir\" == *n* ]]; then compopt -o nospace 2>/dev/null; fi"
                      "      if [[ \"$dir\" == *f* ]]; then compopt +o default +o bashdefault 2>/dev/null; fi"
                      "      if [[ \"$dir\" == *o* ]]; then compopt -o nosort 2>/dev/null; fi"
                      "    fi" ]
                else
                    [])
             @ (if hasDynamic m cmd then
                    [
                 "    if (( dyn )); then"
                 "        # runtime completer: ask the program (it re-walks the words itself)"
                 "        local line"
                 "        while IFS= read -r line; do"
                 "            [[ -n \"$line\" ]] && COMPREPLY+=( \"$(printf '%q' \"${line%%$'\\t'*}\")\" )"
                 "        done < <(" + Complete.envVarName cmd + "=bash \"${COMP_WORDS[0]}\" \"${COMP_WORDS[@]:1:COMP_CWORD}\" 2>/dev/null)"
                 "        return 0"
                 "    fi"
                    ]
                else
                    [])
             @ [
                 "    if (( skip || ${#vals[@]} )) || [[ -n \"$hint\" ]]; then"
                 "        for w in \"${vals[@]}\"; do"
                 "            [[ \"$w\" == \"$cur\"* ]] && COMPREPLY+=( \"$(printf '%q' \"$w\")\" )"
                 "        done"
                 "        if (( ! skip )); then"
                 "            for w in \"${subs[@]}\"; do [[ \"$w\" == \"$cur\"* ]] && COMPREPLY+=( \"$w\" ); done"
                 "        fi"
                 "        local IFS=$'\\n'"
                 "        case \"$hint\" in"
                 if anyExts m cmd then
                     "            f) compopt -o filenames 2>/dev/null\n               if (( ${#exts[@]} )); then\n                   local f e\n                   for f in $(compgen -f -- \"$cur\"); do\n                       if [[ -d \"$f\" ]]; then COMPREPLY+=( \"$f\" ); else for e in \"${exts[@]}\"; do [[ \"$f\" == *.\"$e\" ]] && { COMPREPLY+=( \"$f\" ); break; }; done; fi\n                   done\n               else COMPREPLY+=( $(compgen -f -- \"$cur\") ); fi ;;"
                 else
                     "            f) compopt -o filenames 2>/dev/null; COMPREPLY+=( $(compgen -f -- \"$cur\") ) ;;"
                 "            d) compopt -o filenames 2>/dev/null; COMPREPLY+=( $(compgen -d -- \"$cur\") ) ;;"
                 "        esac"
                 "        return 0"
                 "    fi"
                 "    COMPREPLY=( $(compgen -W \"${opts[*]} ${subs[*]}\" -- \"$cur\") )"
                 "}"
                 "complete -F " + f + " -o bashdefault -o default " + cmd.Name
                 "" ])

    let private zsh (m: Messages) (cmd: Command) =
        let f = "_" + ident cmd.Name
        String.concat
            "\n"
            ([ "#compdef " + cmd.Name
               f + "() {"
               "    local cur=\"${words[CURRENT]}\" cmd=" + sq (ident cmd.Name) + " w pos=0 skip=0 dyn=0 lastopt=\"\" hint=\"\""
               "    local -a opts subs vals" + (if anyDescribed m cmd then " vdesc" else "") + (if anyExts m cmd then " exts" else "") + (if anyDir m cmd then " cadd" else "") ]
             @ (if anyDir m cmd then [ "    local dir=\"\"" ] else [])
             @ shBody true "" (all m cmd) "    for w in \"${(@)words[2,CURRENT-1]}\"; do"
             @ [ "    if (( ! skip )) && [[ \"$cur\" == --*=* ]]; then"
                 "        lastopt=\"${cur%%=*}\"; skip=1; vals=(); " + (if anyDescribed m cmd then "vdesc=(); " else "") + (if anyExts m cmd then "exts=(); " else "") + (if anyDir m cmd then "dir=\"\"; " else "") + "hint=\"\"; dyn=0"
                 "        compset -P '*='"
                 "        case \"$cmd,$lastopt\" in" ]
             @ (all m cmd
                |> List.collect (fun c ->
                    optionSpecs c |> List.map (fun (ns, s) -> "            " + casePat c.CtxId ns + ") " + shSpec true s + " ;;")))
             @ [ "        esac"
                 "    fi" ]
             @ (if anyDir m cmd then
                    [ "    if [[ \"$dir\" == *n* ]]; then cadd+=( -S '' ); fi"
                      "    if [[ \"$dir\" == *o* ]]; then cadd+=( -V values ); fi" ]
                else
                    [])
             @ (if hasDynamic m cmd then
                    [
                 "    if (( dyn )); then"
                 "        # runtime completer: ask the program (it re-walks the words itself)"
                 "        local -a dv dd; local l"
                 "        for l in \"${(@f)$(" + Complete.envVarName cmd + "=zsh \"${words[1]}\" \"${(@)words[2,CURRENT]}\" 2>/dev/null)}\"; do"
                 "            [[ -n \"$l\" ]] || continue"
                 "            dv+=( \"${l%%$'\\t'*}\" )"
                 "            dd+=( \"${l%%$'\\t'*}${${l#*$'\\t'}:+ -- ${l#*$'\\t'}}\" )"
                 "        done"
                 (if anyDir m cmd then "        (( ${#dv} )) && compadd \"${cadd[@]}\" -d dd -- \"${dv[@]}\"" else "        (( ${#dv} )) && compadd -d dd -- \"${dv[@]}\"")
                 "        return 0"
                 "    fi"
                    ]
                else
                    [])
             @ [ "    if (( skip || ${#vals} )) || [[ -n \"$hint\" ]]; then"
                 (if anyDescribed m cmd then
                      (if anyDir m cmd then
                           "        if (( ${#vdesc} )); then compadd \"${cadd[@]}\" -d vdesc -- \"${vals[@]}\"; elif (( ${#vals} )); then compadd \"${cadd[@]}\" -- \"${vals[@]}\"; fi"
                       else
                           "        if (( ${#vdesc} )); then compadd -d vdesc -- \"${vals[@]}\"; elif (( ${#vals} )); then compadd -- \"${vals[@]}\"; fi")
                  else
                      (if anyDir m cmd then "        (( ${#vals} )) && compadd \"${cadd[@]}\" -- \"${vals[@]}\"" else "        (( ${#vals} )) && compadd -- \"${vals[@]}\""))
                 "        (( skip || ! ${#subs} )) || compadd -- \"${subs[@]}\""
                 "        case \"$hint\" in"
                 (if anyExts m cmd then
                      "            f) if (( ${#exts} )); then _files -g \"*.(${(j:|:)exts})\"; else _files; fi ;;"
                  else
                      "            f) _files ;;")
                 "            d) _files -/ ;;"
                 "        esac"
                 "        return 0"
                 "    fi"
                 "    compadd -- \"${opts[@]}\" \"${subs[@]}\""
                 "}"
                 "compdef " + f + " " + cmd.Name
                 "" ])

    // ---------------------------------------------------------------------------------------------
    // fish
    // ---------------------------------------------------------------------------------------------

    let private fish (m: Messages) (cmd: Command) =
        let ctxs = all m cmd
        let fn = "__" + ident cmd.Name + "_flap_ctx"
        let complete = "complete -c " + cmd.Name
        let cond (args: string) = " -n " + fsq (fn + " " + args)
        let valuesArg (vs: Candidate list) =
            if described vs then
                // `value<TAB>description` lines: fish shows the description next to the value
                " -a "
                + fsq (
                    "(printf \"%s\\t%s\\n\" "
                    + (vs |> List.map (fun c -> fdq c.Value + " " + fdq (defaultArg (descOf c) "")) |> String.concat " ")
                    + ")"
                )
            else
                " -a " + fsq ("(printf \"%s\\n\" " + (vs |> List.map (fun c -> fdq c.Value) |> String.concat " ") + ")")
        let dirs = " -a " + fsq "(__fish_complete_directories (commandline -ct))"
        let extFn = "__" + ident cmd.Name + "_flap_ext"
        let extArgFor (exts: string list) = " -a " + fsq ("(" + extFn + " " + (exts |> List.map fsq |> String.concat " ") + ")")
        let keep (sp: ValueSpec option) = match sp with Some { Dir = { KeepOrder = true } } -> " -k" | _ -> ""
        let dynFn = "__" + ident cmd.Name + "_flap_dyn"
        let dynArg = " -a " + fsq ("(" + dynFn + ")")
        let desc (h: string option) =
            match h with
            | Some h when oneLine h <> "" -> " -d " + fsq (oneLine h)
            | _ -> ""
        let dynHelper =
            if hasDynamic m cmd then
                [ "function " + dynFn
                  "    set -l toks (commandline -opc)"
                  "    set -l prog $toks[1]"
                  "    set -e toks[1]"
                  "    env " + Complete.envVarName cmd + "=fish $prog $toks (commandline -ct) 2>/dev/null"
                  "end" ]
            else
                []
        let extHelper =
            if anyExts m cmd then
                [ "function " + extFn
                  "    set -l re (string join '|' (string escape --style=regex -- $argv))"
                  "    set -l tok (string replace -r -- '^--[^=]*=' '' (commandline -ct))"
                  "    __fish_complete_path $tok | string match -r -- '^[^\\t]*(?:/|\\.(?:'$re'))(?:\\t|$)'"
                  "end" ]
            else
                []
        let helper =
            [ "function " + fn
              "    set -l toks (commandline -opc)"
              "    set -e toks[1]"
              "    set -l cmd " + fsq (ident cmd.Name)
              "    set -l pos 0"
              "    set -l skip 0"
              "    for w in $toks"
              "        if test $skip -eq 1"
              "            set skip 0"
              "            continue"
              "        end"
              "        switch \"$cmd,$w\"" ]
            @ (ctxs
               |> List.collect (fun c ->
                   transitionsOf c
                   |> List.collect (fun (w, child) ->
                       [ "            case " + fsq (c.CtxId + "," + w)
                         "                set cmd " + fsq child
                         "                set pos 0"
                         "                continue" ])))
            @ [ "        end"; "        switch \"$cmd,$w\"" ]
            @ (ctxs
               |> List.collect (fun c ->
                   match valueOptions c |> List.collect optNames with
                   | [] -> []
                   | ns ->
                       [ "            case " + (ns |> List.map (fun n -> fsq (c.CtxId + "," + n)) |> String.concat " ")
                         "                set skip 1"
                         "                continue" ]))
            @ [ "        end"
                "        if not string match -q -- '-*' $w"
                "            set pos (math $pos + 1)"
                "        end"
                "    end"
                "    test \"$cmd\" = $argv[1]; or return 1"
                "    set -q argv[2]; or return 0"
                "    test $skip -eq 0; or return 1"
                "    string match -q -- '-*' (commandline -ct); and return 1"
                "    test $pos -ge $argv[2]; or return 1"
                "    test \"$argv[3]\" = inf; or test $pos -le $argv[3]"
                "end" ]
        let perCtx (c: Ctx) =
            let opts =
                visibleOptions c
                |> List.map (fun a ->
                    complete + cond c.CtxId
                    + ((Option.toList a.Short @ a.VisibleShortAliases) |> List.map (fun s -> " -s " + string s) |> String.concat "")
                    + (a.Long |> Option.map (fun l -> " -l " + l) |> Option.defaultValue "")
                    + (a.Aliases |> List.map (fun l -> " -l " + l) |> String.concat "")
                    + desc (Help.shortText a)
                    + (if not (Arg.takesValue a) then ""
                       else
                           match specOf a with
                           | None -> " -r"
                           | Some { Dynamic = true } -> " -r -f" + dynArg
                           | Some { Path = Some 'd'; Values = vs } ->
                               " -r -f" + dirs + (if vs.IsEmpty then "" else valuesArg vs)
                           | Some { Path = Some _; Exts = es; Values = vs } when not es.IsEmpty ->
                               " -r -f" + extArgFor es + (if vs.IsEmpty then "" else valuesArg vs)
                           | Some { Path = Some _; Values = vs } -> " -r -F" + (if vs.IsEmpty then "" else valuesArg vs)
                           | Some { Values = vs } -> " -r -f" + valuesArg vs)
                    + (if Arg.takesValue a then keep (specOf a) else ""))
            let subs =
                c.Cmd.Subcommands
                |> List.filter (fun s -> not s.HiddenCommand)
                |> List.map (fun s -> complete + cond c.CtxId + " -f -a " + fsq s.Name + desc s.About)
            let positionals =
                slots c
                |> List.collect (fun s ->
                    let range =
                        c.CtxId + " " + string s.First + " " + (match s.Last with Some l -> string l | None -> "inf")
                    (if s.Spec.Dynamic then [ complete + cond range + " -f" + dynArg ]
                     elif s.Spec.Values.IsEmpty then []
                     else [ complete + cond range + " -f" + valuesArg s.Spec.Values ])
                    @ (match s.Spec.Path with
                       | Some 'd' -> [ complete + cond range + " -f" + dirs ]
                       | Some _ when not s.Spec.Exts.IsEmpty -> [ complete + cond range + " -f" + extArgFor s.Spec.Exts ]
                       | Some _ -> [ complete + cond range + " -F" ]
                       | None -> [])
                    |> List.map (fun l -> l + keep (Some s.Spec)))
            opts @ subs @ positionals
        String.concat "\n" (dynHelper @ extHelper @ helper @ (ctxs |> List.collect perCtx)) + "\n"

    // ---------------------------------------------------------------------------------------------
    // PowerShell
    // ---------------------------------------------------------------------------------------------

    let private powershell (m: Messages) (cmd: Command) =
        let ctxs = all m cmd
        let psArr (xs: string list) = "@(" + (xs |> List.map psq |> String.concat ", ") + ")"
        let psSpec (s: ValueSpec) =
            if s.Dynamic then "$dyn = $true" else
            (if s.Values.IsEmpty then [] else [ "$vals = " + psArr (s.Values |> List.map (fun c -> c.Value)) ])
            @ (if described s.Values then
                   [ "$vdesc = " + psArr (s.Values |> List.map (fun c -> defaultArg (descOf c) "")) ]
               else
                   [])
            @ (match s.Path with
               | Some p -> [ "$hint = " + psq (string p) ]
               | None -> [])
            @ (if s.Exts.IsEmpty then [] else [ "$exts = " + psArr s.Exts ])
            |> String.concat "; "
        let posCondPs (s: Slot) =
            match s.Last with
            | Some l when l = s.First -> "$pos -eq " + string s.First
            | Some l -> "$pos -ge " + string s.First + " -and $pos -le " + string l
            | None -> "$pos -ge " + string s.First
        let transitions =
            ctxs
            |> List.collect (fun c ->
                transitionsOf c |> List.map (fun (w, child) -> "            " + psq (c.CtxId + "," + w) + " { " + psq child + " }"))
        let skips =
            ctxs
            |> List.collect (fun c ->
                valueOptions c
                |> List.collect optNames
                |> List.map (fun n -> "            " + psq (c.CtxId + "," + n) + " { $true }"))
        let values =
            ctxs
            |> List.collect (fun c ->
                optionSpecs c
                |> List.collect (fun (ns, s) -> ns |> List.map (fun n -> "            " + psq (c.CtxId + "," + n) + " { " + psSpec s + " }")))
        let cases =
            ctxs
            |> List.collect (fun c ->
                [ "            " + psq c.CtxId + " {"
                  "                $opts = " + psArr (flagsOf c)
                  "                $subs = " + psArr (subNames c.Cmd) ]
                @ (match slots c with
                   | [] -> []
                   | ss ->
                       [ "                if (-not $cur.StartsWith('-')) {" ]
                       @ (ss |> List.map (fun s -> "                    if (" + posCondPs s + ") { " + psSpec s.Spec + " }"))
                       @ [ "                }" ])
                @ [ "            }" ])
        String.concat
            "\n"
            ([ "Register-ArgumentCompleter -Native -CommandName " + psq cmd.Name + " -ScriptBlock {"
               "    param($wordToComplete, $commandAst, $cursorPosition)"
               "    function Get-FlapQuoted([string]$s) {"
               "        if ($s -match '[\\s''\"`$;,(){}@|&<>#]') { \"'\" + $s.Replace(\"'\", \"''\") + \"'\" } else { $s }"
               "    }"
               "    $cmd = " + psq (ident cmd.Name)
               "    $pos = 0"
               "    $skip = $false"
               "    $lastopt = ''"
               "    foreach ($e in @($commandAst.CommandElements | Select-Object -Skip 1)) {"
               "        if ($e.Extent.EndOffset -ge $cursorPosition) { break }"
               "        $v = $e.ToString()"
               "        if ($skip) { $skip = $false; $lastopt = ''; continue }"
               "        $next = switch -casesensitive (\"$cmd,$v\") {" ]
             @ transitions
             @ [ "            default { $null }"
                 "        }"
                 "        if ($next) { $cmd = $next; $pos = 0; continue }"
                 "        $isOpt = switch -casesensitive (\"$cmd,$v\") {" ]
             @ skips
             @ [ "            default { $false }"
                 "        }"
                 "        if ($isOpt) { $skip = $true; $lastopt = $v; continue }"
                 "        if (-not $v.StartsWith('-')) { $pos++ }"
                 "    }"
                 "    $cur = \"$wordToComplete\""
                 "    $prefix = ''"
                 "    if (-not $skip -and $cur -like '--*=*') {"
                 "        $i = $cur.IndexOf('=')"
                 "        $lastopt = $cur.Substring(0, $i); $prefix = $cur.Substring(0, $i + 1); $cur = $cur.Substring($i + 1); $skip = $true"
                 "    }"
                 "    $vals = @(); " + (if anyDescribed m cmd then "$vdesc = @(); " else "") + "$hint = ''; " + (if anyExts m cmd then "$exts = @(); " else "") + "$opts = @(); $subs = @(); $dyn = $false"
                 "    if ($skip) {"
                 "        switch -casesensitive (\"$cmd,$lastopt\") {" ]
             @ values
             @ [ "            default { }"; "        }"; "    } else {"; "        switch -casesensitive ($cmd) {" ]
             @ cases
             @ [ "            default { }"
                 "        }"
                 "    }"
                 ]
             @ (if hasDynamic m cmd then
                    [
                 "    if ($dyn) {"
                 "        # runtime completer: ask the program (it re-walks the words itself)"
                 "        $argv = @($commandAst.CommandElements | Select-Object -Skip 1 | Where-Object { $_.Extent.EndOffset -lt $cursorPosition } | ForEach-Object { $_.ToString() })"
                 "        $argv += \"$wordToComplete\""
                 "        $env:" + Complete.envVarName cmd + " = 'powershell'"
                 "        try { $lines = & $commandAst.CommandElements[0].ToString() @argv 2>$null } finally { Remove-Item Env:" + Complete.envVarName cmd + " -ErrorAction SilentlyContinue }"
                 "        foreach ($l in @($lines)) {"
                 "            if (-not $l) { continue }"
                 "            $parts = $l -split \"`t\", 2"
                 "            $v = $parts[0]"
                 "            $d = if ($parts.Count -gt 1 -and $parts[1]) { $parts[1] } else { $v }"
                 "            [System.Management.Automation.CompletionResult]::new($prefix + (Get-FlapQuoted $v), $v, 'ParameterValue', $d)"
                 "        }"
                 "        return"
                 "    }"
                    ]
                else
                    [])
             @ [
                 "    if ($skip -or $vals.Count -gt 0 -or $hint) {"
                 yield! (if anyDescribed m cmd then
                             [ "        for ($i = 0; $i -lt $vals.Count; $i++) {"
                               "            $v = $vals[$i]"
                               "            $d = if ($i -lt $vdesc.Count -and $vdesc[$i]) { $vdesc[$i] } else { $v }"
                               "            if ($v.StartsWith($cur)) { [System.Management.Automation.CompletionResult]::new($prefix + (Get-FlapQuoted $v), $v, 'ParameterValue', $d) }"
                               "        }" ]
                         else
                             [ "        foreach ($v in $vals) {"
                               "            if ($v.StartsWith($cur)) { [System.Management.Automation.CompletionResult]::new($prefix + (Get-FlapQuoted $v), $v, 'ParameterValue', $v) }"
                               "        }" ])
                 "        if (-not $skip) {"
                 "            foreach ($s in $subs) {"
                 "                if ($s.StartsWith($cur)) { [System.Management.Automation.CompletionResult]::new($s, $s, 'ParameterValue', $s) }"
                 "            }"
                 "        }"
                 "        if ($hint) {"
                 "            $items = if ($hint -eq 'd') { Get-ChildItem -Path ($cur + '*') -Directory -ErrorAction SilentlyContinue } else { Get-ChildItem -Path ($cur + '*') -ErrorAction SilentlyContinue }"
                 yield! (if anyExts m cmd then
                             [ "            if ($exts.Count -gt 0) { $items = @($items | Where-Object { $_.PSIsContainer -or ($exts -contains $_.Extension.TrimStart('.')) }) }" ]
                         else
                             [])
                 "            $sep = [Math]::Max($cur.LastIndexOf('/'), $cur.LastIndexOf('\\'))"
                 "            $dir = if ($sep -ge 0) { $cur.Substring(0, $sep + 1) } else { '' }"
                 "            foreach ($it in $items) {"
                 "                $p = $dir + $it.Name"
                 "                $kind = if ($it.PSIsContainer) { 'ProviderContainer' } else { 'ProviderItem' }"
                 "                [System.Management.Automation.CompletionResult]::new($prefix + (Get-FlapQuoted $p), $p, $kind, $p)"
                 "            }"
                 "        }"
                 "        return"
                 "    }"
                 "    ($opts + $subs) | Where-Object { $_.StartsWith($cur) } |"
                 "        ForEach-Object { [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', $_) }"
                 "}"
                 "" ])

    // ---------------------------------------------------------------------------------------------
    // Nushell (extern definitions; `string@"completer"` for fixed values, `path`/`directory` for hints)
    // ---------------------------------------------------------------------------------------------

    /// Nushell double-quoted string.
    let private nq (s: string) =
        "\""
        + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n")
        + "\""

    let private nushell (m: Messages) (cmd: Command) =
        let ctxs = all m cmd
        let completerName (c: Ctx) (a: Arg) = "nu-complete " + String.concat " " c.Path + " " + a.Id
        let typeOf (c: Ctx) (a: Arg) =
            if a.Completer.IsSome || not (Arg.visibleValues a).IsEmpty then "string@" + nq (completerName c a)
            else
                match pathOf a with
                | Some 'd' -> "directory"
                | Some _ -> "path"
                | None -> "string"
        let comment (a: Arg) =
            match Help.shortText a with
            | Some h when oneLine h <> "" -> " # " + oneLine h
            | _ -> ""
        let flagLine (c: Ctx) (a: Arg) =
            let names =
                match a.Long, a.Short with
                | Some l, Some s -> "--" + l + " (-" + string s + ")"
                | Some l, None -> "--" + l
                | None, Some s -> "-" + string s
                | None, None -> ""
            if names = "" then None
            else Some("    " + names + (if Arg.takesValue a then ": " + typeOf c a else "") + comment a)
        let positionalLines (c: Ctx) =
            c.Args
            |> List.filter (fun a -> a.Index.IsSome && not (Arg.hiddenEverywhere a))
            |> List.sortBy (fun a -> a.Index.Value)
            |> List.fold
                (fun (seenOpt, acc) a ->
                    let name = ident a.Id
                    if a.MaxValues > 1 then true, acc @ [ "    ..." + name + ": " + typeOf c a + comment a ]
                    elif a.Required && not seenOpt then seenOpt, acc @ [ "    " + name + ": " + typeOf c a + comment a ]
                    else true, acc @ [ "    " + name + "?: " + typeOf c a + comment a ])
                (false, [])
            |> snd
        let defs (c: Ctx) =
            visibleOptions c
            @ (c.Args |> List.filter (fun a -> a.Index.IsSome && not (Arg.hiddenEverywhere a)))
            |> List.filter (fun a -> (a.Completer.IsSome || not (Arg.visibleValues a).IsEmpty) && (a.Index.IsSome || Arg.takesValue a))
            |> List.map (fun a ->
                if a.Completer.IsSome then
                    // runtime completer: nushell passes the command line so far; ask the program
                    "def " + nq (completerName c a) + " [context: string] {\n"
                    + "    with-env { " + Complete.envVarName cmd + ": \"nushell\" } {\n"
                    + "        ^" + nq cmd.Name + " ...($context | split row \" \" | skip 1)\n"
                    + (if a.Directive.KeepOrder then
                           "    } | from tsv --noheaders --no-infer | rename value description | { options: { sort: false }, completions: $in }\n"
                       else
                           "    } | from tsv --noheaders --no-infer | rename value description\n")
                    + "}"
                else
                    let vs = Arg.visibleValues a |> List.map (fun pv -> { Value = pv.Name; Help = pv.Help })
                    let item (v: Candidate) =
                        match descOf v with
                        | Some d -> "{ value: " + nq v.Value + ", description: " + nq d + " }"
                        | None when described vs -> "{ value: " + nq v.Value + " }"
                        | None -> nq v.Value
                    let items = "[ " + (vs |> List.map item |> String.concat " ") + " ]"
                    "def " + nq (completerName c a) + " [] { "
                    + (if a.Directive.KeepOrder then "{ options: { sort: false }, completions: " + items + " }" else items)
                    + " }")
        let namePaths (c: Ctx) : string list =
            // Walk the tree following c.Path (canonical names) and fan out over aliases at each level below the root.
            let rec go (cur: Command) (names: string list) : string list list =
                match names with
                | [] -> [ [] ]
                | n :: tl ->
                    match cur.Subcommands |> List.tryFind (fun s -> s.Name = n) with
                    | None -> []
                    | Some s ->
                        (s.Name :: s.CommandAliases)
                        |> List.collect (fun spelling -> go s tl |> List.map (fun r -> spelling :: r))
            go cmd c.Path.Tail |> List.map (fun r -> String.concat " " (cmd.Name :: r))
        let rec hiddenPath (cur: Command) (names: string list) =
            match names with
            | [] -> false
            | n :: tl ->
                match cur.Subcommands |> List.tryFind (fun s -> s.Name = n) with
                | Some s -> s.HiddenCommand || hiddenPath s tl
                | None -> false
        let block (c: Ctx) =
            let about =
                match c.Cmd.About with
                | Some a when oneLine a <> "" -> a.Replace("\r", "").Split('\n') |> List.ofArray |> List.map (fun l -> ("# " + l).TrimEnd())
                | _ -> []
            let body = (visibleOptions c |> List.choose (flagLine c)) @ positionalLines c
            defs c
            @ (namePaths c
               |> List.collect (fun p -> about @ [ "export extern " + nq p + " [" ] @ body @ [ "]"; "" ]))
        let visible = ctxs |> List.filter (fun c -> not (hiddenPath cmd c.Path.Tail))
        String.concat "\n" (visible |> List.collect block)

    // ---------------------------------------------------------------------------------------------
    // Elvish (`edit:completion:arg-completer`): the same word walk as Bash and Zsh over data tables
    // ---------------------------------------------------------------------------------------------

    /// Elvish single-quoted string.
    let private esq (s: string) = "'" + s.Replace("'", "''") + "'"

    let private elist (xs: string list) = "[" + (xs |> List.map esq |> String.concat " ") + "]"

    let private elvish (m: Messages) (cmd: Command) =
        let ctxs = all m cmd
        let spec (s: ValueSpec) =
            "[&vals=" + elist (s.Values |> List.map (fun c -> c.Value))
            + " &descs=" + elist (s.Values |> List.map (fun c -> defaultArg (descOf c) ""))
            + (match s.Path with
               | Some p -> " &hint=" + esq (string p)
               | None -> "")
            + (if s.Exts.IsEmpty then "" else " &exts=" + elist s.Exts)
            + (if s.Dynamic then " &dyn=$true" else "")
            + (if s.Dir.NoSpace then " &nospace=$true" else "")
            + "]"
        let trans =
            ctxs |> List.collect (fun c -> transitionsOf c |> List.map (fun (w, child) -> "&" + esq (c.CtxId + "," + w) + "=" + esq child))
        let valopts =
            ctxs |> List.collect (fun c -> valueOptions c |> List.collect optNames |> List.map (fun n -> "&" + esq (c.CtxId + "," + n) + "=$true"))
        let optspecs =
            ctxs |> List.collect (fun c ->
                optionSpecs c |> List.collect (fun (ns, s) -> ns |> List.map (fun n -> "&" + esq (c.CtxId + "," + n) + "=" + spec s)))
        let ctxData =
            ctxs |> List.map (fun c ->
                let slotsText =
                    slots c
                    |> List.map (fun s ->
                        "[&first=" + string s.First + " &last=" + (match s.Last with Some l -> string l | None -> "-1") + " &spec=" + spec s.Spec + "]")
                    |> String.concat " "
                "&" + esq c.CtxId + "=[&opts=" + elist (flagsOf c) + " &subs=" + elist (subNames c.Cmd) + " &slots=[" + slotsText + "]]")
        let env = Complete.envVarName cmd
        String.concat
            "\n"
            [ "use str"
              "set edit:completion:arg-completer[" + esq cmd.Name + "] = {|@words|"
              "    var trans = [" + (if trans.IsEmpty then "&" else String.concat " " trans) + "]"
              "    var valopts = [" + (if valopts.IsEmpty then "&" else String.concat " " valopts) + "]"
              "    var optspecs = [" + (if optspecs.IsEmpty then "&" else String.concat " " optspecs) + "]"
              "    var ctxs = [" + String.concat " " ctxData + "]"
              "    var cmd = " + esq (ident cmd.Name)
              "    var pos = 0"
              "    var skip = $false"
              "    var lastopt = ''"
              "    var cur = $words[-1]"
              "    for w $words[1..-1] {"
              "        if $skip {"
              "            set skip = $false"
              "            continue"
              "        }"
              "        var key = $cmd','$w"
              "        if (has-key $trans $key) {"
              "            set cmd = $trans[$key]"
              "            set pos = 0"
              "        } elif (has-key $valopts $key) {"
              "            set skip = $true"
              "            set lastopt = $w"
              "        } elif (not (str:has-prefix $w '-')) {"
              "            set pos = (+ $pos 1)"
              "        }"
              "    }"
              "    var ctx = $ctxs[$cmd]"
              "    var prefix = ''"
              "    var spec = $nil"
              "    if (and (not $skip) (str:has-prefix $cur '--') (str:contains $cur '=')) {"
              "        var eq = (str:index $cur '=')"
              "        var name = $cur[..$eq]"
              "        if (has-key $optspecs $cmd','$name) {"
              "            set spec = $optspecs[$cmd','$name]"
              "            set prefix = $cur[..(+ $eq 1)]"
              "            set cur = $cur[(+ $eq 1)..]"
              "        }"
              "    } elif $skip {"
              "        if (has-key $optspecs $cmd','$lastopt) {"
              "            set spec = $optspecs[$cmd','$lastopt]"
              "        }"
              "    } elif (not (str:has-prefix $cur '-')) {"
              "        for s $ctx[slots] {"
              "            if (and (>= $pos $s[first]) (or (< $s[last] 0) (<= $pos $s[last]))) {"
              "                set spec = $s[spec]"
              "                break"
              "            }"
              "        }"
              "    }"
              "    if (not-eq $spec $nil) {"
              "        var nospace = (has-key $spec nospace)"
              "        var cand = {|v d|"
              "            var disp = $v"
              "            if (not-eq $d '') {"
              "                set disp = $v' ('$d')'"
              "            }"
              "            if $nospace {"
              "                edit:complex-candidate $prefix$v &display=$disp &code-suffix=''"
              "            } else {"
              "                edit:complex-candidate $prefix$v &display=$disp"
              "            }"
              "        }"
              "        if (has-key $spec dyn) {"
              "            # runtime completer: ask the program (it re-walks the words itself)"
              "            var prog = (external $words[0])"
              "            var rest = $words[1..]"
              "            var lines = []"
              "            set E:" + env + " = elvish"
              "            try {"
              "                set lines = [($prog $@rest | from-lines)]"
              "            } catch e {"
              "                nop"
              "            }"
              "            del E:" + env
              "            for l $lines {"
              "                var parts = [(str:split &max=2 \"\\t\" $l)]"
              "                if (== (count $parts) 0) {"
              "                    continue"
              "                }"
              "                var d = ''"
              "                if (> (count $parts) 1) {"
              "                    set d = $parts[1]"
              "                }"
              "                $cand $parts[0] $d"
              "            }"
              "        } else {"
              "            for i [(range (count $spec[vals]))] {"
              "                var v = $spec[vals][$i]"
              "                if (str:has-prefix $v $cur) {"
              "                    $cand $v $spec[descs][$i]"
              "                }"
              "            }"
              "            if (has-key $spec hint) {"
              "                for c [(edit:complete-filename $cur)] {"
              "                    var stem = $c[stem]"
              "                    var isdir = (str:has-suffix $stem '/')"
              "                    var keep = $true"
              "                    if (eq $spec[hint] 'd') {"
              "                        set keep = $isdir"
              "                    } elif (and (has-key $spec exts) (not $isdir)) {"
              "                        set keep = $false"
              "                        for e $spec[exts] {"
              "                            if (str:has-suffix $stem '.'$e) {"
              "                                set keep = $true"
              "                            }"
              "                        }"
              "                    }"
              "                    if $keep {"
              "                        edit:complex-candidate $prefix$stem &display=$c[display] &code-suffix=$c[code-suffix]"
              "                    }"
              "                }"
              "            }"
              "        }"
              "    }"
              "    if (and (not $skip) (eq $prefix '')) {"
              "        if (str:has-prefix $cur '-') {"
              "            for f $ctx[opts] {"
              "                if (str:has-prefix $f $cur) {"
              "                    put $f"
              "                }"
              "            }"
              "        } else {"
              "            if (== $pos 0) {"
              "                for s $ctx[subs] {"
              "                    if (str:has-prefix $s $cur) {"
              "                        put $s"
              "                    }"
              "                }"
              "            }"
              "            if (and (eq $spec $nil) (eq $cur '')) {"
              "                for f $ctx[opts] {"
              "                    put $f"
              "                }"
              "            }"
              "        }"
              "    }"
              "}"
              "" ]

    /// Generate a completion script for the given shell.
    let generate (shell: Shell) (app: App) : string =
        let m, cmd = Defaults.messagesOf app.Options, app.Command
        match shell with
        | Bash -> bash m cmd
        | Zsh -> zsh m cmd
        | Fish -> fish m cmd
        | PowerShell -> powershell m cmd
        | Nushell -> nushell m cmd
        | Elvish -> elvish m cmd

    /// The name a shell goes by on the command line (`bash`, `zsh`, `fish`, `powershell`, `nushell`).
    let shellName (shell: Shell) : string =
        match shell with
        | Bash -> "bash"
        | Zsh -> "zsh"
        | Fish -> "fish"
        | PowerShell -> "powershell"
        | Nushell -> "nushell"
        | Elvish -> "elvish"

    /// One line about each shell, shown as the description of the shell value in help and completions.
    let shellDescription (shell: Shell) : string =
        match shell with
        | Bash -> "Bash 4.1 or newer"
        | Zsh -> "Zsh"
        | Fish -> "Fish"
        | PowerShell -> "PowerShell 5.1 or newer, and pwsh"
        | Nushell -> "Nushell"
        | Elvish -> "Elvish 0.18 or newer"

    /// How to set the completion script up for `shell`: where to put it or what to add to the shell's
    /// startup file. `sub` is how the script is printed, e.g. `completion` for `tool completion bash`.
    /// Pure text; the `completion` subcommand prints it for `--instructions`.
    let installWith (sub: string) (shell: Shell) (cmd: Command) : string =
        let n = cmd.Name
        let run = n + " " + sub + " " + shellName shell
        let id = ident n
        match shell with
        | Bash ->
            String.concat "\n"
                [ "# Bash: add this line to ~/.bashrc to load the completions in every session"
                  "eval \"$(" + run + ")\""
                  ""
                  "# or install the script once (needs the bash-completion package)"
                  "mkdir -p ~/.local/share/bash-completion/completions"
                  run + " > ~/.local/share/bash-completion/completions/" + n ]
        | Zsh ->
            String.concat "\n"
                [ "# Zsh: add this line to ~/.zshrc, after compinit, to load the completions in every session"
                  "source <(" + run + ")"
                  ""
                  "# or install the script into a directory on your $fpath (and run compinit)"
                  "mkdir -p ~/.zfunc"
                  run + " > ~/.zfunc/_" + id
                  "# then add to ~/.zshrc before compinit:  fpath=(~/.zfunc $fpath)" ]
        | Fish ->
            String.concat "\n"
                [ "# Fish: install the script once"
                  "mkdir -p ~/.config/fish/completions"
                  run + " > ~/.config/fish/completions/" + n + ".fish"
                  ""
                  "# or add this line to ~/.config/fish/config.fish"
                  run + " | source" ]
        | PowerShell ->
            String.concat "\n"
                [ "# PowerShell: add this line to your profile (open it with: notepad $PROFILE)"
                  run + " | Out-String | Invoke-Expression" ]
        | Nushell ->
            String.concat "\n"
                [ "# Nushell: save the script, then load it from your config (open it with: config nu)"
                  "mkdir ($nu.default-config-dir | path join completions)"
                  run + " | save -f ($nu.default-config-dir | path join completions " + n + ".nu)"
                  "# add to config.nu:"
                  "source ($nu.default-config-dir | path join completions " + n + ".nu)" ]
        | Elvish ->
            String.concat "\n"
                [ "# Elvish: add this line to ~/.config/elvish/rc.elv (open it with: vi ~/.config/elvish/rc.elv)"
                  "eval (" + run + " | slurp)" ]

    /// `installWith "completion"`.
    let install (shell: Shell) (cmd: Command) : string = installWith "completion" shell cmd
