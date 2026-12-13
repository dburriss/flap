/// Tab 3: a deploy request as a form (services, version, canary, Deploy and Cancel) with the regions as a list beside
/// it. The domain checks the request (`PlanDeploy.check`) and the plan is shown in a dialog. Its layout, keys,
/// mouse and hints, in one place.
module Tui.Cli.Console.DeployTab

open Flap.Console
open Flap.Tui
open Tui.Domain
open Tui.Cli.Console.Model

let private fields =
    [ FormField.textWith { TextInput.options with Placeholder = "web, api" } "services" "Services"
      FormField.textWith { TextInput.options with Placeholder = "1.4.3" } "version" "Version"
      FormField.checkbox "canary" "Canary"
      FormField.submit "deploy" "Deploy"
      FormField.cancel "cancel" "Cancel" ]

let private fieldId (f: PlanDeploy.Field) : string =
    match f with
    | PlanDeploy.ServicesField -> "services"
    | PlanDeploy.VersionField -> "version"
    | PlanDeploy.RegionsField -> "regions"

/// The regions chosen in the list beside the form.
let regionsOf (m: Model) : string list = Picker.chosen Regions.all m.Regions

/// What the form and the list say, as the domain's request.
let draftOf (form: Form) (regions: string list) : PlanDeploy.Draft =
    { Services = Form.textOf "services" form
      Version = Form.textOf "version" form
      Regions = regions
      Canary = Form.isChecked "canary" form }

/// The form's options: the domain's check is its validation (a problem with the regions, which are not a form
/// field, is shown above the buttons).
let formOptions (env: Env) (regions: string list) : FormOptions =
    { Form.options fields with
        Validate =
            fun form ->
                match PlanDeploy.check env.Fleet (draftOf form regions) with
                | Ok _ -> []
                | Error problems -> problems |> List.map (fun p -> fieldId p.Field, p.Message) }

let private optionsOf (env: Env) (m: Model) = formOptions env (regionsOf m)

/// The form filled in for these services (the next patch version, their regions), the focus on Deploy so the
/// program's keys still work: Tab, Shift+Tab or a click goes into a field.
let prefill (env: Env) (services: Service list) (m: Model) : Model =
    let draft = PlanDeploy.draftFor services

    let form =
        Form.init (formOptions env draft.Regions)
        |> Form.setText "services" draft.Services
        |> Form.setText "version" draft.Version
        |> Form.focusOn "deploy"

    let chosen =
        Regions.all
        |> List.indexed
        |> List.filter (fun (_, r) -> List.contains r draft.Regions)
        |> List.map fst
        |> Set.ofList

    { m with
        Form = form
        Regions = { Picker.empty with Chosen = chosen } }

/// Whether the focus is in a text field, where letters and digits are text and not the program's keys.
let capturesText (env: Env) (m: Model) : bool =
    m.Focus = Pane.Form && Form.capturesText (optionsOf env m) m.Form

let private planLines (env: Env) (plan: PlanDeploy.Plan) : string list =
    let look = env.Look
    let names = plan.Services |> List.map (fun s -> s.Name) |> String.concat ", "

    [ styled look ThemeElement.Header ("Deploy " + names + " " + plan.Version)
      ""
      styled look ThemeElement.Muted "Regions  " + String.concat ", " plan.Regions
      styled look ThemeElement.Muted "Canary   " + (if plan.Canary then "yes" else "no")
      ""
      styled look ThemeElement.Header "Steps" ]
    @ (plan.Steps |> List.mapi (fun i step -> "  " + string (i + 1) + ". " + step))
    @ [ ""; styled look ThemeElement.Muted "Nothing was deployed: this is a demo. Enter or Esc closes." ]

// After the form reported `Submitted`: the domain's plan, in a dialog.
let private submitted (env: Env) (m: Model) : Model =
    match PlanDeploy.check env.Fleet (draftOf m.Form (regionsOf m)) with
    | Ok plan ->
        let note =
            "planned " + string (List.length plan.Services) + " service(s) to " + plan.Version + " in "
            + string (List.length plan.Regions) + " region(s)"

        { openDialog "Deploy plan" (planLines env plan) m with Note = note }
    | Error problems -> { m with Note = string (List.length problems) + " problem(s) to fix" }

// The form's outcome, from a key or a click.
let private outcome (env: Env) (u: Updated<Form>) (m: Model) : Model =
    let m = { m with Form = u.State }

    match u.Outcome with
    | KeyOutcome.Submitted -> submitted env m
    | KeyOutcome.Cancelled -> { prefill env [ selected env m ] m with Note = "form reset" }
    | KeyOutcome.Edited when not (Map.isEmpty (Form.errors m.Form)) ->
        { m with Note = "fix the fields marked " + Symbols.glyph env.Look.Glyphs Symbol.Failure }
    | _ -> m

// A problem with the regions is shown by the form but they are not one of its fields: check them again when the
// list changes, so the message goes as soon as a region is chosen.
let private recheckRegions (env: Env) (m: Model) : Model =
    if (Form.errors m.Form).ContainsKey "regions" then
        let message = (optionsOf env m).Validate m.Form |> List.tryFind (fun (id, _) -> id = "regions")

        let errors =
            match message with
            | Some(_, text) -> (Form.errors m.Form).Add("regions", text)
            | None -> (Form.errors m.Form).Remove "regions"

        { m with Form = { m.Form with Errors = errors } }
    else
        m

