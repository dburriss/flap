namespace Tui.Domain

/// Use case: check a deploy request and plan the rollout. Nothing is deployed: the plan is what a real tool would
/// then run. Pure.
module PlanDeploy =

    /// What the user asked for, as typed: services as a comma-separated list, the version as text.
    type Draft =
        { Services: string
          Version: string
          Regions: string list
          Canary: bool }

    /// Which part of the request a problem is about.
    type Field =
        | ServicesField
        | VersionField
        | RegionsField

    type Problem = { Field: Field; Message: string }

    type Plan =
        { Services: Service list
          Version: string
          Regions: string list
          Canary: bool
          Steps: string list }

    /// The names in a comma (or space) separated list, trimmed, without blanks and repeats.
    let names (text: string) : string list =
        text.Split([| ','; ' ' |], System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (fun s -> s.Trim().ToLowerInvariant())
        |> Array.filter (fun s -> s <> "")
        |> Array.distinct
        |> List.ofArray

    /// A draft for these services: the next patch version of the first, the regions they run in, no canary.
    let draftFor (services: Service list) : Draft =
        { Services = services |> List.map (fun s -> s.Name) |> String.concat ", "
          Version =
            match services with
            | first :: _ -> Version.nextPatch first.Version
            | [] -> ""
          Regions = services |> List.map (fun s -> s.Region) |> List.distinct
          Canary = false }

    let private steps (services: Service list) (version: string) (regions: string list) (canary: bool) : string list =
        let each =
            services
            |> List.collect (fun s ->
                let canaryStep =
                    if canary then
                        [ "canary " + s.Name + " " + version + " on 1 replica in " + List.head regions + ", watch 5 min" ]
                    else
                        []

                let rollouts =
                    regions
                    |> List.map (fun r ->
                        "roll out " + s.Name + " " + s.Version + " -> " + version + " in " + r + " (" + string (max 1 s.Replicas) + " replicas)")

                canaryStep @ rollouts)

        each @ [ "check health and latency"; (let n = List.length services * List.length regions in "done: " + string n + (if n = 1 then " rollout" else " rollouts")) ]

    /// Every problem with a draft, in field order, or the plan when there are none.
    let check (fleet: Service list) (draft: Draft) : Result<Plan, Problem list> =
        let wanted = names draft.Services
        let known = wanted |> List.choose (fun n -> fleet |> List.tryFind (fun s -> s.Name = n))
        let unknown = wanted |> List.filter (fun n -> not (fleet |> List.exists (fun s -> s.Name = n)))
        let version = draft.Version.Trim()

        let serviceProblems =
            if List.isEmpty wanted then
                [ { Field = ServicesField; Message = "name at least one service" } ]
            elif not (List.isEmpty unknown) then
                [ { Field = ServicesField; Message = "unknown: " + String.concat ", " unknown } ]
            else
                []

        let versionProblems =
            if version = "" then
                [ { Field = VersionField; Message = "give a version, like 1.4.3" } ]
            elif (Version.tryParse version).IsNone then
                [ { Field = VersionField; Message = "use major.minor.patch, like 1.4.3" } ]
            else
                match known |> List.tryFind (fun s -> Version.compare version s.Version <= 0) with
                | Some s -> [ { Field = VersionField; Message = s.Name + " is already on " + s.Version } ]
                | None -> []

        let regionProblems =
            if List.isEmpty draft.Regions then
                [ { Field = RegionsField; Message = "choose at least one region" } ]
            else
                []

        match serviceProblems @ versionProblems @ regionProblems with
        | [] ->
            let regions = Regions.all |> List.filter (fun r -> List.contains r draft.Regions)

            Ok
                { Services = known
                  Version = version
                  Regions = regions
                  Canary = draft.Canary
                  Steps = steps known version regions draft.Canary }
        | problems -> Error problems