/// Press Deploy, whatever has the focus.
let private pressDeploy (env: Env) (m: Model) : Model =
    let opts = optionsOf env m
    let u = Form.update opts (KeyPress.plain KeyCode.Enter) (Form.focusOn "deploy" m.Form)
    outcome env u { m with Focus = Pane.Form }

let private isTab (p: KeyPress) (shift: bool) =
    p.Code = KeyCode.Tab && p.Shift = shift && not p.Ctrl && not p.Alt

/// The keys of the focused pane. Tab goes services, version, canary, the regions, Deploy, Cancel and round again,
/// so the list beside the form comes where it is filled in.
let onKey (env: Env) (boxes: (string * RegionBox) list) (p: KeyPress) (m: Model) : Model =
    let opts = optionsOf env m

    match m.Focus with
    | Pane.Regions ->
        if isTab p false then
            { m with Focus = Pane.Form; Form = Form.focusOn "deploy" m.Form }
        elif isTab p true then
            { m with Focus = Pane.Form; Form = Form.focusOn "canary" m.Form }
        elif p = KeyPress.plain KeyCode.Escape then
            { m with Focus = Pane.Form; Form = Form.focusOn "deploy" m.Form; Note = "back to the form" }
        elif p = KeyPress.plain KeyCode.Enter then
            pressDeploy env m
        else
            let box = boxOf "regions" boxes
            let u = Picker.update regionOptions Regions.all "" p (Picker.withHeight regionOptions box.Height m.Regions)
            recheckRegions env { m with Regions = u.State }
    | _ ->
        let focused = Form.focused m.Form
        let onButton = focused = "deploy" || focused = "cancel"

        if isTab p false && focused = "canary" then
            { m with Focus = Pane.Regions }
        elif isTab p true && focused = "deploy" then
            { m with Focus = Pane.Regions }
        elif p = KeyPress.plain KeyCode.Up && onButton then
            { m with Form = Form.focusOn "canary" m.Form }
        elif p = KeyPress.plain KeyCode.Escape then
            if Form.capturesText opts m.Form then
                { m with Form = Form.focusOn "deploy" m.Form; Note = "left the field" }
            else
                { m with Note = "nothing to close (Cancel resets the form, q quits)" }
        else
            outcome env (Form.update opts p m.Form) m

/// A click focuses the form or the list: a field, the checkbox (toggles it), a button (presses it), a region
/// (its box toggles it).
let onMouse (env: Env) (boxes: (string * RegionBox) list) (e: MouseEvent) (m: Model) : Model =
    let look = env.Look

    if hitsPane "form" boxes e then
        let box = boxOf "form" boxes
        let m = if isPress e then { m with Focus = Pane.Form } else m

        match MouseEvent.within box e with
        | Some local -> outcome env (Form.updateMouse (optionsOf env m) look box.Width local m.Form) m
        | None -> m
    elif hitsPane "regions" boxes e then
        let box = boxOf "regions" boxes
        let m = if isPress e then { m with Focus = Pane.Regions } else m

        match MouseEvent.within box e with
        | Some local ->
            let u = Picker.updateMouse regionOptions look box.Width box.Height Regions.all "" local m.Regions
            recheckRegions env { m with Regions = u.State }
        | None -> m
    else
        m

/// The tab's content: the form with the regions beside it (under it on a very narrow terminal).
let region (env: Env) (m: Model) (width: int) (height: int) : Region =
    let look = env.Look
    let opts = optionsOf env m
    let titled = height >= 8
    let formFocused = m.Focus = Pane.Form
    let regionsFocused = m.Focus = Pane.Regions

    let form size =
        pane look "form" "Deploy" formFocused titled size (fun w _ -> frameText (Form.view opts look formFocused w m.Form))

    let regions size =
        pane look "regions" "Regions" regionsFocused titled size (fun w h ->
            frameText (Picker.view regionOptions look regionsFocused w h Regions.all "" m.Regions))

    if width >= 36 then
        Region.row 1 [ form RegionSize.Fill; regions (RegionSize.Fixed 14) ]
    else
        Region.column 0 [ form RegionSize.Fill; regions (RegionSize.Fixed(max 2 (height / 3))) ]

/// Where the terminal cursor goes: in the focused text field.
let cursor (env: Env) (boxes: (string * RegionBox) list) (m: Model) : Cursor option =
    if m.Focus = Pane.Form then
        let box = boxOf "form" boxes
        let frame = Form.view (optionsOf env m) env.Look true box.Width m.Form

        frame.Cursor
        |> Option.filter (fun c -> c.Row < box.Height)
        |> Option.map (fun c -> { Row = c.Row + box.Row; Column = c.Column + box.Column })
    else
        None

/// What the keys do now, for the status line.
let hints (env: Env) (m: Model) : string list =
    match m.Focus with
    | Pane.Regions -> [ "Space toggle"; "Enter deploy"; "Tab next"; "Esc back" ]
    | _ when capturesText env m -> [ "Esc leave field"; "Tab next" ] @ TextInput.hints TextInput.options env.Look
    | _ -> Form.hints (optionsOf env m) env.Look m.Form |> List.filter (fun h -> not (h.StartsWith "Esc"))
